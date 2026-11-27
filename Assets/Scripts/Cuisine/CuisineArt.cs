using UnityEngine;
using UnityEngine.Rendering;

namespace Cuisine
{
    // Matériaux URP et textures peintes par le code (murs, sol en damier, taches, formes d'interface).
    // Utilisé par le constructeur de scène, qui enregistre le résultat en fichiers dans le projet.
    public static class CuisineArt
    {
        // ---------------- matériaux ----------------
        public static Material Lit(Color c, float smooth = .1f, float metal = 0f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        public static Material Unlit(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            return m;
        }

        public static Material WithTex(this Material m, Texture t, Vector2? tiling = null)
        {
            m.SetTexture("_BaseMap", t);
            m.SetTexture("_MainTex", t);
            if (tiling.HasValue)
            {
                m.SetTextureScale("_BaseMap", tiling.Value);
                m.SetTextureScale("_MainTex", tiling.Value);
            }
            return m;
        }

        public static Material Emissive(this Material m, Color e)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", e);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return m;
        }

        public static Material Transparent(this Material m, bool additive = false)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_AlphaToMask", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        public static Material Cutout(this Material m, float cutoff = .35f)
        {
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            return m;
        }

        public static Color Hex(string h, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            c.a = a;
            return c;
        }

        // ---------------- peinture ----------------
        public class Painter
        {
            public readonly int W, H;
            public readonly Color[] px;
            readonly System.Random rnd;

            public Painter(int w, int h, Color bg, int seed)
            {
                W = w; H = h; px = new Color[w * h];
                for (int i = 0; i < px.Length; i++) px[i] = bg;
                rnd = new System.Random(seed);
            }

            public float R() => (float)rnd.NextDouble();

            // y = 0 en haut, comme dans le canvas du proto
            public void Blend(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                int i = (H - 1 - y) * W + x;
                var d = px[i];
                float a = c.a, oa = a + d.a * (1 - a);
                if (oa <= 0) { px[i] = Color.clear; return; }
                px[i] = new Color((c.r * a + d.r * d.a * (1 - a)) / oa, (c.g * a + d.g * d.a * (1 - a)) / oa, (c.b * a + d.b * d.a * (1 - a)) / oa, oa);
            }

            // efface une zone (rend les pixels transparents) : trou de la fenêtre, vide sous la table…
            public void Clear(float x, float y, float w, float h)
            {
                for (int j = Mathf.Max(0, (int)y); j < Mathf.Min(H, (int)(y + h)); j++)
                    for (int i = Mathf.Max(0, (int)x); i < Mathf.Min(W, (int)(x + w)); i++) px[(H - 1 - j) * W + i] = Color.clear;
            }

            public void Rect(float x, float y, float w, float h, Color c)
            {
                for (int j = Mathf.Max(0, (int)y); j < Mathf.Min(H, (int)(y + h)); j++)
                    for (int i = Mathf.Max(0, (int)x); i < Mathf.Min(W, (int)(x + w)); i++) Blend(i, j, c);
            }

            // tache floue en dégradé radial (la « crasse » du proto)
            public void Blob(float cx, float cy, float rx, float ry, Color c)
            {
                for (int j = (int)(cy - ry); j <= (int)(cy + ry); j++)
                    for (int i = (int)(cx - rx); i <= (int)(cx + rx); i++)
                    {
                        float dx = (i - cx) / rx, dy = (j - cy) / ry, d = dx * dx + dy * dy;
                        if (d >= 1) continue;
                        var k = c; k.a *= 1 - Mathf.Sqrt(d);
                        Blend(((i % W) + W) % W, j, k);
                    }
            }

            public void Disc(float cx, float cy, float r, Color c, float soft = 1f)
            {
                for (int j = (int)(cy - r - 1); j <= (int)(cy + r + 1); j++)
                    for (int i = (int)(cx - r - 1); i <= (int)(cx + r + 1); i++)
                    {
                        float d = Mathf.Sqrt((i - cx) * (i - cx) + (j - cy) * (j - cy));
                        float a = Mathf.Clamp01(r - d + soft * .5f) ;
                        if (a <= 0) continue;
                        var k = c; k.a *= Mathf.Min(1, a);
                        Blend(i, j, k);
                    }
            }

