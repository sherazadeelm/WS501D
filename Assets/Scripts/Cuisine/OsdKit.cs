using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // Style « caméscope 1998 » commun à toutes les interfaces (maison, poursuite, menus) :
    // couleurs, compteur de bande, barre de rythme en bande de cassette, jauges en segments, bouton de magnétoscope.
    public static class OsdKit
    {
        // une couleur = un sens
        public static readonly Color White = CuisineArt.Hex("#f4f1e8"), Grey = CuisineArt.Hex("#b3a99d"), Gold = CuisineArt.Hex("#f2c94c"),
                                     Red = CuisineArt.Hex("#ff3b4e"), Orange = CuisineArt.Hex("#ff9a3c"), Cyan = CuisineArt.Hex("#6fdcff"),
                                     NoteIdle = new Color(1, 1, 1, .5f), SegOff = new Color(1, 1, 1, .12f);

        // score en compteur de bande : « 001 500 »
        public static string Counter(int v)
        {
            string s = Mathf.Clamp(v, 0, 999999).ToString("000000");
            return s.Substring(0, 3) + " " + s.Substring(3);
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static Image Img(RectTransform r, Color c)
        {
            var im = r.gameObject.AddComponent<Image>(); im.color = c; im.raycastTarget = false;
            return im;
        }

        // ---------------- barre de rythme ----------------
        // fond noir, bords fins, graduations : grandes sur les temps, petites sur les demi-temps
        public static void TapeTrack(RectTransform track)
        {
            if (!track.TryGetComponent(out Image bg)) bg = track.gameObject.AddComponent<Image>();
            bg.sprite = null; bg.color = new Color(0, 0, 0, .62f); bg.raycastTarget = false;
            foreach (float y in new[] { 0f, 1f })
                Img(Rect("Bord", track, new Vector2(0, y), new Vector2(1, y), new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, 2)), new Color(1, 1, 1, .45f));
            for (int i = 0; i <= 8; i++)
            {
                bool beat = i % 2 == 0; float x = i / 8f, h = beat ? 11 : 6;
                foreach (float y in new[] { 0f, 1f })
                    Img(Rect("Graduation", track, new Vector2(x, y), new Vector2(x, y), new Vector2(.5f, y), Vector2.zero, new Vector2(2, h)), new Color(1, 1, 1, beat ? .75f : .35f));
            }
        }

        // tête de lecture : un trait sur toute la bande et un petit triangle au-dessus (couleur : qui joue)
        public static RectTransform Head(RectTransform track, TMP_FontAsset font, out Image line, out TextMeshProUGUI tri)
        {
            var head = Rect("TeteDeLecture", track, new Vector2(0, 0), new Vector2(0, 1), new Vector2(.5f, .5f), Vector2.zero, new Vector2(10, 0));
            line = Img(Rect("Trait", head, new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(.5f, .5f), Vector2.zero, new Vector2(3, 8)), White);
            var tr = Rect("Triangle", head, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(40, 30));
            tri = tr.gameObject.AddComponent<TextMeshProUGUI>();
            tri.font = font; tri.fontSize = 40; tri.alignment = TextAlignmentOptions.Bottom; tri.raycastTarget = false;
            tri.textWrappingMode = TextWrappingModes.NoWrap; tri.overflowMode = TextOverflowModes.Overflow;
            tri.text = "<sprite name=\"head\">"; tri.tintAllSprites = true; tri.color = White;
            return head;
        }

        // une note : un carré (une tenue : une barre) avec une ombre nette ; on colore l'image rendue
        public static Image Note(RectTransform track, float x, float w, float h)
        {
            var sh = Rect("Note", track, new Vector2(x, .5f), new Vector2(x, .5f), new Vector2(0, .5f), new Vector2(6, -3), new Vector2(w, h));
            Img(sh, new Color(0, 0, 0, .8f));
            return Img(Rect("Case", sh, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(-3, 3), Vector2.zero), NoteIdle);
        }

        public static void ClearNotes(List<Image> notes)
        {
            foreach (var im in notes) if (im) Object.Destroy(im.transform.parent.gameObject);
            notes.Clear();
        }

        // ---------------- jauge en segments ----------------
        public static Image[] Segments(RectTransform row, float x0, int count, float cw = 10, float gap = 3, float ch = 22)
        {
            var back = Img(Rect("Cases", row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x0 - 4, 0), new Vector2(count * (cw + gap) + 5, ch + 8)), new Color(0, 0, 0, .55f));
            var cells = new Image[count];
            for (int i = 0; i < count; i++)
                cells[i] = Img(Rect("Case", row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x0 + i * (cw + gap), 0), new Vector2(cw, ch)), White);
            return cells;
        }

        public static void Fill(Image[] cells, float v, System.Func<int, Color> col)
        {
            int n = cells.Length, lit = Mathf.Clamp(Mathf.CeilToInt(v * n - .001f), 0, n);
            for (int i = 0; i < n; i++) cells[i].color = i < lit ? col(i) : SegOff;
        }

        // ---------------- bouton de magnétoscope ----------------
        // ligne choisie inversée : fond blanc, texte noir, précédée de ▶
        public static void VcrButton(Image bg, VhsText label, string text)
        {
            bg.sprite = null; bg.color = White;
            label.NoShadow();
            label.Color = new Color(.04f, .03f, .03f);
            label.main.tintAllSprites = true;
            label.Text = Pad.Play + " " + text;
            Fit(bg, label);
        }

        public static void Fit(Image bg, VhsText label)
        {
            label.main.ForceMeshUpdate();
            float w = Mathf.Max(260, label.main.GetPreferredValues(label.Text).x + 80);
            bg.rectTransform.sizeDelta = new Vector2(w, 72);
            label.Rect.sizeDelta = new Vector2(w, 72);
        }
    }
}
