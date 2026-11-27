using UnityEngine;

namespace Cuisine
{
    // Obstacle au-dessus de la tête (casseroles, dessous de la table) : on ne passe dessous qu'en se baissant.
    // Le bas du BoxCollider invisible donne la hauteur libre.
    [RequireComponent(typeof(BoxCollider))]
    public class SideCeiling : MonoBehaviour
    {
        [HideInInspector] public float x1, x2, bottom;

        public void Sync()
        {
            var b = GetComponent<BoxCollider>().bounds;
            x1 = b.min.x; x2 = b.max.x; bottom = b.min.y;
        }

        void OnDrawGizmos()
        {
            var c = GetComponent<BoxCollider>();
            if (!c) return;
            Gizmos.color = new Color(1, .6f, .1f, .9f);
            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        }
    }
}
