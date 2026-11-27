using UnityEngine;

namespace Cuisine
{
    // Surface sur laquelle le savon peut monter (plan de travail, table, meuble) ou mur infranchissable.
    // La forme vient du BoxCollider invisible (à redimensionner dans la vue Scene) : le dessus du collider
    // est la hauteur où le savon se pose, ses côtés le bloquent. Le savon se déplace sur l'axe X à z = 0.
    [RequireComponent(typeof(BoxCollider))]
    public class SidePlatform : MonoBehaviour
    {
        [HideInInspector] public float x1, x2, top, y0;
        [Tooltip("Décoché : le savon passe à travers (porte enfoncée, par exemple)")]
        public bool on = true;

        public void Sync()
        {
            var b = GetComponent<BoxCollider>().bounds;
            x1 = b.min.x; x2 = b.max.x; top = b.max.y; y0 = b.min.y;
        }

        void OnDrawGizmos()
        {
            var c = GetComponent<BoxCollider>();
            if (!c) return;
            Gizmos.color = on ? new Color(.2f, 1, .3f, .9f) : new Color(.5f, .5f, .5f, .5f);
            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        }
    }
}
