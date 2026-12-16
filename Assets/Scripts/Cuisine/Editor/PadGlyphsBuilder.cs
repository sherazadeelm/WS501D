using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;

namespace Cuisine.EditorTools
{
    // Pictogrammes des commandes de la borne, en pixel art, utilisables dans tous les textes :
    // <sprite name="b0"> … <sprite name="b5"> : le bloc des 6 boutons (3 4 5 en haut, 0 1 2 en bas), le bouton à presser allumé ;
    // <sprite name="st_up">, st_down, st_lr, st_left, st_right, stick : le stick et sa direction ;
    // <sprite name="box_on">, box_off : petites cases (taches propres, couches de musique) ; play : le triangle ▶ du caméscope ;
    // head : le triangle de la tête de lecture.
    // Menu : Cuisine > Construire les pictogrammes de la borne. Crée Assets/Resources/Ui/BoutonsBorne(.png/.asset)
    // et en fait le jeu de pictogrammes par défaut de TextMeshPro.
    public static class PadGlyphsBuilder
    {
        const string Dir = "Assets/Resources/Ui";
        const string PngPath = Dir + "/BoutonsBorne.png";
        const string AssetPath = Dir + "/BoutonsBorne.asset";
        const int Px = 3;          // un pixel du dessin = 3 pixels de texture (net, sans flou)
        const int CellW = 30, CellH = 18;   // taille d'une case du dessin, en pixels du dessin

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Ink = new Color32(244, 241, 232, 255);     // blanc de l'affichage
        static readonly Color32 Dim = new Color32(150, 142, 130, 255);     // boutons qu'on ne presse pas
        static readonly Color32 Lit = new Color32(242, 201, 76, 255);      // le bouton à presser
        static readonly Color32 LitHi = new Color32(255, 244, 196, 255);
        static readonly Color32 Shadow = new Color32(0, 0, 0, 255);

        class Cell { public string name; public Color32[,] px = new Color32[CellW, CellH]; public int w = CellW; }

        [MenuItem("Cuisine/Construire les pictogrammes de la borne")]
        public static void Build()
        {
            var cells = new List<Cell>();
            for (int b = 0; b < 6; b++) cells.Add(Buttons("b" + b, b));
            cells.Add(Stick("stick", 0, 0));
            cells.Add(Stick("st_up", 0, 1));
            cells.Add(Stick("st_down", 0, -1));
            cells.Add(Stick("st_left", -1, 0));
            cells.Add(Stick("st_right", 1, 0));
            cells.Add(Stick("st_lr", 2, 0));
            cells.Add(Box("box_on", true));
            cells.Add(Box("box_off", false));
            cells.Add(Play("play"));
            cells.Add(Head("head"));

            int cols = 4, rows = (cells.Count + cols - 1) / cols;
            int tw = cols * CellW * Px, th = rows * CellH * Px;
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            var all = new Color32[tw * th];
            for (int i = 0; i < cells.Count; i++)
            {
                int cx = (i % cols) * CellW * Px, cy = th - (i / cols + 1) * CellH * Px;
                for (int x = 0; x < CellW; x++)
                    for (int y = 0; y < CellH; y++)
                    {
                        var c = cells[i].px[x, CellH - 1 - y];
                        for (int u = 0; u < Px; u++) for (int v = 0; v < Px; v++)
                            all[(cy + y * Px + v) * tw + cx + x * Px + u] = c;
                    }
            }
            tex.SetPixels32(all); tex.Apply();
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(PngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PngPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(PngPath);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath);

            var sa = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(AssetPath);
            if (!sa)
            {
                sa = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                AssetDatabase.CreateAsset(sa, AssetPath);
            }
            // version du format posée avant tout accès aux tables (sinon TMP tente une conversion d'un ancien format vide)
            var so = new SerializedObject(sa);
            var ver = so.FindProperty("m_Version");
            if (ver != null && string.IsNullOrEmpty(ver.stringValue)) { ver.stringValue = "1.1.0"; so.ApplyModifiedPropertiesWithoutUndo(); }
            var mat = sa.material;
            if (!mat)
            {
                mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "BoutonsBorne Material" };
                AssetDatabase.AddObjectToAsset(mat, sa);
                sa.material = mat;
            }
            mat.mainTexture = sheet;
            sa.spriteSheet = sheet;
            sa.spriteGlyphTable.Clear();
            sa.spriteCharacterTable.Clear();
            // taille du dessin dans le texte : la hauteur d'une case ≈ la hauteur des capitales
            var face = new FaceInfo { pointSize = CellH * Px, scale = 1, ascentLine = CellH * Px * .8f, lineHeight = CellH * Px, descentLine = -CellH * Px * .2f, baseline = 0 };
            sa.faceInfo = face;
            for (int i = 0; i < cells.Count; i++)
            {
                int gx = (i % cols) * CellW * Px, gy = th - (i / cols + 1) * CellH * Px;
                int w = cells[i].w * Px, h = CellH * Px;
                var glyph = new TMP_SpriteGlyph
                {
                    index = (uint)i,
                    metrics = new GlyphMetrics(w, h, 0, h * .8f, w + Px * 2),
                    glyphRect = new GlyphRect(gx, gy, w, h),
                    scale = 1,
                    atlasIndex = 0,
                };
                sa.spriteGlyphTable.Add(glyph);
                var ch = new TMP_SpriteCharacter(0xE000u + (uint)i, sa, glyph) { name = cells[i].name, scale = 1 };
                sa.spriteCharacterTable.Add(ch);
            }
            sa.UpdateLookupTables();
            EditorUtility.SetDirty(sa);

