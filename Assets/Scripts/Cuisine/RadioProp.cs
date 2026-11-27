using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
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
}
