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
        // appel et réponse : les gouttes jouent le motif une mesure, puis on le rejoue seul la mesure suivante
        [HideInInspector] public bool callResponse;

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
            // la tache : une éclaboussure de sang rouge foncé (image peinte), à la place de la tache générée
            var tex = BloodTex;
            if (tex)
            {
                decalMat.SetTexture("_BaseMap", tex); decalMat.mainTexture = tex;
                decalMat.SetColor("_BaseColor", Color.white);
                if (decalMat.HasProperty("_Cutoff")) decalMat.SetFloat("_Cutoff", .3f);
                baseEmission = CuisineArt.Hex("#6a0a0c");
            }
            else baseEmission = decalMat.GetColor("_BaseColor");
            ringColor = ringMat.GetColor("_BaseColor");
            // tache posée sur un meuble (baignoire, lavabo, plan de travail…) : elle est dessinée sur la FACE AVANT du meuble,
            // face à la caméra, un peu sous le dessus. On la frotte toujours debout sur le meuble.
            var m = mount == Mount.Auto ? (!final && Y > .4f ? Mount.Face : Mount.Floor) : mount;
            OnFront = m != Mount.Floor;
            if (mount == Mount.Auto && OnFront) { viewDy = -Mathf.Min(.55f, Y * .48f); viewZ = transform.position.z - .12f; }  // sous le dessus du meuble
            else if (OnFront) { viewDy = lift; viewZ = drawZ; }
            viewSize = OnFront ? Mathf.Min(size, m == Mount.Wall ? .8f : .7f) : size;
            if (OnFront)
            {
                float lz = viewZ - transform.position.z;
                decal.transform.localPosition = new Vector3(0, viewDy, lz);
                decal.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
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
            Refresh();
        }

        // la tache rétrécit quand on la frotte, et grossit si on la laisse s'étaler (jusqu'à 1,7 fois sa taille)
        public void Refresh()
        {
            float k = Mathf.Max(.25f, hp / max);
            baseScale = viewSize * k * (BloodTex ? 1.35f : 1);   // l'éclaboussure ne remplit pas toute l'image : un peu plus grande
            decal.transform.localScale = new Vector3(baseScale, baseScale, 1);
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

        static Texture2D bloodTex;
        static bool bloodTried;
        static Texture2D BloodTex
        {
            get
            {
                if (!bloodTried) { bloodTried = true; bloodTex = Resources.Load<Texture2D>("Taches/tache_sang"); }
                return bloodTex;
            }
        }

        // sang séché : plus sombre et presque sans reflet
        public void MarkDried()
        {
            dried = true;
            decalMat.SetColor("_BaseColor", BloodTex ? new Color(.55f, .42f, .4f, 1) : new Color(.45f, .3f, .28f, 1));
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
