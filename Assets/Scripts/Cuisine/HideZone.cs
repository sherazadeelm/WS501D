using UnityEngine;

namespace Cuisine
{
    // Cachette (sous la table) : baissé dans la largeur du BoxCollider, le savon est caché et le bruit baisse vite.
    [RequireComponent(typeof(BoxCollider))]
    public class HideZone : MonoBehaviour
    {
        [HideInInspector] public float x1, x2;

        public void Sync()
        {
            var b = GetComponent<BoxCollider>().bounds;
            x1 = b.min.x; x2 = b.max.x;
        }

        void OnDrawGizmos()
        {
            var c = GetComponent<BoxCollider>();
            if (!c) return;
            Gizmos.color = new Color(.4f, .6f, 1, .9f);
            Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
        }
    }
}
