using UnityEngine;

namespace Cuisine
{
    // Caméra de côté : elle regarde droit vers le mur du fond (+z), à hauteur fixe, et suit le savon horizontalement
    // avec un léger retard et une avance dans le sens de la marche. Les calques peints placés à des profondeurs
    // différentes défilent donc à des vitesses différentes (parallaxe), sans script supplémentaire.
    [RequireComponent(typeof(Camera))]
    public class CuisineCamera : MonoBehaviour
    {
        public CuisineGame game;
        [Tooltip("Distance entre la caméra et le plan de jeu (z = 0)")]
        public float distance = 10f;
        [Tooltip("Hauteur fixe de la caméra")]
        public float height = 2f;
        [Tooltip("Avance dans le sens de la marche")]
        public float lead = 1.3f;
        [Tooltip("Limites de la caméra en X : les bords de la pièce restent au bord de l'écran")]
        public float minX = 6.5f, maxX = 51.5f;
        public float baseFov = 40f;
        [Tooltip("Rapidité du suivi (plus grand = plus vif)")]
        public float follow = 4f;
        [Header("Vue du prototype web (0 = caméra droite, à hauteur fixe)")]
        [Tooltip("Inclinaison vers le bas, en degrés (prototype : 7,6°)")]
        public float pitch = 0f;
        [Tooltip("La caméra monte avec le savon quand il grimpe (prototype : 0,45)")]
        public float followY = 0f;

        Camera cam;
        float x, y, zoom;

        void Awake()
        {
            cam = GetComponent<Camera>();
            x = transform.position.x; y = 0;
        }

        void LateUpdate()
        {
            var g = game; var s = g.soap;
            float dt = Time.deltaTime;
            float tx = Mathf.Clamp(s.X + s.Face * lead, minX, maxX);
            float tz = 0;
            // fin de partie : on cadre le savon et le tueur, et on resserre le champ
            if (g.phase != CuisineGame.Phase.Play && g.phase != CuisineGame.Phase.Wait && g.director.killer.gameObject.activeSelf)
            {
                tx = Mathf.Clamp((s.X + g.director.killer.position.x) / 2, minX, maxX);
                tz = 1;
            }
            x += (tx - x) * (1 - Mathf.Exp(-follow * dt));
            y += (s.Y * followY - y) * (1 - Mathf.Exp(-follow * dt));
            zoom += (tz - zoom) * (1 - Mathf.Exp(-3 * dt));
            var p = new Vector3(x, height + y, -distance);
            if (g.shake > 0)
            {
                p.x += (Random.value - .5f) * g.shake; p.y += (Random.value - .5f) * g.shake;
                g.shake = Mathf.Max(0, g.shake - dt * .8f);
            }
            p.y += g.bump; g.bump *= .82f;
            cam.fieldOfView = baseFov - 10 * zoom + g.fovKick;
            // décors pixellisés : la caméra avance pixel par pixel (sur le plan de jeu), pour que les pixels ne grouillent pas
            if (PixelLook.SnapCamera)
            {
                float u = PixelLook.WorldPixel(cam, distance);
                p.x = PixelLook.Snap(p.x, u); p.y = PixelLook.Snap(p.y, u);
            }
            transform.SetPositionAndRotation(p, Quaternion.Euler(pitch, 0, 0));
            g.fovKick *= Mathf.Pow(.02f, dt);
        }
    }
}
