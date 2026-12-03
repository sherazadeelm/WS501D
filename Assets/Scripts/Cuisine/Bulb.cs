using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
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
            halo.enabled = k > .01f && !PerfDebug.CutHalo;
        }
    }
}
