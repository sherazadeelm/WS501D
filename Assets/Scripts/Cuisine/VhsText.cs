using TMPro;
using UnityEngine;

namespace Cuisine
{
    // Texte façon magnétoscope : deux copies décalées (rouge à gauche, cyan à droite) derrière le texte principal.
    // Style « affichage du caméscope » (Osd) : une seule copie, noire, décalée en bas à droite comme une ombre nette ;
    // le décalage rouge et cyan est gardé pour les titres et les grands moments.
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
                main.text = value;
                // l'ombre reste noire : sans les balises de couleur du texte principal
                red.text = IsOsd && value != null && (value.Contains("<color") || value.Contains("<alpha") || value.Contains("<#")) ? ColorTag.Replace(value, "") : value;
                cyan.text = value;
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

        public bool IsOsd { get; private set; }
        static readonly System.Text.RegularExpressions.Regex ColorTag = new System.Text.RegularExpressions.Regex("</?(color|alpha|#)[^>]*>");

        public void Osd(float shadow = 2.5f)
        {
            if (IsOsd) return;
            IsOsd = true;
            red.color = Color.black;
            red.tintAllSprites = true;      // les pictogrammes de la copie deviennent leur ombre, pas un doublon en couleur
            red.rectTransform.anchoredPosition = new Vector2(shadow, -shadow);
            red.transform.SetAsFirstSibling();
            cyan.gameObject.SetActive(false);
            var t = cur; cur = null; Text = t;   // réécrit l'ombre sans couleurs
        }

        // texte sur fond clair (bouton inversé) : ni ombre ni décalage
        public void NoShadow()
        {
            red.gameObject.SetActive(false);
            cyan.gameObject.SetActive(false);
        }

        public float Size
        {
            get => main.fontSize;
            set { main.fontSize = value; red.fontSize = value; cyan.fontSize = value; }
        }
    }
}
