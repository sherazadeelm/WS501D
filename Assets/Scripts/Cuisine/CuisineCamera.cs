using UnityEngine;

namespace Cuisine
{
    // Caméra de face, un peu en hauteur, qui suit le savon de côté avec un léger retard (comme dans le proto).
    // Elle tremble, zoome sur les coups réussis et se tourne vers le tueur à la fin.
    [RequireComponent(typeof(Camera))]
    public class CuisineCamera : MonoBehaviour
    {
        public CuisineGame game;
        public float distance = 8.4f;
        public float height = 2.5f;
        public float lookHeight = 1.3f;
        public float lead = 1.3f;
        public float minX = 6f, maxX = 51.5f;
        public float baseFov = 46f;

        Camera cam;
        Vector3 pos;

        void Awake()
        {
            cam = GetComponent<Camera>();
            pos = transform.position;
        }

        void LateUpdate()
        {
            var g = game; var s = g.soap;
            float dt = Time.deltaTime;
            float cx = Mathf.Clamp(s.X + s.Face * lead, minX, maxX);
            Vector3 target = new Vector3(cx, height + s.Y * .45f, -distance);
            Vector3 look = new Vector3(cx, lookHeight + s.Y * .45f, .6f);
            if (g.phase != CuisineGame.Phase.Play && g.director.killer.gameObject.activeSelf)
            {
                var k = g.director.killer.position;
                target = new Vector3(s.X + 1.4f, 1.5f, -5.6f);
                look = new Vector3(k.x - .5f, 2.2f, 0);
            }
            float f = 1 - Mathf.Pow(.0015f, dt);
            pos += (target - pos) * f;
            var p = pos;
            if (g.shake > 0)
            {
                p.x += (Random.value - .5f) * g.shake; p.y += (Random.value - .5f) * g.shake;
                g.shake = Mathf.Max(0, g.shake - dt * .8f);
            }
            p.y += g.bump; g.bump *= .82f;
            transform.position = p;
            transform.LookAt(look);
            cam.fieldOfView = baseFov + g.fovKick;
            g.fovKick *= Mathf.Pow(.02f, dt);
        }
    }
}
