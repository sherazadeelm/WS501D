using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
    // Effets visuels : gerbes de particules et ondes qui s'élargissent au sol.
    public class Fx : MonoBehaviour
    {
        public ParticleSystem bursts;
        public Renderer wavePrefab;

        readonly List<(Transform t, Material m, float time, float dur, float max)> waves = new List<(Transform, Material, float, float, float)>();

        void Awake() { wavePrefab.gameObject.SetActive(false); }

        public void Burst(Vector3 p, int n, Color c)
        {
            var e = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                e.position = p;
                e.velocity = new Vector3((Random.value - .5f) * 4, 2 + Random.value * 3, (Random.value - .5f) * 4);
                e.startLifetime = .7f + Random.value * .5f;
                e.startSize = .1f + Random.value * .2f;
                e.startColor = c;
                bursts.Emit(e, 1);
            }
        }

        public void Burst(Vector3 p, int n, string hex) => Burst(p, n, CuisineArt.Hex(hex));

        public void Wave(Vector3 p, float max, float dur, Color c)
        {
            var r = Instantiate(wavePrefab, transform);
            r.gameObject.SetActive(true);
            r.transform.position = p + Vector3.up * .08f;
            r.transform.rotation = Quaternion.Euler(90, 0, 0);
            var m = r.material; m.SetColor("_BaseColor", c);
            waves.Add((r.transform, m, 0, dur, max));
        }

        void Update()
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.time += Time.deltaTime;
                float k = w.time / w.dur, r = 2 * (1 + k * w.max);
                w.t.localScale = new Vector3(r, r, 1);
                var c = w.m.GetColor("_BaseColor"); c.a = Mathf.Max(0, .85f * (1 - k)); w.m.SetColor("_BaseColor", c);
                if (k >= 1) { Destroy(w.t.gameObject); waves.RemoveAt(i); }
                else waves[i] = w;
            }
        }
    }
}
