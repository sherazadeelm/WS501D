using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;

namespace Cuisine.EditorTools
{
    // Construit la scène Proto_Cuisine d'après le proto web (cuisine x 39 → 97 du proto, décalée ici en x 0 → 58).
    // Conventions : le savon avance sur l'axe X à z = 0 ; la caméra est à z = -8,4 et regarde vers +z ;
    // le mur du fond est à z = +3,5 (le proto Three.js utilise l'axe z inverse).
    // Contraintes de la borne (WebGL, Firefox sans carte graphique) : une seule lumière temps réel (celle du savon),
    // ampoules précalculées en lightmaps + matériaux émissifs, pas d'ombres temps réel, pas de HDR, échelle de rendu 0,7.
    public static class KitchenBuilder
    {
        const string ScenePath = "Assets/Scenes/Proto_Cuisine.unity";
        const string GenDir = "Assets/Cuisine Generated";
        const string TexDir = GenDir + "/Textures";
        const string MatDir = GenDir + "/Materials";

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("Cuisine/Construire la scène Proto_Cuisine")]
        public static void BuildMenu() => Build(true);

        [MenuItem("Cuisine/Construire sans précalculer les lumières")]
        public static void BuildNoBake() => Build(false);

        public static void Build(bool bake)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitte le mode Play avant de construire la scène."); return; }
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);
            mats.Clear();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);

            ConfigurePipeline();
            var tex = MakeTextures();
            MakeMaterials(tex);
            ConfigureLighting();

            var decor = new GameObject("Decor").transform;
            BuildRoom(decor, tex);
            BuildFurniture(decor);
            BuildSalon(decor, tex);
            var bulbs = new List<Bulb>();
            foreach (var x in new[] { 13f, 31f, 50f }) bulbs.Add(MakeBulb(decor, "Ampoule", new Vector3(x, 3.4f, 1.5f), CuisineArt.Hex("#ffe6a0"), 3.2f, 15f));
            var salonBulb = MakeBulb(decor, "AmpouleSalon", new Vector3(38.5f, 3f, 6.6f), CuisineArt.Hex("#ffe0a8"), 2.2f, 9f);
            BuildProbes(decor);

            var gameplay = new GameObject("Gameplay").transform;
            var stains = new List<Stain>();
            void S(float x, float y, float hp, string col, bool fin = false) => stains.Add(MakeStain(gameplay, x, y, hp, col, fin));
            S(4, 0, 2, "#5f7d12"); S(8.6f, 0, 3, "#7a1121"); S(15.4f, 1.05f, 2, "#4d6b0e"); S(18.4f, 1.05f, 2, "#7a1121");
            S(26.4f, .92f, 2, "#6a0f1d"); S(31.4f, 0, 3, "#5f7d12"); S(38.5f, 0, 2, "#7a1121"); S(46.1f, .9f, 2, "#4d6b0e");
            S(50.6f, 0, 3, "#7a1121"); S(54.4f, 0, 4, "#9a0f1c", true);
            foreach (var x in new[] { 6.4f, 33.4f, 48.6f }) MakeWater(gameplay, x, 0);
            MakeBottle(gameplay, 17, 1.05f); MakePlates(gameplay, 35.2f, 0); MakeBottle(gameplay, 48.6f, 0);
            var radio = MakeRadio(gameplay, 12.2f, 1.05f);
            var door = BuildEndDoor(gameplay, out var doorPlat);

            var soap = BuildSoap(out var soapLight);
            var killer = BuildKiller(out var head);

            // caméra
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46; cam.nearClipPlane = .1f; cam.farClipPlane = 120;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.allowHDR = false; cam.allowMSAA = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false; camData.antialiasing = AntialiasingMode.None; camData.renderShadows = false;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(6, 2.5f, -8.4f);
            camGo.transform.LookAt(new Vector3(6, 1.3f, .6f));
            var cc = camGo.AddComponent<CuisineCamera>();

            // jeu
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/CuisineControls.inputactions");
            var jeu = new GameObject("Jeu");
            var game = jeu.AddComponent<CuisineGame>();
            var clock = jeu.AddComponent<BeatClock>();
            var sfx = jeu.AddComponent<ProcSfx>();
            var dir = jeu.AddComponent<KitchenDirector>();
            var exit = jeu.AddComponent<ArcadeExit>();
            exit.controls = controls;
            var fx = BuildFx(jeu.transform);
            game.controls = controls; game.clock = clock; game.sfx = sfx; game.soap = soap; game.cam = cc; game.director = dir; game.fx = fx;
            cc.game = game;
            dir.game = game; dir.killer = killer; dir.killerHead = head; dir.endDoor = door; dir.endDoorPlat = doorPlat;
            dir.salonBulb = salonBulb; dir.soapLight = soapLight; dir.bulbs = bulbs.ToArray(); dir.windowX = 38.5f;

            game.hud = BuildHud(tex, game);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();

            if (bake)
            {
                Lightmapping.bakeCompleted -= OnBaked;
                Lightmapping.bakeCompleted += OnBaked;
                Lightmapping.BakeAsync();
                Debug.Log("[Cuisine] Scène construite, précalcul des lumières en cours…");
            }
            else Debug.Log("[Cuisine] Scène construite (lumières non précalculées).");
        }

        static void OnBaked()
        {
            Lightmapping.bakeCompleted -= OnBaked;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Cuisine] Lumières précalculées et scène enregistrée.");
        }

        // ---------------- réglages du rendu (borne) ----------------
        static void ConfigurePipeline()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var a = AssetDatabase.LoadMainAssetAtPath(path);
                if (a == null) continue;
                var so = new SerializedObject(a);
                so.FindProperty("m_SupportsHDR").boolValue = false;
                so.FindProperty("m_MainLightShadowsSupported").boolValue = false;
                so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
                so.FindProperty("m_RenderScale").floatValue = .7f;
                so.FindProperty("m_MSAA").intValue = 1;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(a);
            }
            AssetDatabase.SaveAssets();
        }

        static void ConfigureLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.30f, .33f, .28f);
            RenderSettings.ambientEquatorColor = new Color(.22f, .23f, .18f);
            RenderSettings.ambientGroundColor = new Color(.12f, .11f, .08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = CuisineArt.Hex("#0a1214");
            RenderSettings.fogDensity = .035f;

            const string lsPath = GenDir + "/CuisineLighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null) { ls = new LightingSettings { name = "CuisineLighting" }; AssetDatabase.CreateAsset(ls, lsPath); }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 6;
            ls.lightmapMaxSize = 1024;
            ls.lightmapPadding = 2;
            ls.directSampleCount = 16;
            ls.indirectSampleCount = 64;
            ls.environmentSampleCount = 64;
            ls.maxBounces = 1;
            ls.directionalityMode = LightmapsMode.NonDirectional;
            ls.lightmapCompression = LightmapCompression.LowQuality;
            ls.ao = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        // ---------------- textures et matériaux ----------------
        class Tex
        {
            public Texture2D wall, salonWall, floor, wood, splat, ring, disc, soft, ring2;
            public Sprite circle, ringUi, vignette, dropFill, dropLine, gNoise, gTime, gUlti;
        }

        static Tex MakeTextures()
        {
            var t = new Tex();
            t.wall = SaveTex(CuisineArt.KitchenWall(), "CuisineMur", false, true);
            t.salonWall = SaveTex(CuisineArt.KitchenWall("#8a8578", null, null, 4, 21), "SalonMur", false, true);
            t.floor = SaveTex(CuisineArt.CheckerFloor(), "CuisineSol", false, true);
            t.wood = SaveTex(CuisineArt.WoodFloor(), "Parquet", false, true);
            t.splat = SaveTex(CuisineArt.Splat(3), "Tache", false, false);
            t.ring = SaveTex(CuisineArt.Ring(256, .9f), "Anneau", false, false);
            t.ring2 = SaveTex(CuisineArt.Ring(256, .8f), "Onde", false, false);
            t.disc = SaveTex(CuisineArt.Disc(128), "Disque", false, false);
            t.soft = SaveTex(CuisineArt.SoftDisc(128), "Halo", false, false);
            t.circle = SaveSprite(CuisineArt.Disc(128), "UI_Cercle");
            t.ringUi = SaveSprite(CuisineArt.Ring(128, .9f), "UI_Anneau");
            t.vignette = SaveSprite(CuisineArt.Vignette(256), "UI_Vignette");
            t.dropFill = SaveSprite(CuisineArt.Drop(false), "UI_GoutteFond");
            t.dropLine = SaveSprite(CuisineArt.Drop(true), "UI_GoutteContour");
            t.gNoise = SaveSprite(CuisineArt.GaugeFill(CuisineArt.Grad((0, "#7fd18b"), (.6f, "#ff9a3c"), (1, "#ff3b3b")), "x"), "UI_JaugeBruit");
            t.gTime = SaveSprite(CuisineArt.GaugeFill(CuisineArt.Grad((0, "#ff3b3b"), (.4f, "#e8d9b0"), (1, "#e8d9b0")), "x"), "UI_JaugeTemps");
            t.gUlti = SaveSprite(CuisineArt.GaugeFill(CuisineArt.Grad((0, "#ffffff"), (1, "#ffffff")), "x"), "UI_JaugeUlti");
            return t;
        }

        static string WritePng(Texture2D t, string name)
        {
            var path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return path;
        }

        static Texture2D SaveTex(Texture2D t, string name, bool unused, bool repeat)
        {
            var path = WritePng(t, name);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Sprite SaveSprite(Texture2D t, string name)
        {
            var path = WritePng(t, name);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Material SaveMat(string name, Material m)
        {
            var path = $"{MatDir}/{name}.mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; old.renderQueue = m.renderQueue; CopyTags(m, old); EditorUtility.SetDirty(old); mats[name] = old; return old; }
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            mats[name] = m;
            return m;
        }

        static void CopyTags(Material from, Material to)
        {
            to.SetOverrideTag("RenderType", from.GetTag("RenderType", false, ""));
            to.globalIlluminationFlags = from.globalIlluminationFlags;
            foreach (var p in new[] { "DepthOnly", "ShadowCaster" }) to.SetShaderPassEnabled(p, from.GetShaderPassEnabled(p));
        }

        static Material M(string name) => mats[name];

        static void MakeMaterials(Tex t)
        {
            SaveMat("Sol", CuisineArt.Lit(Color.white, .15f).WithTex(t.floor, new Vector2(62 / 4f, 7 / 4f)));
            SaveMat("Parquet", CuisineArt.Lit(Color.white, .1f).WithTex(t.wood, new Vector2(3, 1.5f)));
            SaveMat("Bois", CuisineArt.Lit(CuisineArt.Hex("#4c3626"), .12f));
            SaveMat("BoisFonce", CuisineArt.Lit(CuisineArt.Hex("#2b1d13"), .1f));
            SaveMat("Panneau", CuisineArt.Lit(CuisineArt.Hex("#22160d"), .1f));
            SaveMat("Poignee", CuisineArt.Lit(CuisineArt.Hex("#a89a70"), .5f, .6f));
            SaveMat("PlanDeTravail", CuisineArt.Lit(CuisineArt.Hex("#8f8a78"), .35f));
            SaveMat("Email", CuisineArt.Lit(CuisineArt.Hex("#b5b8a4"), .55f));
            SaveMat("Metal", CuisineArt.Lit(CuisineArt.Hex("#8a8f96"), .7f, .6f));
            SaveMat("Sombre", CuisineArt.Lit(CuisineArt.Hex("#060707"), 0));
            SaveMat("Noir", CuisineArt.Unlit(CuisineArt.Hex("#070a0b")));
            SaveMat("Cadre", CuisineArt.Lit(CuisineArt.Hex("#4a3a22"), .2f));
            SaveMat("Toile", CuisineArt.Lit(CuisineArt.Hex("#3d382e"), .05f));
            SaveMat("Ombre", CuisineArt.Lit(CuisineArt.Hex("#18130e"), 0));
            SaveMat("Vitre", CuisineArt.Unlit(CuisineArt.Hex("#8fb0c8", .07f)).Transparent());
            SaveMat("Fil", CuisineArt.Unlit(CuisineArt.Hex("#111111")));
            SaveMat("Tueur", CuisineArt.Lit(CuisineArt.Hex("#030303"), 0));
            SaveMat("Yeux", CuisineArt.Unlit(CuisineArt.Hex("#eef0ff")));
            SaveMat("Bouteille", CuisineArt.Lit(CuisineArt.Hex("#3f7a4a"), .8f).Emissive(CuisineArt.Hex("#0a1a0e")));
            SaveMat("Assiette", CuisineArt.Lit(CuisineArt.Hex("#e8e4dc"), .7f));
            SaveMat("Radio", CuisineArt.Lit(CuisineArt.Hex("#4a2a1a"), .4f));
            SaveMat("Cadran", CuisineArt.Lit(CuisineArt.Hex("#332211"), .3f).Emissive(Color.black));
            SaveMat("Savon", CuisineArt.Lit(CuisineArt.Hex("#f29ab4"), .65f).Emissive(CuisineArt.Hex("#2a0812")));
            SaveMat("SavonReflet", CuisineArt.Unlit(new Color(1, 1, 1, .25f)).Transparent());
            SaveMat("Moisi", CuisineArt.Lit(CuisineArt.Hex("#34401c"), 0));
            SaveMat("Fissure", CuisineArt.Unlit(CuisineArt.Hex("#3a2024")));
            SaveMat("AnneauRythme", CuisineArt.Unlit(CuisineArt.Hex("#f2c94c", .8f)).WithTex(t.ring).Transparent());
            SaveMat("AnneauTache", CuisineArt.Unlit(CuisineArt.Hex("#f2c94c", .6f)).WithTex(t.ring).Transparent());
            SaveMat("Bulle", CuisineArt.Unlit(CuisineArt.Hex("#bfe6ff", .18f)).Transparent());
            SaveMat("Eau", CuisineArt.Unlit(CuisineArt.Hex("#3a8fd6", .85f)).WithTex(t.disc).Transparent());
            SaveMat("EauReflet", CuisineArt.Unlit(CuisineArt.Hex("#bfe8ff", .2f)).WithTex(t.disc).Transparent(true));
            SaveMat("Goutte", CuisineArt.Unlit(CuisineArt.Hex("#9fd8ff")));
            SaveMat("Rond", CuisineArt.Unlit(CuisineArt.Hex("#cfeeff", .7f)).WithTex(t.ring).Transparent());
            SaveMat("Onde", CuisineArt.Unlit(new Color(1, 1, 1, .85f)).WithTex(t.ring2).Transparent());
            SaveMat("AmpouleHalo", CuisineArt.Unlit(new Color(1, .92f, .7f, .55f)).WithTex(t.soft).Transparent(true));
            var part = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")).WithTex(t.soft).Transparent();
            part.SetColor("_BaseColor", Color.white);
            SaveMat("Particules", part);
            foreach (var c in new[] { "#5f7d12", "#7a1121", "#4d6b0e", "#6a0f1d", "#9a0f1c" })
                SaveMat("Tache" + c.Substring(1), CuisineArt.Lit(CuisineArt.Hex(c), 0).WithTex(t.splat).Cutout(.35f).Emissive(CuisineArt.Hex(c) * .25f));
            AssetDatabase.SaveAssets();
        }

        static Material WallMat(string key, Texture2D tex, float x1, float x2, float y1, float y2, float tint = 1)
        {
            var m = CuisineArt.Lit(new Color(tint, tint, tint), .05f).WithTex(tex, new Vector2((x2 - x1) / 4f, (y2 - y1) / 4f));
            m.SetTextureOffset("_BaseMap", new Vector2(x1 / 4f, y1 / 4f));
            return SaveMat(key, m);
        }

        // ---------------- géométrie ----------------
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool isStatic, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            if (euler.HasValue) g.transform.localEulerAngles = euler.Value;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = isStatic ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            else r.lightProbeUsage = LightProbeUsage.BlendProbes;
            return g;
        }

        static GameObject Box(string name, Transform p, float x1, float y1, float z1, float x2, float y2, float z2, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Cube, name, p, new Vector3((x1 + x2) / 2, (y1 + y2) / 2, (z1 + z2) / 2), new Vector3(Mathf.Abs(x2 - x1), Mathf.Abs(y2 - y1), Mathf.Abs(z2 - z1)), m, isStatic);

        // plan vertical tourné vers la caméra
        static GameObject Wall(string name, Transform p, float x1, float x2, float y1, float y2, float z, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Quad, name, p, new Vector3((x1 + x2) / 2, (y1 + y2) / 2, z), new Vector3(x2 - x1, y2 - y1, 1), m, isStatic);

        static GameObject Floor(string name, Transform p, float x1, float x2, float z1, float z2, float y, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Quad, name, p, new Vector3((x1 + x2) / 2, y, (z1 + z2) / 2), new Vector3(x2 - x1, z2 - z1, 1), m, isStatic, new Vector3(90, 0, 0));

        static T Comp<T>(string name, Transform parent, Vector3 pos) where T : Component
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            return g.AddComponent<T>();
        }

        static void Plat(Transform p, string name, float x1, float x2, float top, float y0 = 0)
        {
            var s = Comp<SidePlatform>(name, p, Vector3.zero);
            s.x1 = x1; s.x2 = x2; s.top = top; s.y0 = y0;
        }

        static void BuildRoom(Transform d, Tex t)
        {
            var room = new GameObject("Piece").transform; room.SetParent(d, false);
            // mur du fond avec l'ouverture de la fenêtre (x 36,5 → 40,5, y 1 → 3)
            Wall("MurFond_A", room, -2, 36.5f, 0, 4.6f, 3.5f, WallMat("Mur_A", t.wall, -2, 36.5f, 0, 4.6f));
            Wall("MurFond_B", room, 40.5f, 62, 0, 4.6f, 3.5f, WallMat("Mur_B", t.wall, 40.5f, 62, 0, 4.6f));
            Wall("MurFond_Allege", room, 36.5f, 40.5f, 0, 1, 3.5f, WallMat("Mur_C", t.wall, 36.5f, 40.5f, 0, 1));
            Wall("MurFond_Linteau", room, 36.5f, 40.5f, 3, 4.6f, 3.5f, WallMat("Mur_D", t.wall, 36.5f, 40.5f, 3, 4.6f));
            Wall("Dessus", room, -4, 64, 4.6f, 12, 3.49f, M("Noir"), false);
            Floor("Sol", room, -2, 60, -3.5f, 3.5f, 0, M("Sol"));
            // limites : passage sombre vers la salle de bain à gauche, mur noir au-delà de la porte du fond à droite
            Box("PassageSalleDeBain", room, -0.7f, 0, 1.4f, 0.7f, 4.6f, 3.5f, M("Sombre"));
            Box("BordGauche", room, -4, 0, -3.5f, -0.6f, 4.6f, 3.5f, M("Sombre"));
            Box("BordDroit", room, 58.2f, 0, -3.5f, 62, 4.6f, 3.5f, M("Sombre"));
            Plat(room, "LimiteGauche", -4, -0.4f, 20);
            // piliers sombres au premier plan (profondeur, comme dans le proto)
            foreach (var x in new[] { 8f, 42f }) Box("PilierAvant", room, x - .1f, 0, -2.9f, x + .1f, 7, -2.7f, M("Sombre"));
            // fenêtre sur le salon
            var w = new GameObject("Fenetre").transform; w.SetParent(room, false);
            foreach (var x in new[] { 36.5f, 38.5f, 40.5f }) Box("Montant", w, x - .1f, 1, 3.4f, x + .1f, 3, 3.6f, M("BoisFonce"));
            Box("Traverse", w, 36.4f, 2.95f, 3.4f, 40.6f, 3.05f, 3.6f, M("BoisFonce"));
            Box("Appui", w, 36.4f, .9f, 3.35f, 40.6f, 1.02f, 3.65f, M("BoisFonce"));
            Wall("Vitre", w, 36.5f, 40.5f, 1, 3, 3.5f, M("Vitre"), false);
            // cadres et étagère au mur
            Frame(room, 6, 1.9f, .8f, 1.05f);
            Frame(room, 51, 2, 1.1f, .8f);
            var sh = new GameObject("Etagere").transform; sh.SetParent(room, false);
            Box("Planche", sh, 20.2f, 2.2f, 3.2f, 21.8f, 2.27f, 3.5f, M("Bois"));
            Box("Planche", sh, 20.2f, 2.75f, 3.2f, 21.8f, 2.82f, 3.5f, M("Bois"));
            string[] jars = { "#3f5a3a", "#6b5a3a", "#5a2a24", "#2e3f4a", "#8a8070" };
            for (int k = 0; k < 5; k++)
            {
                var jm = SaveMat("Bocal" + k, CuisineArt.Lit(CuisineArt.Hex(jars[k]), .4f));
                Prim(PrimitiveType.Cylinder, "Bocal", sh, new Vector3(20.4f + k * .28f, 2.27f + .17f, 3.35f), new Vector3(.14f, .17f, .14f), jm, true);
            }
        }

        static void Frame(Transform p, float x, float y, float w, float h)
        {
            var f = new GameObject("Cadre").transform; f.SetParent(p, false);
            Box("Bord", f, x - w / 2, y, 3.42f, x + w / 2, y + h, 3.5f, M("Cadre"));
            Wall("Toile", f, x - w * .42f, x + w * .42f, y + h * .08f, y + h * .92f, 3.41f, M("Toile"));
            Prim(PrimitiveType.Sphere, "Silhouette", f, new Vector3(x, y + h * .55f, 3.405f), new Vector3(w * .32f, h * .3f, .01f), M("Ombre"), true);
            Wall("Epaules", f, x - w * .24f, x + w * .24f, y + h * .1f, y + h * .4f, 3.404f, M("Ombre"));
        }

        static void BuildFurniture(Transform d)
        {
            var f = new GameObject("Meubles").transform; f.SetParent(d, false);
            // plan de travail x 11 → 19,6, dessus à 1,05 m
            Box("PlanDeTravail_Caisson", f, 11, 0, -0.5f, 19.6f, .99f, 1.3f, M("Bois"));
            Box("PlanDeTravail_Dessus", f, 10.95f, .99f, -0.56f, 19.65f, 1.05f, 1.3f, M("PlanDeTravail"));
            for (float x = 11.1f; x < 19.4f; x += 2.15f)
            {
                Box("Porte", f, x + .05f, .12f, -0.53f, x + 1, .92f, -0.5f, M("Panneau"));
                Box("Poignee", f, x + .85f, .45f, -0.56f, x + .89f, .6f, -0.53f, M("Poignee"));
            }
            Plat(f, "Plateforme_PlanDeTravail", 11, 19.6f, 1.05f);
            // casseroles suspendues x 21,6 → 23,6 : on passe dessous en se baissant
            Box("BarreCasseroles", f, 21.3f, 2.38f, .4f, 23.9f, 2.43f, .5f, M("Metal"));
            foreach (var x in new[] { 22f, 22.6f, 23.2f })
            {
                Prim(PrimitiveType.Cylinder, "Casserole", f, new Vector3(x, .75f, 0), new Vector3(.44f, .15f, .44f), M("Metal"), true);
                Box("Tige", f, x - .01f, .9f, -.01f, x + .01f, 2.4f, .01f, M("Fil"));
            }
            var ceil = Comp<SideCeiling>("Plafond_Casseroles", f, Vector3.zero);
            ceil.x1 = 21.6f; ceil.x2 = 23.6f; ceil.bottom = .58f;
            // table x 25 → 28,3 : on monte dessus, ou on se cache dessous
            Box("Table_Plateau", f, 25, .78f, -0.6f, 28.3f, .92f, 1.0f, M("Bois"));
            foreach (var x in new[] { 25.15f, 28.15f }) foreach (var z in new[] { -0.45f, .85f })
                Box("Pied", f, x - .05f, 0, z - .05f, x + .05f, .78f, z + .05f, M("BoisFonce"));
            Plat(f, "Plateforme_Table", 25, 28.3f, .92f, .78f);
            var tc = Comp<SideCeiling>("Plafond_Table", f, Vector3.zero); tc.x1 = 25; tc.x2 = 28.3f; tc.bottom = .78f;
            var hz = Comp<HideZone>("Cachette_Table", f, Vector3.zero); hz.x1 = 25; hz.x2 = 28.3f;
            Chair(f, 24, 1.8f); Chair(f, 29.6f, 1.8f);
            // frigo contre le mur
            Box("Frigo", f, 43.65f, 0, 2.55f, 45.15f, 2.8f, 3.45f, M("Email"));
            Box("Frigo_Joint", f, 43.65f, 1.8f, 2.53f, 45.15f, 1.83f, 2.55f, M("Sombre"));
            Box("Frigo_Poignee", f, 44.95f, 2.0f, 2.48f, 45.0f, 2.4f, 2.53f, M("Metal"));
            Box("Frigo_Poignee2", f, 44.95f, 1.1f, 2.48f, 45.0f, 1.6f, 2.53f, M("Metal"));
            // meuble bas x 45 → 47,2
            Box("Meuble_Caisson", f, 45, 0, -0.5f, 47.2f, .86f, 1.3f, M("Bois"));
            Box("Meuble_Dessus", f, 44.95f, .86f, -0.55f, 47.25f, .9f, 1.3f, M("BoisFonce"));
            Box("Porte", f, 45.1f, .1f, -0.53f, 46.05f, .8f, -0.5f, M("Panneau"));
            Box("Porte", f, 46.15f, .1f, -0.53f, 47.1f, .8f, -0.5f, M("Panneau"));
            Plat(f, "Plateforme_Meuble", 45, 47.2f, .9f);
        }

        static void Chair(Transform p, float x, float z)
        {
            var c = new GameObject("Chaise").transform; c.SetParent(p, false);
            Box("Assise", c, x - .3f, .45f, z - .3f, x + .3f, .5f, z + .3f, M("Bois"));
            Box("Dossier", c, x - .3f, .5f, z + .25f, x + .3f, 1.15f, z + .3f, M("BoisFonce"));
            foreach (var dx in new[] { -.25f, .25f }) foreach (var dz in new[] { -.25f, .25f })
                Box("Pied", c, x + dx - .03f, 0, z + dz - .03f, x + dx + .03f, .45f, z + dz + .03f, M("BoisFonce"));
        }

        static void BuildSalon(Transform d, Tex t)
        {
            var s = new GameObject("Salon").transform; s.SetParent(d, false);
            Wall("MurSalon", s, 33, 45, 0, 4.6f, 9.5f, WallMat("MurSalon", t.salonWall, 33, 45, 0, 4.6f, .8f));
            Floor("SolSalon", s, 33, 45, 3.5f, 9.5f, 0, M("Parquet"));
            Box("CoteGauche", s, 32.8f, 0, 3.5f, 33, 4.6f, 9.5f, M("Sombre"));
            Box("CoteDroit", s, 45, 0, 3.5f, 45.2f, 4.6f, 9.5f, M("Sombre"));
            Prim(PrimitiveType.Cylinder, "TableRonde", s, new Vector3(38.5f, 1.08f, 7.4f), new Vector3(1.5f, .03f, 1.5f), M("Assiette"), true);
            Prim(PrimitiveType.Cylinder, "PiedTable", s, new Vector3(38.5f, .54f, 7.4f), new Vector3(.12f, .54f, .12f), M("BoisFonce"), true);
            Chair(s, 37, 7); Chair(s, 40.2f, 7.8f);
            var fr = new GameObject("CadreSalon").transform; fr.SetParent(s, false);
            Box("Bord", fr, 41.1f, 1.8f, 9.42f, 41.9f, 2.85f, 9.5f, M("Cadre"));
        }

        // Ampoule : la lumière est précalculée (Baked) ; l'ampoule et son halo sont émissifs.
        static Bulb MakeBulb(Transform p, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var root = new GameObject(name).transform; root.SetParent(p, false); root.localPosition = pos;
            var glowMat = SaveMat(name + "_Verre" + Mathf.RoundToInt(pos.x), CuisineArt.Unlit(col));
            var haloMat = SaveMat(name + "_Halo" + Mathf.RoundToInt(pos.x), CuisineArt.Unlit(new Color(col.r, col.g, col.b, .55f)).WithTex(TexOf("Halo")).Transparent(true));
            Prim(PrimitiveType.Cylinder, "Fil", root, new Vector3(0, (4.6f - pos.y) / 2, 0), new Vector3(.02f, (4.6f - pos.y) / 2, .02f), M("Fil"), false);
            var glow = Prim(PrimitiveType.Sphere, "Verre", root, Vector3.zero, Vector3.one * .24f, glowMat, false);
            var halo = Prim(PrimitiveType.Quad, "Halo", root, new Vector3(0, 0, -.05f), new Vector3(1.5f, 1.5f, 1), haloMat, false);
            var lg = new GameObject("LumierePrecalculee");
            lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, -.15f, 0);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.color = col; l.intensity = intensity; l.range = range;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.shadows = LightShadows.Soft;
            var b = root.gameObject.AddComponent<Bulb>();
            b.glow = glow.GetComponent<Renderer>(); b.halo = halo.GetComponent<Renderer>();
            return b;
        }

        static Texture2D TexOf(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        // sondes de lumière : le savon, le tueur et les objets mobiles reçoivent la lumière précalculée des ampoules
        static void BuildProbes(Transform d)
        {
            var g = new GameObject("SondesLumiere"); g.transform.SetParent(d, false);
            var lp = g.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            for (float x = -1; x <= 59; x += 3)
                foreach (var y in new[] { .3f, 1.4f, 3.2f })
                    foreach (var z in new[] { -1.5f, 1.5f }) pts.Add(new Vector3(x, y, z));
            foreach (var x in new[] { 35f, 38.5f, 42f }) pts.Add(new Vector3(x, 1.5f, 6.5f));
            lp.probePositions = pts.ToArray();
        }

        // ---------------- éléments de jeu ----------------
        static Stain MakeStain(Transform p, float x, float y, float hp, string col, bool fin)
        {
            var st = Comp<Stain>(fin ? "GrandeFlaque" : "Tache", p, new Vector3(x, y, .05f));
            st.hp = hp; st.final = fin; st.size = .9f + hp * .32f;
            var dec = Prim(PrimitiveType.Quad, "Decal", st.transform, new Vector3(0, .02f, 0), new Vector3(st.size, st.size, 1), M("Tache" + col.Substring(1)), false, new Vector3(90, Random.Range(0, 360f), 0));
            dec.transform.localEulerAngles = new Vector3(90, 0, Random.Range(0, 360f));
            var ring = Prim(PrimitiveType.Quad, "Anneau", st.transform, new Vector3(0, .035f, 0), new Vector3(st.size * 1.08f, st.size * 1.08f, 1), M("AnneauTache"), false, new Vector3(90, 0, 0));
            st.decal = dec.GetComponent<Renderer>(); st.ring = ring.GetComponent<Renderer>();
            return st;
        }

        static void MakeWater(Transform p, float x, float y)
        {
            var w = Comp<WaterPuddle>("Flaque", p, new Vector3(x, y, .1f));
            w.disc = Prim(PrimitiveType.Quad, "Eau", w.transform, new Vector3(0, .03f, 0), new Vector3(1.4f, 1.4f, 1), M("Eau"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.shine = Prim(PrimitiveType.Quad, "Reflet", w.transform, new Vector3(0, .04f, 0), new Vector3(1.4f, 1.4f, 1), M("EauReflet"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.drop = Prim(PrimitiveType.Sphere, "Goutte", w.transform, new Vector3(0, 2, 0), new Vector3(.12f, .22f, .12f), M("Goutte"), false).transform;
            w.ripplePrefab = Prim(PrimitiveType.Quad, "Rond", w.transform, new Vector3(0, .05f, 0), new Vector3(.2f, .2f, 1), M("Rond"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.ripplePrefab.gameObject.SetActive(false);
        }

        static void MakeBottle(Transform p, float x, float y)
        {
            var pr = Comp<FragileProp>("Bouteille", p, new Vector3(x, y, 0));
            pr.r = .25f;
            Prim(PrimitiveType.Cylinder, "Corps", pr.transform, new Vector3(0, .25f, 0), new Vector3(.22f, .25f, .22f), M("Bouteille"), false);
            Prim(PrimitiveType.Cylinder, "Goulot", pr.transform, new Vector3(0, .58f, 0), new Vector3(.09f, .09f, .09f), M("Bouteille"), false);
        }

        static void MakePlates(Transform p, float x, float y)
        {
            var pr = Comp<FragileProp>("PileAssiettes", p, new Vector3(x, y, 0));
            pr.r = .35f;
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "Assiette", pr.transform, new Vector3(0, .03f + i * .05f, 0), new Vector3(.54f, .02f, .54f), M("Assiette"), false);
        }

        static RadioProp MakeRadio(Transform p, float x, float y)
        {
            var r = Comp<RadioProp>("Radio", p, new Vector3(x, y, .3f));
            Prim(PrimitiveType.Cube, "Boitier", r.transform, new Vector3(0, .17f, 0), new Vector3(.6f, .34f, .3f), M("Radio"), false);
            r.dial = Prim(PrimitiveType.Cube, "Cadran", r.transform, new Vector3(0, .2f, -.16f), new Vector3(.3f, .1f, .02f), M("Cadran"), false).GetComponent<Renderer>();
            Prim(PrimitiveType.Cylinder, "Antenne", r.transform, new Vector3(.2f, .55f, 0), new Vector3(.015f, .22f, .015f), M("Metal"), false, new Vector3(0, 0, -20));
            return r;
        }

        static Transform BuildEndDoor(Transform p, out SidePlatform plat)
        {
            var door = Box("PorteDuFond", p, 57.3f, 0, -1.3f, 57.7f, 3, 1.3f, M("Bois"), false).transform;
            Box("EncadrementPorte", p, 56.8f, 0, 1.4f, 58.2f, 4.6f, 3.5f, M("Sombre"));
            plat = Comp<SidePlatform>("Mur_PorteDuFond", p, Vector3.zero);
            plat.x1 = 57.25f; plat.x2 = 61; plat.top = 20;
            return door;
        }

        static SavonController BuildSoap(out Light soapLight)
        {
            var root = new GameObject("Savon");
            root.transform.position = new Vector3(2, 0, 0);
            var sc = root.AddComponent<SavonController>();
            sc.xMin = .2f; sc.xMax = 60;
            var body = Prim(PrimitiveType.Sphere, "Corps", root.transform, new Vector3(0, .36f, 0), new Vector3(1.2f, .72f, .9f), M("Savon"), false);
            var shine = Prim(PrimitiveType.Sphere, "Reflet", root.transform, new Vector3(0, .66f, -.05f), new Vector3(.72f, .14f, .46f), M("SavonReflet"), false);
            sc.body = body.transform; sc.bodyRenderer = body.GetComponent<Renderer>(); sc.shine = shine.GetComponent<Renderer>();
            var rnd = new System.Random(4);
            float R() => (float)rnd.NextDouble();
            float Top(float x, float z) { float k = 1 - (x / .6f) * (x / .6f) - (z / .45f) * (z / .45f); return k < 0 ? -1 : .36f + .36f * Mathf.Sqrt(k); }
            var spots = new List<Transform>();
            while (spots.Count < 14)
            {
                float x = (R() - .5f) * 1.0f, z = (R() - .5f) * .7f, y = Top(x, z);
                if (y < .45f) continue;
                float s = .1f + R() * .14f;
                var sp = Prim(PrimitiveType.Sphere, "Moisi", root.transform, new Vector3(x, y - .01f, z), new Vector3(s, s * .35f, s), M("Moisi"), false);
                sp.SetActive(false); spots.Add(sp.transform);
            }
            var cracks = new List<Transform>();
            for (int i = 0; i < 7; i++)
            {
                float x = (R() - .5f) * .7f, z = (R() - .5f) * .45f, y = Mathf.Max(.4f, Top(x, z));
                var cr = Prim(PrimitiveType.Cube, "Fissure", root.transform, new Vector3(x, y, z), new Vector3(.18f + R() * .22f, .012f, .018f), M("Fissure"), false, new Vector3(0, R() * 170, 0));
                cr.SetActive(false); cracks.Add(cr.transform);
            }
            sc.spots = spots.ToArray(); sc.cracks = cracks.ToArray();
            sc.beatRing = Prim(PrimitiveType.Quad, "AnneauRythme", null, new Vector3(2, .05f, 0), new Vector3(2, 2, 1), M("AnneauRythme"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            sc.bubble = Prim(PrimitiveType.Sphere, "BulleSilence", null, new Vector3(2, .4f, 0), Vector3.one * 2.2f, M("Bulle"), false).GetComponent<Renderer>();
            sc.bubble.gameObject.SetActive(false);
            // la seule lumière temps réel de la scène
            var lg = new GameObject("LumiereSavon (temps réel)");
            lg.transform.position = new Vector3(2, 3.4f, -.8f);
            soapLight = lg.AddComponent<Light>();
            soapLight.type = LightType.Point; soapLight.color = CuisineArt.Hex("#e6f0c8");
            soapLight.intensity = 2; soapLight.range = 8; soapLight.shadows = LightShadows.None;
            soapLight.lightmapBakeType = LightmapBakeType.Realtime;
            sc.soapLight = soapLight;
            return sc;
        }

        static Transform BuildKiller(out Transform head)
        {
            var k = new GameObject("Tueur").transform;
            k.localScale = Vector3.one * 1.1f;
            var m = M("Tueur");
            Prim(PrimitiveType.Cylinder, "Corps", k, new Vector3(0, 1.45f, 0), new Vector3(.84f, 1.45f, .84f), m, false, new Vector3(-4.6f, 0, 0));
            Prim(PrimitiveType.Sphere, "Epaules", k, new Vector3(0, 2.85f, .05f), new Vector3(1.35f, .55f, .8f), m, false);
            Prim(PrimitiveType.Cylinder, "Cou", k, new Vector3(0, 3.15f, -.05f), new Vector3(.26f, .18f, .26f), m, false);
            head = new GameObject("Tete").transform; head.SetParent(k, false); head.localPosition = new Vector3(0, 3.5f, -.12f);
            Prim(PrimitiveType.Sphere, "Crane", head, Vector3.zero, new Vector3(.61f, .78f, .65f), m, false);
            foreach (var s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cylinder, "Bras", k, new Vector3(s * .66f, 1.75f, -.12f), new Vector3(.18f, 1.25f, .18f), m, false, new Vector3(6.9f, 0, -s * 5.7f));
                Prim(PrimitiveType.Sphere, "Main", k, new Vector3(s * .78f, .5f, -.28f), new Vector3(.21f, .39f, .21f), m, false);
                Prim(PrimitiveType.Sphere, "Oeil", head, new Vector3(s * .12f, .05f, -.3f), new Vector3(.17f, .07f, .06f), M("Yeux"), false);
            }
            k.gameObject.SetActive(false);
            return k;
        }

        static Fx BuildFx(Transform parent)
        {
            var go = new GameObject("Effets"); go.transform.SetParent(parent, false);
            var fx = go.AddComponent<Fx>();
            var psGo = new GameObject("Gerbes"); psGo.transform.SetParent(go.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.startSpeed = 0; main.startLifetime = 1; main.startSize = .2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = .6f; main.maxParticles = 300;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = M("Particules"); pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false;
            fx.bursts = ps;
            fx.wavePrefab = Prim(PrimitiveType.Quad, "OndeModele", go.transform, Vector3.zero, Vector3.one, M("Onde"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            fx.wavePrefab.gameObject.SetActive(false);
            return fx;
        }

        static CuisineHud BuildHud(Tex t, CuisineGame game)
        {
            var go = new GameObject("Interface", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            go.AddComponent<GraphicRaycaster>();
            var hud = go.AddComponent<CuisineHud>();
            hud.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/VT323 SDF.asset");
            hud.circle = t.circle; hud.ring = t.ringUi; hud.vignetteSprite = t.vignette; hud.dropFill = t.dropFill; hud.dropOutline = t.dropLine;
            hud.gaugeNoise = t.gNoise; hud.gaugeTime = t.gTime; hud.gaugeUlti = t.gUlti;
            hud.game = game;
            hud.Build();
            return hud;
        }

        static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
