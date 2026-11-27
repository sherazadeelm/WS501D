using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
    public class WaterPuddle : MonoBehaviour
    {
        public Renderer disc;
        public Renderer shine;
        public Transform drop;
        public Renderer ripplePrefab;

        public float X => transform.position.x;
        public float Y => transform.position.y;

        Material discMat, shineMat;
        Color discBase;
        float ph;
        bool splashed;
        readonly List<(Transform t, Material m, float k)> ripples = new List<(Transform, Material, float)>();

        void Awake()
        {
            discMat = disc.material;
            discBase = discMat.GetColor("_BaseColor");
            shineMat = shine.material;
            ph = Random.value * 3;
        }

        // reflets, goutte qui tombe du plafond, ronds dans l'eau
        void Update()
        {
            float ts = Time.time;
            var dc = discBase * (.85f + .2f * Mathf.Sin(ts * 2.6f + X)); dc.a = discBase.a; discMat.SetColor("_BaseColor", dc);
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
}