            // jeu de pictogrammes par défaut : <sprite name=…> marche dans tous les textes du jeu
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings)
            {
                var sso = new SerializedObject(settings);
                var p = sso.FindProperty("m_defaultSpriteAsset");
                if (p != null) { p.objectReferenceValue = sa; sso.ApplyModifiedPropertiesWithoutUndo(); }
                EditorUtility.SetDirty(settings);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Pictogrammes] {cells.Count} pictogrammes dans {AssetPath}");
        }

        // ---------------- dessins ----------------
        static void Set(Cell c, int x, int y, Color32 col) { if (x >= 0 && y >= 0 && x < CellW && y < CellH) c.px[x, y] = col; }

        static void Disc(Cell c, int cx, int cy, float r, Color32 fill, Color32 edge)
        {
            for (int x = 0; x < CellW; x++)
                for (int y = 0; y < CellH; y++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= r + .35f) Set(c, x, y, d > r - .8f ? edge : fill);
                }
        }

        // le bloc de boutons de la borne : 3 4 5 en haut, 0 1 2 en bas, la colonne du milieu un peu plus haute
        static Cell Buttons(string name, int lit)
        {
            var c = new Cell { name = name, w = 26 };
            int[] colX = { 4, 13, 22 };
            int[] lift = { 0, -1, 0 };
            for (int i = 0; i < 6; i++)
            {
                int col = i % 3, row = i < 3 ? 1 : 0;   // 0 1 2 en bas, 3 4 5 en haut
                int cx = colX[col], cy = (row == 1 ? 13 : 5) + lift[col];
                bool on = i == lit;
                // ombre portée nette, puis le bouton
                Disc(c, cx + 1, cy + 1, on ? 3.7f : 3.1f, Shadow, Shadow);
                if (on)
                {
                    Disc(c, cx, cy, 3.7f, Lit, Ink);
                    Set(c, cx - 1, cy - 1, LitHi); Set(c, cx - 2, cy - 1, LitHi); Set(c, cx - 1, cy - 2, LitHi);
                }
                else Disc(c, cx, cy, 3.1f, Clear, Dim);
            }
            return c;
        }

        // le stick : une boule sur une tige, posée sur un socle ; flèches selon la direction (2 = gauche et droite)
        static Cell Stick(string name, int dx, int dy)
        {
            var c = new Cell { name = name, w = dx != 0 ? 28 : 20 };
            int sx = c.w / 2;
            for (int x = sx - 5; x <= sx + 5; x++) { Set(c, x, 16, Ink); Set(c, x, 17, Shadow); }
            for (int y = 8; y < 16; y++) { Set(c, sx - 1, y, Ink); Set(c, sx, y, Ink); Set(c, sx + 1, y, Shadow); }
            Disc(c, sx + 1, 6, 3.8f, Shadow, Shadow);
            Disc(c, sx, 5, 3.8f, Lit, Ink);
            Set(c, sx - 1, 4, LitHi); Set(c, sx - 2, 4, LitHi);
            void Arrow(int ax, int ay, int ux, int uy)
            {
                // pointe de flèche de 3 pixels de côté
                for (int k = 0; k < 4; k++)
                    for (int s = -k; s <= k; s++)
                        Set(c, ax - ux * k + (uy != 0 ? s : 0), ay - uy * k + (ux != 0 ? s : 0), Ink);
            }
            if (dy > 0) Arrow(sx + 7, 1, 0, -1);
            if (dy < 0) Arrow(sx + 7, 9, 0, 1);
            if (dx == -1 || dx == 2) Arrow(1, 8, -1, 0);
            if (dx == 1 || dx == 2) Arrow(c.w - 2, 8, 1, 0);
            return c;
        }

        static Cell Box(string name, bool on)
        {
            var c = new Cell { name = name, w = 10 };
            for (int x = 1; x <= 8; x++)
                for (int y = 5; y <= 12; y++)
                {
                    bool edge = x == 1 || x == 8 || y == 5 || y == 12;
                    if (on || edge) Set(c, x, y, Ink);
                }
            for (int x = 2; x <= 9; x++) Set(c, x, 13, Shadow);
            for (int y = 6; y <= 13; y++) Set(c, 9, y, Shadow);
            return c;
        }

        // triangle pointe en bas, au-dessus de la tête de lecture de la barre de rythme (teinté par le texte)
        static Cell Head(string name)
        {
            var c = new Cell { name = name, w = 11 };
            for (int row = 0; row < 6; row++)
                for (int x = row; x <= 10 - row; x++) Set(c, x, 9 + row, Ink);
            return c;
        }

        static Cell Play(string name)
        {
            var c = new Cell { name = name, w = 10 };
            // triangle vers la droite : 9 pixels de haut à gauche, une pointe à droite
            for (int x = 0; x <= 7; x++)
            {
                int half = 4 - x * 4 / 7;
                for (int y = 9 - half; y <= 9 + half; y++) Set(c, x + 1, y, Ink);
            }
            return c;
        }
    }
}
