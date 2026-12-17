using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Cuisine.EditorTools
{
    // Deuxième pièce : LE SALON (il remplace la cuisine ; la scène et les fichiers s'appellent toujours « Cuisine »).
    // Fait d'après la map des créas, Assets/Art/Salon/salon_eclaire.jpg (2576 × 580 px), comme la salle de bain :
    //  - SAL_Mur_Fond.png : la map sans les meubles du devant, avec un trou à la place de la photo du portrait ;
    //  - SAL_Portrait.png : la photo de famille. Elle disparaît quand le tueur regarde : on le voit, lui, dans le cadre ;
    //  - SAL_Gueridon, Canape, Piano, Chaise1, Table, Chaise2 : les meubles détourés, au niveau du savon.
    // Toutes les positions des meubles sont données en pixels de la map.
    public static class SalonDecor2D
    {
        public const string ArtDir = "Assets/Art/Salon/Decor";
        const string ScenePath = "Assets/Scenes/Proto_Cuisine.unity";
        const float MapW = 2576, MapH = 580, M = 20.48f / MapW;          // plan du savon : la map fait 20,48 m
        const float WallX1 = -2.6f, WallX2 = 23.9f, WallZ = 3.5f, WM = (WallX2 - WallX1) / MapW;   // mur du fond, plus loin donc plus grand
        static float X(float px) => px * M;
        static float Y(float py) => (MapH - py) * M;

        public class Refs { public Transform door; public SidePlatform doorWall; public GameObject portrait; public Bulb[] bulbs; public Vector2 portraitCenter; }

        static Refs Decor(Transform root, Material spriteMat)
        {
            KitchenDecor2D.Begin(ArtDir, spriteMat);
            var r = new Refs();
            Color H(string h) => CuisineArt.Hex(h);

            var mur = KitchenDecor2D.Group(root, "1_Mur du fond, map du salon (z 3,5)");
            KitchenDecor2D.Layer(mur, "SAL_Plafond", "Plafond (noir)", -6, 28, 5.9f, 9, 3.6f, H("#090405")).sortingOrder = -30;
            KitchenDecor2D.Layer(mur, "SAL_Mur_Fond", "Mur du fond (map des créas, sans les meubles)", WallX1, WallX2, 0, MapH * WM, WallZ, H("#4a1a20")).sortingOrder = -20;
            float px1 = WallX1 + 1690 * WM, px2 = WallX1 + 1857 * WM, py1 = (MapH - 283) * WM, py2 = (MapH - 108) * WM;
            KitchenDecor2D.Layer(mur, "SAL_Noir", "Noir derrière le portrait", px1 - 2, px2 + 2, py1 - 1.5f, py2 + 1.5f, 5.6f, H("#0c0405")).sortingOrder = -31;
            var ph = KitchenDecor2D.Layer(mur, "SAL_Portrait", "Photo de famille (disparaît quand il regarde)", px1, px2, py1, py2, WallZ - .01f, H("#8a6a40"));
            ph.sortingOrder = -19; r.portrait = ph.gameObject;
            r.portraitCenter = new Vector2((px1 + px2) / 2, (py1 + py2) / 2);

            var jeu = KitchenDecor2D.Group(root, "2_Meubles (z 0,1) et plateformes");
            // x1, y1 : coin haut gauche de la découpe dans la map (voir les images)
            void Meuble(string file, string label, float x1, float y1, float x2, float z = .1f) => KitchenDecor2D.Layer(jeu, file, label, X(x1), X(x2), 0, Y(y1), z, Color.clear);
            // seul le dessus porte : au sol, on passe devant le meuble
            void Dessus(string label, float x1, float x2, float top) => KitchenDecor2D.Platform(jeu, label, X(x1), X(x2), top - .05f, top);
            Meuble("SAL_Gueridon", "Guéridon et vase", 495, 376, 626); Dessus("Collider_Gueridon", 503, 618, Y(448));
            Meuble("SAL_Canape", "Canapé", 650, 376, 1122); Dessus("Collider_Canape (assise)", 712, 1066, .80f); Dessus("Collider_Canape (dossier)", 745, 1050, Y(389));
            Meuble("SAL_Piano", "Piano et bougie", 1615, 312, 1936); Dessus("Collider_Piano (clavier)", 1626, 1926, Y(434)); Dessus("Collider_Piano (dessus)", 1634, 1920, Y(373));
            Meuble("SAL_Chaise1", "Chaise 1", 1948, 390, 2086, .12f); Dessus("Collider_Chaise1", 1990, 2074, .80f);
            Meuble("SAL_Table", "Table et fleurs", 2080, 272, 2460); Dessus("Collider_Table", 2090, 2450, Y(435));
            KitchenDecor2D.Hide(jeu, "Cachette_SousLaTable", X(2110), X(2430), 0, .9f);
            Meuble("SAL_Chaise2", "Chaise 2", 2458, 392, 2572, .12f);

            r.door = KitchenDecor2D.Layer(jeu, "SAL_Porte", "Porte du fond (le tueur la défonce)", 20.5f, 21.3f, 0, 3, .1f, H("#2b1a10")).transform;
            r.doorWall = KitchenDecor2D.Platform(jeu, "Collider_Porte", 20.75f, 23, 0, 20);
            KitchenDecor2D.Layer(jeu, "SAL_BordDroit", "Bord droit (noir)", 21.3f, 29, -3, 9, .15f, H("#060707"));
            KitchenDecor2D.Layer(jeu, "SAL_BordGauche", "Bord gauche (noir)", -6, 0, -3, 9, .1f, H("#060707"));
            KitchenDecor2D.Platform(jeu, "Collider_BordGauche", -4, 0, 0, 20);

            // lustres : ils sont peints dans la map ; on ajoute seulement leur halo, qui vacille quand il approche
            var bulbs = new List<Bulb>();
            foreach (var px in new[] { 88f, 1146, 2378 })
            {
                var b = KitchenBuilder.MakeBulb(root, "Lustre", new Vector3(WallX1 + px * WM, (MapH - 165) * WM, WallZ - .1f), H("#ffb860"), 3f, 14f);
                b.glow.transform.localScale = Vector3.one * .001f;
                b.halo.transform.localScale = new Vector3(2.6f, 2.6f, 1);
                b.transform.Find("Fil").gameObject.SetActive(false);
                b.GetComponentInChildren<Light>().transform.position = new Vector3(WallX1 + px * WM, 3.8f, 1.2f);
                bulbs.Add(b);
            }
            r.bulbs = bulbs.ToArray();
            KitchenBuilder.BuildProbes(root);
            Parquet(root);
            foreach (var f in Directory.GetFiles(ArtDir, "*.png"))
                if (AssetImporter.GetAtPath(f.Replace('\\', '/')) is TextureImporter t && t.textureType == TextureImporterType.Sprite && t.textureCompression != TextureImporterCompression.Uncompressed)
                { t.textureCompression = TextureImporterCompression.Uncompressed; t.SaveAndReimport(); }   // dégradés très sombres : la compression y fait des paliers
            KitchenDecor2D.WriteReadme("du salon");
            return r;
        }

        static void Parquet(Transform root)
        {
            const string path = ArtDir + "/SAL_Sol.png";
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default; ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4;
            ti.SaveAndReimport();
            float x1 = -3, x2 = 25, z1 = -4.4f, z2 = 3.6f;
            var mat = KitchenBuilder.SaveMat("SolSalon", CuisineArt.Unlit(Color.white).WithTex(AssetDatabase.LoadAssetAtPath<Texture2D>(path), new Vector2((x2 - x1) / 4, (z2 - z1) / 4)));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Parquet", root, new Vector3((x1 + x2) / 2, 0, (z1 + z2) / 2), new Vector3(x2 - x1, z2 - z1, 1), mat, true, new Vector3(90, 0, 0));
        }

        static void Gameplay(Transform g)
        {
            void S(float x, float y, float hp, string col, Stain.Mount m = Stain.Mount.Floor, float lift = 0, bool fin = false, int look = -1)
            {
                var st = KitchenBuilder.MakeStain(g, x, y, hp, col, fin);
                st.mount = m; st.lift = lift; st.drawZ = .05f; st.tilt = 90; st.drawing = look;
            }
            const Stain.Mount Face = Stain.Mount.Face;
            S(2.9f, 0, 2, "#7a1121");                           // devant l'horloge
            S(4.6f, Y(448), 2, "#6a0f1d", Face, -.05f, false, 2);   // sur le guéridon
            S(5.95f, 0, 3, "#7a1121", Face, .34f, false, 3);              // le bas du canapé, depuis le sol
            S(7.3f, .80f, 2, "#6a0f1d", Face, .36f, false, 0);            // le dossier, debout sur le canapé
            S(9.3f, 0, 3, "#7a1121");                           // entre le canapé et la bibliothèque
            S(12.4f, 0, 2, "#6a0f1d");                            // devant la bibliothèque
            S(14.3f, Y(373), 2, "#7a1121", Face, -.42f, false, 1);        // le piano, debout dessus
            S(17.4f, Y(435), 2, "#4d6b0e", Face, -.08f, false, 2);                     // sur la table
            S(19.2f, 0, 4, "#9a0f1c", Stain.Mount.Floor, 0, true);   // la grande flaque, devant la porte
            foreach (var x in new[] { 1.2f, 10.8f, 16.1f }) KitchenBuilder.MakeWater(g, x, 0);
            KitchenBuilder.MakeBottle(g, 8.2f, .80f); KitchenBuilder.MakePlates(g, 13.2f, 0); KitchenBuilder.MakeBottle(g, 18.9f, Y(435));
            KitchenBuilder.MakeRadio(g, 13.3f, Y(373));
        }

        // Pose le décor, les taches, la caméra et la mise en scène dans la scène ouverte (le reste vient de KitchenBuilder).
        public static void Install(Transform decor, Transform gameplay, Material spriteMat, SavonController soap, CuisineCamera cc, CuisineGame game, KitchenDirector dir)
        {
            var r = Decor(decor, spriteMat);
            Gameplay(gameplay);
            soap.xMax = 23;
            var cam = cc.GetComponent<Camera>(); cam.fieldOfView = 46;
            cc.transform.SetPositionAndRotation(new Vector3(6.4f, 2.5f, -8.4f), Quaternion.Euler(7.6f, 0, 0));   // la même vue que dans la salle de bain
            cc.distance = 8.4f; cc.height = 2.5f; cc.pitch = 7.6f; cc.followY = .45f; cc.baseFov = 46; cc.follow = 6.5f; cc.minX = 6.4f; cc.maxX = 14.9f;
            game.roomTitle = "SALON"; game.roomColor = "#f1eeea";
            dir.endDoor = r.door; dir.endDoorPlat = r.doorWall; dir.salonBulb = null; dir.bulbs = r.bulbs;
            dir.portrait = r.portrait; dir.windowX = r.portraitCenter.x; dir.windowTop = r.portraitCenter.y;
            foreach (var o in new Object[] { soap, cam, cc, game, dir }) EditorUtility.SetDirty(o);
        }

        // Refait le décor et les taches de la pièce sans toucher aux réglages du jeu ni à l'interface.
        [MenuItem("Cuisine/Refaire le décor du salon (scène Proto_Cuisine)")]
        public static void Refresh()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitte le mode Play avant."); return; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            KitchenBuilder.GenDir = "Assets/Cuisine Generated"; KitchenBuilder.LightingName = "CuisineLighting";
            KitchenBuilder.mats.Clear();
            foreach (var id in AssetDatabase.FindAssets("t:Material", new[] { KitchenBuilder.GenDir + "/Materials" }))
            { var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id)); KitchenBuilder.mats[m.name] = m; }
            foreach (var go in scene.GetRootGameObjects()) if (go.name == "Decor" || go.name == "Gameplay") Object.DestroyImmediate(go);
            var decor = new GameObject("Decor").transform; var gameplay = new GameObject("Gameplay").transform;
            Install(decor, gameplay, KitchenBuilder.M("CalquePeint"), Object.FindFirstObjectByType<SavonController>(), Object.FindFirstObjectByType<CuisineCamera>(),
                Object.FindFirstObjectByType<CuisineGame>(), Object.FindFirstObjectByType<KitchenDirector>());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Lightmapping.bakeCompleted -= KitchenBuilder.OnBaked;
            Lightmapping.bakeCompleted += KitchenBuilder.OnBaked;
            Lightmapping.BakeAsync();
            Debug.Log("[Salon] Décor posé, précalcul des lumières en cours…");
        }
    }
}
