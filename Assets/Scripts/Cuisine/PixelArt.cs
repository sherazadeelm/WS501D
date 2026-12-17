using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // Pixel art de l'interface, dessiné au lancement : de petites textures en filtrage Point, affichées à ×4.
    // Le décalage rouge / cyan des vieilles cassettes est cuit dans l'image (une colonne de chaque côté des pixels pleins) :
    // il ne coûte rien au rendu, sans post-traitement (borne sans carte graphique).
    public static class PixelArt
    {
        // un pixel rétro = 4 px de l'écran 1920×1080
        public const int P = 4;
        static readonly Color FringeL = new Color(1f, .16f, .27f, .45f), FringeR = new Color(.24f, .82f, 1f, .45f);

        // une image à peindre, origine en haut à gauche (comme sur la maquette)
        public class Painter
        {
            public readonly int W, H;
            readonly Color[] px;
            public Painter(int w, int h) { W = w; H = h; px = new Color[w * h]; }

            int I(int x, int y) => (H - 1 - y) * W + x;
            public void Px(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < W && y < H) px[I(x, y)] = c; }
            public Color Get(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? px[I(x, y)] : Color.clear;
            public void Box(int x, int y, int w, int h, Color c) { for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Px(x + i, y + j, c); }

            // un dessin en lignes de caractères ; un caractère absent de la palette reste transparent
            public void Rows(string[] rows, int x, int y, Dictionary<char, Color> pal)
            {
                for (int j = 0; j < rows.Length; j++)
                    for (int i = 0; i < rows[j].Length; i++)
                        if (pal.TryGetValue(rows[j][i], out var c)) Px(x + i, y + j, c);
            }

            // rouge à gauche, cyan à droite de chaque pixel plein qui touche le vide
            public void Fringe()
            {
                var src = (Color[])px.Clone();
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        if (src[I(x, y)].a < .5f) continue;
                        if (x > 0 && src[I(x - 1, y)].a < .05f && Get(x - 1, y).a < .05f) Px(x - 1, y, FringeL);
                        if (x < W - 1 && src[I(x + 1, y)].a < .05f && Get(x + 1, y).a < .05f) Px(x + 1, y, FringeR);
                    }
            }

            // ombre noire d'un pixel en bas à droite de chaque pixel plein : lisible sur n'importe quel décor
            public void Shadow(float alpha = .75f)
            {
                var src = (Color[])px.Clone();
                var sh = new Color(0, 0, 0, alpha);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (src[I(x, y)].a >= .5f && Get(x + 1, y + 1).a < .05f) Px(x + 1, y + 1, sh);
            }

            public Sprite ToSprite(string name, bool repeat = false)
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false)
                {
                    name = name, filterMode = FilterMode.Point,
                    wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp
                };
                t.SetPixels(px);
                t.Apply(false, true);
                var s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                s.name = name;
                return s;
            }
        }

        // un dessin en lignes, avec une colonne de marge de chaque côté pour le décalage
        public static Sprite Art(string name, string[] rows, Dictionary<char, Color> pal, bool fringe = true)
        {
            int m = fringe ? 1 : 0;
            var p = new Painter(rows[0].Length + 2 * m, rows.Length);
            p.Rows(rows, m, 0, pal);
            if (fringe) p.Fringe();
            return p.ToSprite(name);
        }

        // un dessin en lignes avec une ombre noire (pas de décalage rouge / cyan : les notes gardent leur couleur franche).
        // Même marge à gauche que Art, pour se placer pareil ; l'ombre déborde d'un pixel à droite et en bas.
        public static Sprite ArtShadow(string name, string[] rows, Dictionary<char, Color> pal)
        {
            var p = new Painter(rows[0].Length + 2, rows.Length + 1);
            p.Rows(rows, 1, 0, pal);
            p.Shadow();
            return p.ToSprite(name);
        }

        public static Dictionary<char, Color> Pal(params (char ch, string hex)[] e)
        {
            var d = new Dictionary<char, Color>();
            foreach (var (ch, hex) in e) d[ch] = CuisineArt.Hex(hex);
            return d;
        }

        // une image UI posée par son coin haut gauche ; sans sprite, c'est un rectangle de couleur
        public static Image Img(string name, Transform parent, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            var im = go.AddComponent<Image>();
            im.sprite = s; im.color = c; im.raycastTarget = false;
            if (s) r.sizeDelta = s.rect.size * P;
            return im;
        }

        // place un RectTransform (pivot en haut à gauche) au pixel rétro (x, y) du parent, origine en haut à gauche
        public static void At(RectTransform r, float x, float y) => r.anchoredPosition = new Vector2(Mathf.Round(x) * P, -Mathf.Round(y) * P);
        public static void Size(RectTransform r, float w, float h) => r.sizeDelta = new Vector2(Mathf.Round(w) * P, Mathf.Round(h) * P);
    }
}
