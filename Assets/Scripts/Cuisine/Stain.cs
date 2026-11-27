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
}
