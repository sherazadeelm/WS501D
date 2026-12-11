using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Montre qu'un meuble se grimpe : une flèche « ^ » qui monte et descend au-dessus quand le savon est en bas,
    // juste à côté (pas de liseré : le décor doit rester visible).
    // Plus fort quand une tache attend en hauteur (sur ce meuble ou sur le suivant).
    // Créé par le constructeur de la salle de bain sur chaque SidePlatform « meuble » (pas les murs).
    public class ClimbHint : MonoBehaviour
    {
        public float x1, x2, top;
        public Renderer edge, halo;
        public Transform arrow;
        public Renderer[] arrowParts;
        [Tooltip("Couleur du liseré et de la flèche")]
        public Color color = new Color(1f, .83f, .42f);

        CuisineGame game;
        Material edgeM, haloM;
        Material[] arrowM;
        float arrowA, edgeA;
        Vector3 arrowBase;

        void Start()
        {
            game = FindFirstObjectByType<CuisineGame>();
            if (edge) edgeM = edge.material;
            if (halo) haloM = halo.material;
            arrowM = arrowParts.Select(r => r.material).ToArray();
            arrowBase = arrow.localPosition;
        }

        void LateUpdate()
        {
            if (game == null || game.soap == null) return;
            var s = game.soap;
            float cx = (x1 + x2) / 2, half = (x2 - x1) / 2;
            float dx = Mathf.Max(0, Mathf.Abs(s.X - cx) - half);
            bool below = s.Y < top - .25f;
            bool stainUp = game.stains != null && game.stains.Any(st => st && !st.done && st.Y >= top - .2f && st.X > x1 - 3 && st.X < x2 + 3);
            bool watched = game.director && game.director.WatchActive(game.clock.Now);

            // pulsation sur le temps de la musique
            float ph = game.clock ? Mathf.Repeat((float)((game.clock.Now - game.clock.T0) / game.Spb), 1) : Mathf.Repeat(Time.time, 1);
            float pulse = Mathf.Exp(-ph * 5);

            float wantEdge = watched ? .1f : below && dx < 2.5f ? (stainUp ? 1 : .7f) : stainUp ? .55f : .3f;
            float wantArrow = !watched && below && dx < 2.2f ? (stainUp ? 1 : .55f) : 0;
            float dt = Time.deltaTime;
            edgeA = Mathf.MoveTowards(edgeA, wantEdge, dt * 2);
            arrowA = Mathf.MoveTowards(arrowA, wantArrow, dt * 3);

            if (edgeM) Set(edgeM, edgeA * (.55f + .45f * pulse));
            if (haloM) Set(haloM, edgeA * (.04f + .12f * pulse));   // lueur légère : le meuble doit rester lisible
            foreach (var m in arrowM) Set(m, arrowA * (.6f + .4f * pulse));
            arrow.gameObject.SetActive(arrowA > .01f);
            arrow.localPosition = arrowBase + Vector3.up * (Mathf.Sin(Time.time * 5) * .08f + pulse * .06f);
        }

        void Set(Material m, float a)
        {
            var c = color; c.a = Mathf.Clamp01(a); m.SetColor("_BaseColor", c);
        }
    }
}
