using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
    // Éléments du niveau en vue de côté. Le savon se déplace sur l'axe X (z = 0), comme dans le proto :
    // les collisions sont des intervalles en X, pas des colliders physiques.

    // Surface sur laquelle on peut monter (plan de travail, table, meuble) ou mur infranchissable (top élevé).
    public class SidePlatform : MonoBehaviour
    {
        public float x1, x2, top, y0;
        public bool on = true;
    }

    // Obstacle au-dessus de la tête : on ne passe dessous qu'en se baissant.
    public class SideCeiling : MonoBehaviour
    {
        public float x1, x2, bottom;
    }

    // Cachette : baissé dans cette zone, le savon est caché et le bruit baisse vite.
    public class HideZone : MonoBehaviour
    {
        public float x1, x2;
    }

    public class Stain : MonoBehaviour
    {
        public float hp = 2;
        [HideInInspector] public float max;
        [Tooltip("La grande flaque devant la porte : bloquée tant que le reste n'est pas propre")]
        public bool final;
        public float size = 1.5f;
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
            baseEmission = decalMat.GetColor("_BaseColor");
            ringColor = ringMat.GetColor("_BaseColor");
        }

        public void Refresh()
        {
            float k = Mathf.Max(.25f, hp / max);
            decal.transform.localScale = new Vector3(size * k, size * 1.0f * k, 1);
        }

        // battement : l'anneau grossit et la tache luit sur le temps
        public void Pulse(float pulse)
        {
            if (done) return;
            float k = 1 + .18f * pulse;
            ring.transform.localScale = new Vector3(size * 1.08f * k, size * 1.08f * k, 1);
            var c = ringColor; c.a = .25f + .6f * pulse;
            ringMat.SetColor("_BaseColor", c);
            decalMat.SetColor("_EmissionColor", baseEmission * (.2f + .6f * pulse));
        }

        public void SetRingColor(Color c) { ringColor = c; }

        public void Hide()
        {
            done = true;
            decal.gameObject.SetActive(false);
            ring.gameObject.SetActive(false);
        }
    }

    public class WaterPuddle : MonoBehaviour
    {
        public Renderer disc;
        public Renderer shine;
        public Transform drop;
        public Renderer ripplePrefab;

        public float X => transform.position.x;
        public float Y => transform.position.y;

        Material discMat, shineMat;
        float ph;
        bool splashed;
        readonly List<(Transform t, Material m, float k)> ripples = new List<(Transform, Material, float)>();

        void Awake()
        {
            discMat = disc.material;
            shineMat = shine.material;
            ph = Random.value * 3;
            ripplePrefab.gameObject.SetActive(false);
        }

        // reflets, goutte qui tombe du plafond, ronds dans l'eau
        void Update()
        {
            float ts = Time.time;
            discMat.SetColor("_EmissionColor", CuisineArt.Hex("#1a5f9a") * (.8f + .35f * Mathf.Sin(ts * 2.6f + X)));
            var sc = shineMat.GetColor("_BaseColor"); sc.a = .12f + .12f * Mathf.Sin(ts * 4 + X * 2); shineMat.SetColor("_BaseColor", sc);
            const float per = 1.6f;
            float p = ((ts + ph) % per) / per, h = 3.6f - Y;
            bool vis = p * p * 1.4f < 1;
            drop.gameObject.SetActive(vis);
            if (vis) drop.position = new Vector3(X + .1f, Y + Mathf.Max(0, h * (1 - p * p * 1.4f)), .1f);
            if (!vis && !splashed)
            {
                splashed = true;
                var r = Instantiate(ripplePrefab, transform);
                r.gameObject.SetActive(true);
                r.transform.position = new Vector3(X + .1f, Y + .05f, .1f);
                ripples.Add((r.transform, r.material, 0));
            }
            if (vis) splashed = false;
            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var q = ripples[i];
                q.k += Time.deltaTime * 1.4f;
                float s = .1f + q.k * .6f;
                q.t.localScale = new Vector3(s * 1.7f, s * 1.7f, 1);
                var c = q.m.GetColor("_BaseColor"); c.a = Mathf.Max(0, .7f * (1 - q.k)); q.m.SetColor("_BaseColor", c);
                if (q.k >= 1) { Destroy(q.t.gameObject); ripples.RemoveAt(i); }
                else ripples[i] = q;
            }
        }
    }

    // Bouteille, assiettes… : tombe si le savon la heurte sans être baissé.
    public class FragileProp : MonoBehaviour
    {
        public float r = .3f;
        [HideInInspector] public bool fallen;
        float t, dir, x0, y0;

        public float X => transform.position.x;
        public float Y => y0;

        void Awake() { x0 = transform.position.x; y0 = transform.position.y; }

        public void Fall(float fromX)
        {
            fallen = true; t = 0; dir = Mathf.Sign(X - fromX); if (dir == 0) dir = 1;
        }

        void Update()
        {
            if (!fallen || t >= 1) return;
            t = Mathf.Min(1, t + Time.deltaTime * 3.5f);
            transform.rotation = Quaternion.Euler(0, 0, -dir * 90 * t);
            transform.position = new Vector3(x0 + dir * t * .5f, y0 * (1 - t), transform.position.z);
        }
    }

    public class RadioProp : MonoBehaviour
    {
        public Renderer dial;
        public bool on;
        Material dialMat;

        public float X => transform.position.x;
        public float Y => transform.position.y;

        void Awake() { dialMat = dial.material; Set(on); }

        public void Set(bool v)
        {
            on = v;
            if (dialMat == null) return;
            var c = v ? CuisineArt.Hex("#ffb040") : CuisineArt.Hex("#332211");
            dialMat.SetColor("_BaseColor", c);
            dialMat.SetColor("_EmissionColor", v ? c * 2.5f : Color.black);
        }
    }

    // Ampoule nue qui pend du plafond. Sa lumière sur le décor est précalculée (lightmap) :
    // à l'exécution, seuls l'ampoule émissive et son halo clignotent, sans lumière temps réel.
    public class Bulb : MonoBehaviour
    {
        public Renderer glow;
        public Renderer halo;
        Material glowMat, haloMat;
        Color col, haloCol;

        void Awake()
        {
            glowMat = glow.material; haloMat = halo.material;
            col = glowMat.GetColor("_BaseColor");
            haloCol = haloMat.GetColor("_BaseColor");
        }

        public void SetLevel(float k) => SetLevel(k, col);

        public void SetLevel(float k, Color c)
        {
            glowMat.SetColor("_BaseColor", c * Mathf.Max(.1f, k));
            var h = c; h.a = haloCol.a * k; haloMat.SetColor("_BaseColor", h);
            halo.enabled = k > .01f;
        }
    }
}
