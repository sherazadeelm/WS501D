using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
    public class Stain : MonoBehaviour
    {
        public float hp = 2;
        [HideInInspector] public float max;
        [Tooltip("La grande flaque devant la porte : bloquée tant que le reste n'est pas propre")]
        public bool final;
        public float size = 1.5f;
        [Tooltip("Motif rythmique à frotter (voir StainPatterns). Vide = choisi selon l'ordre de la pièce")]
        public string pattern = "";
        [Tooltip("Sang séché : seuls les frottements parfaits comptent")]
        public bool dried;
        [HideInInspector] public double lastHit;

        public enum Mount { Auto, Floor, Face, Wall }
        [Header("Où la tache est dessinée")]
        [Tooltip("Auto : au sol, ou sur la face avant du meuble si elle est en hauteur (on la frotte debout sur le meuble).\n" +
                 "Floor : couchée là où elle est.\nFace : sur la face avant d'un meuble devant lequel on passe (baignoire) : on la frotte depuis le sol.\n" +
                 "Wall : sur le mur, au-dessus de l'endroit où l'on se tient (étagère, armoire…).")]
        public Mount mount = Mount.Auto;
        [Tooltip("Face / Wall : hauteur du dessin au-dessus de l'endroit où l'on frotte (m)")]
        public float lift = .5f;
        [Tooltip("Face / Wall : profondeur du dessin (juste devant le meuble ou le mur)")]
        public float drawZ = .05f;
        [Tooltip("Dessin du sang sur un meuble : 0 main, 1 coulures depuis le bord, 2 éclaboussure qui coule, 3 projections. -1 = au hasard")]
        public int drawing = -1;
        public Renderer decal;
        public Renderer ring;
        [HideInInspector] public bool done;

        Material decalMat, ringMat;
        Color baseEmission, ringColor;

        public float X => transform.position.x;
        public float Y => transform.position.y;

        void Awake()
        {
            max = hp;
            decalMat = decal.material;
            ringMat = ring.material;
            ringColor = ringMat.GetColor("_BaseColor");
            // tache posée sur un meuble (baignoire, lavabo, plan de travail…) : elle est dessinée sur la FACE AVANT du meuble,
            // face à la caméra, un peu sous le dessus. On la frotte toujours debout sur le meuble.
            var m = mount == Mount.Auto ? (!final && Y > .4f ? Mount.Face : Mount.Floor) : mount;
            OnFront = m != Mount.Floor;
            if (mount == Mount.Auto && OnFront) { viewDy = -Mathf.Min(.55f, Y * .48f); viewZ = transform.position.z - .12f; }  // sous le dessus du meuble
            else if (OnFront) { viewDy = lift; viewZ = drawZ; }
            int look = OnFront && drawing >= 0 ? drawing : Mathf.Abs(Mathf.RoundToInt(transform.position.x * 7)) % 3;
            runs = OnFront && look == 1;
            blood = Blood(OnFront, look);
            if (blood)
            {
                // le sang teinte la surface au lieu de la recouvrir (voir SangImbibe.shader)
                decalMat = BloodMaterial(blood);
                decal.sharedMaterial = decalMat;
                decal.sortingOrder = OnFront ? 40 : 0;   // au mur : sur les couches peintes ; au sol : derrière ce qui est devant (poteau)
                film = decalMat.GetColor(FilmId);
                if (OnFront) SoakInto();
            }
            else baseEmission = decalMat.GetColor("_BaseColor");
            viewSize = OnFront ? Mathf.Min(size, m == Mount.Wall ? .8f : .7f) : size;
            if (OnFront)
            {
                float lz = viewZ - transform.position.z;
                decal.transform.localPosition = new Vector3(0, viewDy, lz);
                decal.transform.localRotation = Quaternion.identity;   // les coulures vont vers le bas
                ring.transform.localPosition = new Vector3(0, viewDy, lz - .01f);
                ring.transform.localRotation = Quaternion.identity;
            }
            else
            {
                // au sol : la tache et le cercle sont couchés par terre
                decal.transform.localPosition = new Vector3(0, .02f, 0);
                decal.transform.localRotation = Quaternion.Euler(tilt, 0, Random.Range(0, 360f));
                // le cercle, comme dans le prototype web : un trait fin et net qui fait le tour de la tache
                ring.transform.localPosition = new Vector3(0, .035f, 0);
                ring.transform.localRotation = Quaternion.Euler(tilt, 0, 0);
            }
            ringMat.SetTexture("_BaseMap", RingTex); ringMat.mainTexture = RingTex;
            // le cercle jaune ne s'affiche plus : le rond au feutre (Doodles) marque la tache, et se cale sur ce cercle
            ring.enabled = false;
            Refresh();
        }

        // la tache rétrécit quand on la frotte, et grossit si on la laisse s'étaler (jusqu'à 1,7 fois sa taille)
        public void Refresh()
        {
            float k = Mathf.Max(.25f, hp / max);
            // le sang part au lavage : il pâlit, et ne rétrécit qu'un peu
            float spread = blood ? (k < 1 ? Mathf.Lerp(.75f, 1, k) : k) * 1.85f : k;   // la tache ne remplit pas toute l'image : un peu plus grande
            baseScale = viewSize * spread;
            if (blood) decalMat.SetFloat("_Amount", Mathf.Clamp01(Mathf.Lerp(.15f, 1, k)));
            decal.transform.localScale = new Vector3(baseScale, baseScale, 1);
            // au mur, la flaque est dans le haut de l'image : on la garde au centre du rond, les coulures dépassent dessous
            if (OnFront && blood) { var p = decal.transform.localPosition; p.y = Mathf.Max(viewDy - .14f * baseScale, Mathf.Min(viewDy, .48f * baseScale - Y));   // sans dépasser le sol
                if (runs) p.y = viewDy + viewSize * .61f - .47f * baseScale;   // les coulures partent toujours du bord du meuble
                decal.transform.localPosition = p; }
            ringScale = (viewSize + .14f) * Mathf.Max(1, k);   // le cercle garde sa taille quand la tache rétrécit
            ring.transform.localScale = new Vector3(ringScale, ringScale, 1);
        }

        float ringScale = 1, baseScale = 1, viewSize = 1;
        // tache sur la face avant d'un meuble, et de combien elle est dessinée sous le dessus
        // dessinée debout (face d'un meuble ou mur), et où exactement
        [HideInInspector] public bool OnFront;
        float viewDy, viewZ;
        public float ViewY => Y + viewDy;
        public float ViewZ => OnFront ? viewZ - .03f : 0;

        [Tooltip("Inclinaison de la tache et de son cercle au sol (90 = à plat, comme dans le prototype)")]
        public float tilt = 80f;

        // trait du cercle : anneau net (bord lissé), 7 cm d'épaisseur pour une tache moyenne, comme le RingGeometry du prototype
        static Texture2D ringTex;
        static Texture2D RingTex
        {
            get
            {
                if (ringTex) return ringTex;
                const int S = 512;
                ringTex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "AnneauProto", wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                float aa = 2f / S;
                for (int j = 0; j < S; j++)
                    for (int i = 0; i < S; i++)
                    {
                        float dx = (i + .5f) / S * 2 - 1, dy = (j + .5f) / S * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01((r - .9f) / aa + .5f) * Mathf.Clamp01((.995f - r) / aa + .5f);
                        px[j * S + i] = new Color(1, 1, 1, a);
                    }
                ringTex.SetPixels(px); ringTex.Apply();
                return ringTex;
            }
        }

        // le sang (Resources/Taches) : trois dessins avec des coulures pour les murs et les meubles, trois flaques pour le sol
        Texture2D blood;
        bool runs;

        // sur quel meuble est la tache : son image sert à découper le sang à sa forme et à garder son relief
        void SoakInto()
        {
            SpriteRenderer best = null; float area = 1e9f;
            float x = X, y = Y + viewDy;
            foreach (var s in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (!s.sprite || s.GetComponentInParent<Stain>()) continue;
                var b = s.bounds; float a = b.size.x * b.size.y;
                if (b.center.z > 1 || a > 40 || a >= area || x < b.min.x || x > b.max.x || y < b.min.y || y > b.max.y) continue;
                best = s; area = a;
            }
            if (!best) return;
            var r = best.bounds;
            decalMat.SetTexture("_Objet", best.sprite.texture);
            decalMat.SetVector("_Cadre", new Vector4(r.min.x, r.min.y, 1 / r.size.x, 1 / r.size.y));
        }

        Color film;
        static readonly int FilmId = Shader.PropertyToID("_Film");
        public static Material BloodMaterial(Texture2D tex)
        {
            var m = new Material(Resources.Load<Shader>("Taches/SangImbibe"));
            m.SetTexture("_BaseMap", tex);
            return m;
        }
        public static Texture2D Blood(bool wall, int i) => Resources.Load<Texture2D>("Taches/sang_" + (wall ? "mur_" : "sol_") + i % (wall ? 4 : 3));

        // sang séché : plus sombre et presque sans reflet
        public void MarkDried()
        {
            dried = true;
            if (blood) { film *= .5f; return; }
            decalMat.SetColor("_BaseColor", new Color(.45f, .3f, .28f, 1));
            baseEmission *= .2f;
        }

        // battement (comme le prototype) : le cercle grossit et devient plus net sur le temps, la tache luit
        public void Pulse(float pulse, float focus = 0, float approachK = -1)
        {
            if (done) return;
            float k = 1 + .18f * pulse;
            ring.transform.localScale = new Vector3(ringScale * k, ringScale * k, 1);
            var c = ringColor; c.a = .25f + .6f * pulse;
            ringMat.SetColor("_BaseColor", c);
            if (blood)
            {
                // elle luit un peu sur le temps, sans bouger : elle fait partie du décor
                var f = film * (.8f + .22f * pulse);
                if (alarm) f += ringColor * (.1f + .2f * pulse);
                decalMat.SetColor(FilmId, f);
                return;
            }
            var glow = baseEmission * (.2f + .6f * pulse);
            if (alarm) glow += ringColor * (.2f + .4f * pulse);
            decalMat.SetColor("_EmissionColor", glow);
        }

        // la grande flaque bloquée : son cercle et son éclat passent à cette couleur
        bool alarm;
        public void SetRingColor(Color c) { ringColor = c; alarm = true; }

        public void Hide()
        {
            done = true;
            decal.gameObject.SetActive(false);
            ring.gameObject.SetActive(false);
        }
    }
}
