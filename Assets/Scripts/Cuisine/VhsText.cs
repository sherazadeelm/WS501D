using TMPro;
using UnityEngine;

namespace Cuisine
{
    // Texte façon magnétoscope : deux copies décalées (rouge à gauche, cyan à droite) derrière le texte principal.
    [RequireComponent(typeof(CanvasGroup))]
    public class VhsText : MonoBehaviour
    {
        public TMP_Text main, red, cyan;
        CanvasGroup group;
        string cur;

        CanvasGroup G => group ? group : (group = GetComponent<CanvasGroup>());

        public string Text
        {
            get => cur;
            set
            {
                if (value == cur) return;
                cur = value;
                main.text = value; red.text = value; cyan.text = value;
            }
        }

        public Color Color
        {
            get => main.color;
            set { main.color = value; }
        }

        public float Alpha
        {
            get => G.alpha;
            set => G.alpha = value;
        }

        public RectTransform Rect => (RectTransform)transform;
    }
}
