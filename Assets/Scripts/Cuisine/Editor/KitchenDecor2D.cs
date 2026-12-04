using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Cuisine.EditorTools
{
    // Décor de la cuisine en calques 2D peints (SpriteRenderer), comme le demande le brief :
    // fond (salon vu par la fenêtre), mur du fond avec le sol peint, décor mural, meubles découpés, premier plan sombre.
    // Chaque calque est à une profondeur différente : la caméra de côté les fait défiler à des vitesses différentes.
    // Les images temporaires (couleurs unies) ne sont créées que si le fichier n'existe pas :
    // un dessin des créas déposé au même nom n'est jamais écrasé.
    public static class KitchenDecor2D
    {
        public const string KitchenArtDir = "Assets/Art/Cuisine/Decor";
        // dossier des images de la pièce en cours de construction (la salle de bain réutilise ces outils)
        public static string ArtDir = KitchenArtDir;
        // doit correspondre à la caméra de côté (CuisineCamera) : z = -10, y = 2, champ vertical 40°
        public const float CamZ = -10f, CamY = 2f, Fov = 40f;
        const float TempPpm = 24f;      // résolution des images temporaires (pixels par mètre)
        const float ArtHeight = 2160f;  // hauteur des dessins finaux = hauteur d'écran à la profondeur du calque

        static Material spriteMat;
        static readonly List<string> table = new List<string>();

        public static float ScreenHeight(float z) => 2f * (z - CamZ) * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad);

        public class Refs { public Transform endDoor; public SidePlatform endDoorWall; }

        internal static void Begin(string artDir, Material spriteMaterial)
        {
            ArtDir = artDir;
            Directory.CreateDirectory(ArtDir);
            spriteMat = spriteMaterial;
            table.Clear();
        }

        public static Refs Build(Transform root, Material spriteMaterial)
        {
            Begin(KitchenArtDir, spriteMaterial);
            var r = new Refs();
            Color H(string h) => CuisineArt.Hex(h);

            // ---- 1. fond : le salon, vu par la fenêtre (z = 9,5)
            var fond = Group(root, "1_Fond (salon, z 9,5 à 7)");
            Layer(fond, "Cuisine_Salon_Fond", "Salon - mur et sol", 28, 57, -1.5f, 5, 9.5f, H("#8a8578"), (p, y) =>
            {
                p.Rect(0, y(0), p.W, p.H, H("#3a3128"));               // parquet
                p.Rect(0, y(.15f), p.W, .15f * TempPpm, H("#2a241c")); // plinthe
            });
            Layer(fond, "Cuisine_Salon_Table", "Salon - table ronde", 37.75f, 39.25f, 0, 1.1f, 7.4f, Color.clear, (p, y) =>
            {
                p.Rect(0, y(1.1f), p.W, .1f * TempPpm, H("#8a8478"));
                p.Rect(p.W * .45f, y(1f), p.W * .1f, 1f * TempPpm, H("#1e1510"));
            });
            Layer(fond, "Cuisine_Salon_Chaise1", "Salon - chaise 1", 36.6f, 37.4f, 0, 1.2f, 7, H("#2b1d13"), Chair);
            Layer(fond, "Cuisine_Salon_Chaise2", "Salon - chaise 2", 39.8f, 40.6f, 0, 1.2f, 7.8f, H("#2b1d13"), Chair);

            // ---- 2. mur du fond + sol peint (z = 3,5), en 7 bandes de 9 m ; trou pour la fenêtre
            var mur = Group(root, "2_Mur du fond et sol peint (z 3,5)");
            float z = 3.5f, sh = ScreenHeight(z), y1 = CamY - sh / 2, y2 = CamY + sh / 2;
            for (int i = 0; i < 7; i++)
            {
                float x1 = -2.5f + i * 9, x2 = x1 + 9;
                Layer(mur, $"Cuisine_Mur_{i + 1:00}", $"Mur et sol {i + 1}/7", x1, x2, y1, y2, z, H("#5f6a4a"), (p, y) =>
                {
                    p.Rect(0, 0, p.W, y(4.6f), H("#0b0f0e"));                                   // plafond sombre
                    p.Rect(0, y(1.3f), p.W, (1.3f - .15f) * TempPpm, H("#5a5136"));             // lambris
                    p.Rect(0, y(1.36f), p.W, .06f * TempPpm, H("#8a8466"));                     // cimaise
                    p.Rect(0, y(.15f), p.W, .15f * TempPpm, H("#151a18"));                      // plinthe
                    p.Rect(0, y(0), p.W, p.H, H("#4b5236"));                                    // sol (en perspective sur le dessin final)
                    if (x2 > 36.5f && x1 < 40.5f)                                               // fenêtre sur le salon
                        p.Clear((Mathf.Max(36.5f, x1) - x1) * TempPpm, y(3), (Mathf.Min(40.5f, x2) - Mathf.Max(36.5f, x1)) * TempPpm, 2 * TempPpm);
                });
            }

            // ---- 3. décor mural et meubles du fond (z 3,45 à 1,5) : sans collision
            var arr = Group(root, "3_Decor arriere (z 3,45 a 1,5)");
            Layer(arr, "Cuisine_Fenetre_Cadre", "Cadre de la fenêtre", 36.4f, 40.6f, .9f, 3.1f, 3.45f, Color.clear, (p, y) =>
            {
                var c = H("#2b1d13"); float t = .1f * TempPpm;
                p.Rect(0, 0, p.W, t, c); p.Rect(0, p.H - t, p.W, t, c); p.Rect(0, 0, t, p.H, c); p.Rect(p.W - t, 0, t, p.H, c); p.Rect(p.W / 2 - t / 2, 0, t, p.H, c);
            });
            Layer(arr, "Cuisine_Cadre1", "Cadre au mur 1", 5.6f, 6.4f, 1.9f, 2.95f, 3.45f, H("#4a3a22"));
            Layer(arr, "Cuisine_Cadre2", "Cadre au mur 2", 50.45f, 51.55f, 2, 2.8f, 3.45f, H("#4a3a22"));
            Layer(arr, "Cuisine_Etagere", "Étagère et bocaux", 20.2f, 21.8f, 2.2f, 2.9f, 3.45f, H("#4c3626"));
            Layer(arr, "Cuisine_Frigo", "Frigo", 43.65f, 45.15f, 0, 2.8f, 3, H("#b5b8a4"));
            Layer(arr, "Cuisine_Passage", "Passage vers la salle de bain", -.7f, .7f, 0, 4.6f, 3.4f, H("#060707"));
            Layer(arr, "Cuisine_Chaise1", "Chaise 1", 23.7f, 24.3f, 0, 1.15f, 1.8f, H("#2b1d13"), Chair);
            Layer(arr, "Cuisine_Chaise2", "Chaise 2", 29.3f, 29.9f, 0, 1.15f, 1.8f, H("#2b1d13"), Chair);

            // ---- 4. meubles découpés sur le plan de jeu (z = 0,1), avec leurs colliders invisibles
            var jeu = Group(root, "4_Meubles jouables (z 0,1) et colliders");
            Layer(jeu, "Cuisine_PlanDeTravail", "Plan de travail", 11, 19.6f, 0, 1.05f, .1f, H("#4c3626"), (p, y) =>
                p.Rect(0, 0, p.W, .06f * TempPpm, H("#8f8a78")));
            Platform(jeu, "Collider_PlanDeTravail", 11, 19.6f, 0, 1.05f);
            Layer(jeu, "Cuisine_Table", "Table", 25, 28.3f, 0, .92f, .1f, Color.clear, (p, y) =>
            {
                p.Rect(0, 0, p.W, .14f * TempPpm, H("#4c3626"));
                p.Rect(.1f * TempPpm, 0, .1f * TempPpm, p.H, H("#2b1d13")); p.Rect(p.W - .2f * TempPpm, 0, .1f * TempPpm, p.H, H("#2b1d13"));
            });
            Platform(jeu, "Collider_Table (dessus)", 25, 28.3f, .78f, .92f);
            Ceiling(jeu, "Collider_Table (dessous)", 25, 28.3f, .78f, .92f);
            Hide(jeu, "Cachette_SousLaTable", 25, 28.3f, 0, .78f);
            Layer(jeu, "Cuisine_Meuble", "Meuble bas", 45, 47.2f, 0, .9f, .1f, H("#4c3626"), (p, y) =>
                p.Rect(0, 0, p.W, .05f * TempPpm, H("#2b1d13")));
            Platform(jeu, "Collider_Meuble", 45, 47.2f, 0, .9f);
            r.endDoor = Layer(jeu, "Cuisine_PorteDuFond", "Porte du fond (le tueur la défonce)", 57, 58, 0, 3, .1f, H("#2b1a10")).transform;
            r.endDoorWall = Platform(jeu, "Collider_PorteDuFond", 57.25f, 61, 0, 20);
            Layer(jeu, "Cuisine_BordDroit", "Bord droit (noir)", 57.9f, 66, -3, 8, .15f, H("#060707"));
            Layer(jeu, "Cuisine_BordGauche", "Bord gauche (noir)", -6, -.4f, -3, 8, .1f, H("#060707"));
            Platform(jeu, "Collider_BordGauche", -4, -.4f, 0, 20);
            Layer(jeu, "Cuisine_Casseroles", "Casseroles suspendues (devant le savon)", 21.3f, 23.9f, .58f, 2.45f, -.3f, Color.clear, (p, y) =>
            {
                var m = H("#8a8f96");
                p.Rect(0, 0, p.W, .05f * TempPpm, m);
                foreach (var cx in new[] { 22f, 22.6f, 23.2f })
                {
                    float px = (cx - 21.3f) * TempPpm;
                    p.Rect(px - 1, 0, 2, y(.9f), H("#222222"));
                    p.Rect(px - .22f * TempPpm, y(.9f), .44f * TempPpm, .32f * TempPpm, m);
                }
            });
            Ceiling(jeu, "Collider_Casseroles", 21.6f, 23.6f, .58f, 2.4f);

            // ---- 5. premier plan sombre (z = -3) : il défile plus vite que le savon
            var av = Group(root, "5_Premier plan sombre (z -3)");
            Layer(av, "Cuisine_PremierPlan_Pilier1", "Pilier sombre 1", 7.75f, 8.25f, -2, 6, -3, H("#060707"));
            Layer(av, "Cuisine_PremierPlan_Pilier2", "Pilier sombre 2", 41.75f, 42.25f, -2, 6, -3, H("#060707"));

            WriteReadme("de la cuisine");
            return r;
        }

        internal static void Chair(CuisineArt.Painter p, System.Func<float, float> y)
        {
            var c = p.px[0];
            p.Clear(0, 0, p.W, p.H);
            float t = Mathf.Max(1, .08f * TempPpm);
            p.Rect(0, 0, t, p.H, c); p.Rect(p.W - t, 0, t, p.H, c);             // montants
            p.Rect(0, y(.5f), p.W, t, c);                                         // assise
            p.Rect(0, y(1.1f), p.W, t, c);                                        // dossier
        }

        internal static Transform Group(Transform parent, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            return g;
        }

        // Calque peint : crée l'image temporaire si besoin, puis place un SpriteRenderer qui la cale sur le rectangle donné.
        internal static SpriteRenderer Layer(Transform parent, string file, string label, float x1, float x2, float y1, float y2, float z, Color col,
                                    System.Action<CuisineArt.Painter, System.Func<float, float>> paint = null, float? paintTop = null, float? paintBottom = null)
        {
            float w = x2 - x1, h = y2 - y1;
            float ppm = ArtHeight / ScreenHeight(z);
            int pxW = Mathf.RoundToInt(w * ppm), pxH = Mathf.RoundToInt(h * ppm);
            var path = $"{ArtDir}/{file}.png";
            if (!File.Exists(path))
            {
                int tw = Mathf.Max(4, Mathf.RoundToInt(w * TempPpm)), th = Mathf.Max(4, Mathf.RoundToInt(h * TempPpm));
                var p = new CuisineArt.Painter(tw, th, col, 1);
                float top = y2;
                paint?.Invoke(p, wy => (top - wy) * TempPpm);
                File.WriteAllBytes(path, p.ToTexture(file, false).EncodeToPNG());
                AssetDatabase.ImportAsset(path);
            }
            // une image déposée à la main (dessin des créas) est aussi réglée en sprite
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti && (ti.textureType != TextureImporterType.Sprite || ti.maxTextureSize < 4096))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 4096;
                ti.SaveAndReimport();
            }
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x1 + x2) / 2, (y1 + y2) / 2, z);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sharedMaterial = spriteMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            var pl = go.AddComponent<PaintedLayer>();
            pl.worldSize = new Vector2(w, h);
            pl.recommendedPixels = $"{pxW} × {pxH} px";
            pl.Fit();
            table.Add($"| {label} | `{file}.png` | {z:0.##} | {w:0.##} × {h:0.##} m | **{pxW} × {pxH} px** |");
            return sr;
        }

        static T Box<T>(Transform parent, string name, float x1, float x2, float y1, float y2) where T : Component
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = new Vector3((x1 + x2) / 2, (y1 + y2) / 2, 0);
            var c = g.AddComponent<BoxCollider>();
            c.size = new Vector3(x2 - x1, y2 - y1, 1);
            c.isTrigger = true;
            return g.AddComponent<T>();
        }

        internal static SidePlatform Platform(Transform p, string n, float x1, float x2, float y1, float y2) => Box<SidePlatform>(p, n, x1, x2, y1, y2);
        internal static SideCeiling Ceiling(Transform p, string n, float x1, float x2, float y1, float y2) => Box<SideCeiling>(p, n, x1, x2, y1, y2);
        internal static HideZone Hide(Transform p, string n, float x1, float x2, float y1, float y2) => Box<HideZone>(p, n, x1, x2, y1, y2);

        internal static void WriteReadme(string room)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Décors 2D " + room);
            sb.AppendLine();
            sb.AppendLine("Ces images sont des **images temporaires** (couleurs unies). Pour mettre un dessin à la place, enregistre-le");
            sb.AppendLine("en PNG **sous le même nom de fichier**, dans ce dossier, en gardant les **mêmes proportions**.");
            sb.AppendLine("L'image est automatiquement calée sur la bonne taille dans la scène (composant `PaintedLayer`) :");
            sb.AppendLine("il n'y a rien à régler dans Unity. Le constructeur de scène n'écrase jamais une image existante.");
            sb.AppendLine();
            sb.AppendLine("La taille conseillée donne **2160 px pour la hauteur de l'écran** à la profondeur du calque :");
            sb.AppendLine("plus un calque est loin, plus un mètre y prend peu de pixels. Les parties transparentes (fenêtre, dessous de la table)");
            sb.AppendLine("doivent rester transparentes. Le mur du fond contient aussi le **sol, peint en perspective** sous la plinthe.");
            sb.AppendLine();
            sb.AppendLine("Pour la borne (rendu sans carte graphique), on pourra ensuite réduire ces images à la moitié à l'import (Max Size).");
            sb.AppendLine();
            sb.AppendLine("| Élément | Fichier | Profondeur z | Taille dans la scène | Taille de dessin conseillée |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var l in table) sb.AppendLine(l);
            File.WriteAllText($"{ArtDir}/README.md", sb.ToString());
            AssetDatabase.ImportAsset($"{ArtDir}/README.md");
        }
    }
}
