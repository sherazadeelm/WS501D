using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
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
}