            public void Grime(int n, Color c, float amin, float amax, float rmin, float rmax, float hMax = -1)
            {
                if (hMax < 0) hMax = H;
                for (int i = 0; i < n; i++)
                {
                    float x = R() * W, y = R() * hMax, r = rmin + R() * (rmax - rmin);
                    var k = c; k.a = amin + R() * (amax - amin);
                    Blob(x, y, r, r * (.5f + R()), k);
                }
            }

            public Texture2D ToTexture(string name, bool repeat = true)
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = name };
                t.SetPixels(px);
                t.Apply();
                t.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                return t;
            }
        }

        // mur de la cuisine : 4 m × 4 m, plâtre taché, lambris en bas, plinthe, coulures et sang
        public static Texture2D KitchenWall(string plaster = "#5f6a4a", string wains = "#5a5136", string rail = "#8a8466", int blood = 6, int seed = 9)
        {
            const int S = 512; float m = S / 4f;
            var p = new Painter(S, S, Hex(plaster), seed);
            p.Grime(70, Hex("#1c1e0e"), .05f, .28f, 20, 120);
            p.Grime(30, Hex("#fffff0"), .02f, .07f, 30, 90);
            for (int i = 0; i < 18; i++)
            {
                float x = p.R() * S, len = 20 + p.R() * 120, w = 1 + p.R() * 3;
                p.Rect(x, p.R() * 30, w, len, Hex("#2a2a12", .25f + p.R() * .35f));
            }
            if (wains != null)
            {
                float top = S - 1.3f * m, bas = S - .15f * m;
                p.Rect(0, top, S, bas - top, Hex(wains));
                for (int x = 0; x < S; x += 22) { p.Rect(x, top, 2, bas - top, new Color(0, 0, 0, .35f)); p.Rect(x + 2, top, 2, bas - top, new Color(1, 1, 1, .06f)); }
                p.Rect(0, top - 6, S, 4, new Color(0, 0, 0, .45f));
                p.Rect(0, top - 12, S, 7, Hex(rail));
            }
            p.Rect(0, S - .15f * m, S, .15f * m, Hex("#151a18"));
            for (int y = 0; y < S * .35f; y++) p.Rect(0, y, S, 1, new Color(0, 0, 0, .55f * (1 - y / (S * .35f))));
            p.Grime(blood, Hex("#6e0a12"), .3f, .7f, 6, 26, S * .7f);
            return p.ToTexture("CuisineMur");
        }

        // sol en damier de la cuisine (10 × 10 carreaux pour 4 m)
        public static Texture2D CheckerFloor(int seed = 8)
        {
            const int S = 512, n = 10; float s = S / (float)n;
            var p = new Painter(S, S, Hex("#4b5236"), seed);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    p.Rect(i * s, j * s, s + 1, s + 1, (i + j) % 2 == 1 ? Hex("#14160c", .55f) : new Color(1, 1, 1, p.R() * .05f));
            for (int k = 0; k <= n; k++) { p.Rect(k * s - 1.5f, 0, 3, S, new Color(0, 0, 0, .5f)); p.Rect(0, k * s - 1.5f, S, 3, new Color(0, 0, 0, .5f)); }
            p.Grime(60, Hex("#0a0a08"), .08f, .35f, 20, 110);
            p.Grime(10, Hex("#5a080e"), .2f, .5f, 8, 30);
            return p.ToTexture("CuisineSol");
        }

        public static Texture2D WoodFloor(int seed = 13)
        {
            const int S = 512;
            var p = new Painter(S, S, Hex("#3a3128"), seed);
            for (int y = 0; y < S; y += 32)
            {
                float l = p.R() * 30 - 15;
                p.Rect(0, y, S, 32, l > 0 ? new Color(1, 1, 1, l / 300) : new Color(0, 0, 0, -l / 300));
                p.Rect(0, y, S, 2, new Color(0, 0, 0, .6f));
                for (int k = 0; k < 3; k++) p.Rect(p.R() * S, y, 2, 32, new Color(0, 0, 0, .6f));
            }
            p.Grime(60, Hex("#0a0a08"), .08f, .35f, 20, 110);
            return p.ToTexture("Parquet");
        }

        // tache de sang : une flaque ronde avec des éclaboussures (blanche, teintée par le matériau)
        public static Texture2D Splat(int seed = 1)
        {
            const int S = 256; float c = S / 2f;
            var p = new Painter(S, S, Color.clear, seed);
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float dx = (i - c) / (S * .3f), dy = (j - c) / (S * .26f);
                    if (dx * dx + dy * dy < 1) p.Blend(i, j, Color.white);
                }
            for (int k = 0; k < 14; k++)
            {
                float a = p.R() * Mathf.PI * 2, r = S * (.22f + p.R() * .2f), rr = S * (.03f + p.R() * .07f);
                p.Disc(c + Mathf.Cos(a) * r, c + Mathf.Sin(a) * r, rr, Color.white);
            }
            return p.ToTexture("Tache", false);
        }

        public static Texture2D Ring(int size = 256, float inner = .9f)
        {
            var p = new Painter(size, size, Color.clear, 1);
            float c = size / 2f, r1 = c - 2, r0 = r1 * inner;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float d = Mathf.Sqrt((i - c) * (i - c) + (j - c) * (j - c));
                    float a = Mathf.Clamp01(r1 - d) * Mathf.Clamp01(d - r0);
                    if (a > 0) p.Blend(i, j, new Color(1, 1, 1, a));
                }
            return p.ToTexture("Anneau", false);
        }

        public static Texture2D SoftDisc(int size = 128, float hard = .25f)
        {
            var p = new Painter(size, size, Color.clear, 1);
            float c = size / 2f;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float d = Mathf.Sqrt((i - c) * (i - c) + (j - c) * (j - c)) / c;
                    if (d >= 1) continue;
                    float a = d < hard ? 1 : Mathf.Pow(1 - (d - hard) / (1 - hard), 2) * .9f;
                    p.Blend(i, j, new Color(1, 1, 1, a));
                }
            return p.ToTexture("Halo", false);
        }

        public static Texture2D Disc(int size = 128)
        {
            var p = new Painter(size, size, Color.clear, 1);
            p.Disc(size / 2f, size / 2f, size / 2f - 2, Color.white, 2);
            return p.ToTexture("Disque", false);
        }

        // goutte d'eau (indicateur au-dessus du savon) : contour blanc, intérieur blanc à remplir
        public static Texture2D Drop(bool outline)
        {
            const int W = 64, H = 84;
            var p = new Painter(W, H, Color.clear, 1);
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float d = DropDist(i, j);
                    float a = outline ? Mathf.Clamp01(1 - Mathf.Abs(d) / 2.5f) : Mathf.Clamp01(-d);
                    if (a > 0) p.Blend(i, j, new Color(1, 1, 1, a));
                }
            return p.ToTexture(outline ? "GoutteContour" : "GoutteFond", false);
        }

        // distance signée approximative à la forme de goutte (pointe en haut, cercle en bas)
        static float DropDist(float x, float y)
        {
            float cx = 32, cy = 56, r = 26;
            float dCircle = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
            if (y >= cy) return dCircle;
            float k = Mathf.InverseLerp(4, cy, y);
            float half = r * Mathf.Sin(k * Mathf.PI / 2);
            float dCone = Mathf.Abs(x - cx) - half;
            if (y < 4) dCone = Mathf.Max(dCone, 4 - y);
            return Mathf.Min(dCone, dCircle);
        }

        public static Texture2D Vignette(int size = 256)
        {
            var p = new Painter(size, size, Color.clear, 1);
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float dx = (i - size / 2f) / (size / 2f), dy = (j - size * .55f) / (size / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((d - .55f) / .45f);
                    p.Blend(i, j, new Color(1, 1, 1, a));
                }
            return p.ToTexture("Vignette", false);
        }

        // remplissage segmenté des jauges, avec le dégradé du proto
        public static Texture2D GaugeFill(Gradient g, string name)
        {
            const int W = 440, H = 16;
            var p = new Painter(W, H, Color.clear, 1);
            for (int i = 0; i < W; i++)
            {
                bool on = (i % 15) < 11;
                if (!on) continue;
                var c = g.Evaluate(i / (float)(W - 1));
                for (int j = 0; j < H; j++) p.Blend(i, j, c);
            }
            return p.ToTexture(name, false);
        }

        public static Gradient Grad(params (float t, string col)[] keys)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) ck[i] = new GradientColorKey(Hex(keys[i].col), keys[i].t);
            g.SetKeys(ck, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }

        public static Texture2D Square(int size = 32)
        {
            var p = new Painter(size, size, Color.white, 1);
            return p.ToTexture("Carre", false);
        }
    }
}
