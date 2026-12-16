using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace Cuisine
{
    // Ombre noire nette sous un texte (style affichage de caméscope) : une copie du texte, décalée en bas à droite.
    // Une simple copie plutôt que l'« underlay » de TextMeshPro, dont la variante de shader peut manquer dans le build WebGL.
    public class ShadowText : MonoBehaviour
    {
        public TMP_Text source;
        TMP_Text copy;
        string last;
        static readonly Regex ColorTag = new Regex("</?color[^>]*>");

        public static ShadowText Add(TMP_Text t, float offset = 2.5f)
        {
            if (t.TryGetComponent(out ShadowText existing)) return existing;
            var go = new GameObject(t.name + " (ombre)", typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(t.transform.parent, false);
            r.SetSiblingIndex(t.transform.GetSiblingIndex());   // juste derrière le texte
            var src = t.rectTransform;
            r.anchorMin = src.anchorMin; r.anchorMax = src.anchorMax; r.pivot = src.pivot; r.sizeDelta = src.sizeDelta;
            var c = go.AddComponent<TextMeshProUGUI>();
            c.font = t.font; c.raycastTarget = false; c.color = Color.black; c.tintAllSprites = true;
            var s = t.gameObject.AddComponent<ShadowText>();
            s.source = t; s.copy = c; s.offset = offset;
            s.Sync(true);
            return s;
        }

        float offset;

        void LateUpdate() => Sync(false);

        void Sync(bool force)
        {
            if (!copy) return;
            var src = source.rectTransform; var r = copy.rectTransform;
            r.anchorMin = src.anchorMin; r.anchorMax = src.anchorMax; r.pivot = src.pivot; r.sizeDelta = src.sizeDelta;
            r.anchoredPosition = src.anchoredPosition + new Vector2(offset, -offset);
            r.localScale = src.localScale;
            copy.enabled = source.enabled && source.gameObject.activeInHierarchy;
            var a = source.color.a * source.alpha;
            copy.color = new Color(0, 0, 0, a);
            if (!force && source.text == last && copy.fontSize == source.fontSize) return;
            last = source.text;
            copy.text = last != null && last.Contains("<color") ? ColorTag.Replace(last, "") : last;
            copy.fontSize = source.fontSize; copy.alignment = source.alignment; copy.characterSpacing = source.characterSpacing;
            copy.textWrappingMode = source.textWrappingMode; copy.overflowMode = source.overflowMode; copy.lineSpacing = source.lineSpacing;
            copy.font = source.font;
        }

        void OnDisable() { if (copy) copy.enabled = false; }
        void OnDestroy() { if (copy) Destroy(copy.gameObject); }
    }
}
