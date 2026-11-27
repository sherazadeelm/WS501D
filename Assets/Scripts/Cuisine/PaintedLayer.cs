using UnityEngine;

namespace Cuisine
{
    // Calque de décor peint (SpriteRenderer). L'image est étirée pour remplir exactement « Taille Monde » (en mètres),
    // quelle que soit sa résolution : les créas peuvent remplacer l'image temporaire par leur dessin sans rien régler,
    // tant que les proportions sont les mêmes (voir « Taille conseillée »).
    // Plus le calque est loin de la caméra (z grand), plus il défile lentement : c'est l'effet de parallaxe.
    [ExecuteAlways, RequireComponent(typeof(SpriteRenderer))]
    public class PaintedLayer : MonoBehaviour
    {
        [Tooltip("Largeur × hauteur du calque dans la scène, en mètres")]
        public Vector2 worldSize = new Vector2(4, 4);
        [Tooltip("Pour les créas : taille de dessin conseillée, en pixels (2160 px = hauteur d'écran à cette profondeur)")]
        public string recommendedPixels;

        void Awake() => Fit();
        void OnValidate() => Fit();

        public void Fit()
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr == null || sr.sprite == null) return;
            var s = sr.sprite.bounds.size;
            if (s.x <= 0 || s.y <= 0) return;
            transform.localScale = new Vector3(worldSize.x / s.x, worldSize.y / s.y, 1);
        }
    }
}
