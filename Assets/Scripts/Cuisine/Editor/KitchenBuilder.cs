using System.IO;
using System.Linq;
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
        internal const string ScenePath = "Assets/Scenes/Proto_Cuisine.unity";
        // dossier des fichiers générés : un par pièce (la salle de bain utilise les mêmes outils, dans son propre dossier)
        internal static string GenDir = "Assets/Cuisine Generated";
        internal static string LightingName = "CuisineLighting";
        static string TexDir => GenDir + "/Textures";
        static string MatDir => GenDir + "/Materials";

        internal static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("Cuisine/Construire la scène Proto_Cuisine")]
        public static void BuildMenu() => Build(true);

        [MenuItem("Cuisine/Construire sans précalculer les lumières")]
        public static void BuildNoBake() => Build(false);

        public static void Build(bool bake)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitte le mode Play avant de construire la scène."); return; }
            GenDir = "Assets/Cuisine Generated"; LightingName = "CuisineLighting";
            // les fichiers générés (textures, matériaux) sont recréés à chaque construction ;
            // les décors des créas sont ailleurs (Assets/Art) et ne sont jamais écrasés
            AssetDatabase.DeleteAsset(GenDir);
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
            var spriteMat = SaveMat("CalquePeint", new Material(Shader.Find("Sprites/Default")));
            var d2 = KitchenDecor2D.Build(decor, spriteMat);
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
            var door = d2.endDoor; var doorPlat = d2.endDoorWall;

            var soap = BuildSoap(out var soapLight);
            var killer = BuildKiller(out var head);

            // caméra
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = KitchenDecor2D.Fov; cam.nearClipPlane = .1f; cam.farClipPlane = 80;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.allowHDR = false; cam.allowMSAA = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false; camData.antialiasing = AntialiasingMode.None; camData.renderShadows = false;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(6.5f, KitchenDecor2D.CamY, KitchenDecor2D.CamZ), Quaternion.identity);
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

        internal static void OnBaked()
        {
            Lightmapping.bakeCompleted -= OnBaked;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Cuisine] Lumières précalculées et scène enregistrée.");
        }

        // ---------------- réglages du rendu (borne) ----------------
        internal static void ConfigurePipeline()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var a = AssetDatabase.LoadMainAssetAtPath(path);
                if (a == null) continue;
                var so = new SerializedObject(a);
                so.FindProperty("m_SupportsHDR").boolValue = false;
                so.FindProperty("m_MainLightShadowsSupported").boolValue = false;
                so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
                // décors pixellisés (voir PixelLook) : rendu au tiers de l'écran (640×360), agrandi sans lissage
                so.FindProperty("m_RenderScale").floatValue = 1f / PixelLook.DefaultFactor;
                so.FindProperty("m_UpscalingFilter").intValue = (int)UnityEngine.Rendering.Universal.UpscalingFilterSelection.Point;
                so.FindProperty("m_MSAA").intValue = 1;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(a);
            }
            AssetDatabase.SaveAssets();
        }

        internal static void ConfigureLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.30f, .33f, .28f);
            RenderSettings.ambientEquatorColor = new Color(.22f, .23f, .18f);
            RenderSettings.ambientGroundColor = new Color(.12f, .11f, .08f);
            RenderSettings.fog = false; // l'ambiance est peinte dans les décors 2D (les sprites ne reçoivent pas le brouillard)
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = CuisineArt.Hex("#0a1214");
            RenderSettings.fogDensity = .035f;

            string lsPath = GenDir + "/" + LightingName + ".lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null) { ls = new LightingSettings { name = LightingName }; AssetDatabase.CreateAsset(ls, lsPath); }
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
        internal class Tex
        {
            public Texture2D wall, salonWall, floor, wood, splat, ring, disc, soft, ring2;
            public Sprite circle, ringUi, vignette, dropFill, dropLine, gNoise, gTime, gUlti;
        }

        internal static Tex MakeTextures()
        {
            var t = new Tex();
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

        internal static string WritePng(Texture2D t, string name)
        {
            var path = $"{TexDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return path;
        }

        internal static Texture2D SaveTex(Texture2D t, string name, bool unused, bool repeat)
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

        internal static Sprite SaveSprite(Texture2D t, string name)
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

        internal static Material SaveMat(string name, Material m)
        {
            var path = $"{MatDir}/{name}.mat";
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old != null) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; old.renderQueue = m.renderQueue; CopyTags(m, old); EditorUtility.SetDirty(old); mats[name] = old; return old; }
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            mats[name] = m;
            return m;
        }

        internal static void CopyTags(Material from, Material to)
        {
            to.SetOverrideTag("RenderType", from.GetTag("RenderType", false, ""));
            to.globalIlluminationFlags = from.globalIlluminationFlags;
            foreach (var p in new[] { "DepthOnly", "ShadowCaster" }) to.SetShaderPassEnabled(p, from.GetShaderPassEnabled(p));
        }

        internal static Material M(string name) => mats[name];

        internal static void MakeMaterials(Tex t)
        {
            SaveMat("Metal", CuisineArt.Lit(CuisineArt.Hex("#8a8f96"), .7f, .6f));
            SaveMat("Fil", CuisineArt.Unlit(CuisineArt.Hex("#111111")));
            SaveMat("Tueur", CuisineArt.Unlit(CuisineArt.Hex("#030303")));
            SaveMat("OmbreSavon", CuisineArt.Unlit(new Color(0, 0, 0, .55f)).WithTex(t.soft).Transparent());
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

        // ---------------- géométrie ----------------
        internal static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool isStatic, Vector3? euler = null)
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

        internal static GameObject Box(string name, Transform p, float x1, float y1, float z1, float x2, float y2, float z2, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Cube, name, p, new Vector3((x1 + x2) / 2, (y1 + y2) / 2, (z1 + z2) / 2), new Vector3(Mathf.Abs(x2 - x1), Mathf.Abs(y2 - y1), Mathf.Abs(z2 - z1)), m, isStatic);

        // plan vertical tourné vers la caméra
        internal static GameObject Wall(string name, Transform p, float x1, float x2, float y1, float y2, float z, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Quad, name, p, new Vector3((x1 + x2) / 2, (y1 + y2) / 2, z), new Vector3(x2 - x1, y2 - y1, 1), m, isStatic);

        internal static GameObject Floor(string name, Transform p, float x1, float x2, float z1, float z2, float y, Material m, bool isStatic = true)
            => Prim(PrimitiveType.Quad, name, p, new Vector3((x1 + x2) / 2, y, (z1 + z2) / 2), new Vector3(x2 - x1, z2 - z1, 1), m, isStatic, new Vector3(90, 0, 0));

        internal static T Comp<T>(string name, Transform parent, Vector3 pos) where T : Component
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            return g.AddComponent<T>();
        }

        internal static void Plat(Transform p, string name, float x1, float x2, float top, float y0 = 0)
        {
            var s = Comp<SidePlatform>(name, p, Vector3.zero);
            s.x1 = x1; s.x2 = x2; s.top = top; s.y0 = y0;
        }

        // Ampoule : la lumière est précalculée (Baked) ; l'ampoule et son halo sont émissifs.
        internal static Bulb MakeBulb(Transform p, string name, Vector3 pos, Color col, float intensity, float range)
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

        internal static Texture2D TexOf(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");

        // sondes de lumière : le savon, le tueur et les objets mobiles reçoivent la lumière précalculée des ampoules
        internal static void BuildProbes(Transform d)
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
        internal static Stain MakeStain(Transform p, float x, float y, float hp, string col, bool fin)
        {
            var st = Comp<Stain>(fin ? "GrandeFlaque" : "Tache", p, new Vector3(x, y, .05f));
            st.hp = hp; st.final = fin; st.size = .9f + hp * .32f;
            var dec = Prim(PrimitiveType.Quad, "Decal", st.transform, new Vector3(0, .02f, 0), new Vector3(st.size, st.size, 1), M("Tache" + col.Substring(1)), false, new Vector3(70, 0, Random.Range(0, 360f)));
            var ring = Prim(PrimitiveType.Quad, "Anneau", st.transform, new Vector3(0, .035f, 0), new Vector3(st.size * 1.08f, st.size * 1.08f, 1), M("AnneauTache"), false, new Vector3(70, 0, 0));
            st.decal = dec.GetComponent<Renderer>(); st.ring = ring.GetComponent<Renderer>();
            return st;
        }

        internal static void MakeWater(Transform p, float x, float y)
        {
            var w = Comp<WaterPuddle>("Flaque", p, new Vector3(x, y, .1f));
            w.disc = Prim(PrimitiveType.Quad, "Eau", w.transform, new Vector3(0, .03f, 0), new Vector3(1.4f, 1.4f, 1), M("Eau"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.shine = Prim(PrimitiveType.Quad, "Reflet", w.transform, new Vector3(0, .04f, 0), new Vector3(1.4f, 1.4f, 1), M("EauReflet"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.drop = Prim(PrimitiveType.Sphere, "Goutte", w.transform, new Vector3(0, 2, 0), new Vector3(.12f, .22f, .12f), M("Goutte"), false).transform;
            w.ripplePrefab = Prim(PrimitiveType.Quad, "Rond", w.transform, new Vector3(0, .05f, 0), new Vector3(.2f, .2f, 1), M("Rond"), false, new Vector3(90, 0, 0)).GetComponent<Renderer>();
            w.ripplePrefab.gameObject.SetActive(false);
        }

        internal static void MakeBottle(Transform p, float x, float y)
        {
            var pr = Comp<FragileProp>("Bouteille", p, new Vector3(x, y, 0));
            pr.r = .25f;
            Prim(PrimitiveType.Cylinder, "Corps", pr.transform, new Vector3(0, .25f, 0), new Vector3(.22f, .25f, .22f), M("Bouteille"), false);
            Prim(PrimitiveType.Cylinder, "Goulot", pr.transform, new Vector3(0, .58f, 0), new Vector3(.09f, .09f, .09f), M("Bouteille"), false);
        }

        internal static void MakePlates(Transform p, float x, float y)
        {
            var pr = Comp<FragileProp>("PileAssiettes", p, new Vector3(x, y, 0));
            pr.r = .35f;
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "Assiette", pr.transform, new Vector3(0, .03f + i * .05f, 0), new Vector3(.54f, .02f, .54f), M("Assiette"), false);
        }

        internal static RadioProp MakeRadio(Transform p, float x, float y)
        {
            var r = Comp<RadioProp>("Radio", p, new Vector3(x, y, .3f));
            Prim(PrimitiveType.Cube, "Boitier", r.transform, new Vector3(0, .17f, 0), new Vector3(.6f, .34f, .3f), M("Radio"), false);
            r.dial = Prim(PrimitiveType.Cube, "Cadran", r.transform, new Vector3(0, .2f, -.16f), new Vector3(.3f, .1f, .02f), M("Cadran"), false).GetComponent<Renderer>();
            Prim(PrimitiveType.Cylinder, "Antenne", r.transform, new Vector3(.2f, .55f, 0), new Vector3(.015f, .22f, .015f), M("Metal"), false, new Vector3(0, 0, -20));
            return r;
        }

        internal static SavonController BuildSoap(out Light soapLight)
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
            sc.shadowBlob = Prim(PrimitiveType.Quad, "OmbreSavon", null, new Vector3(2, .012f, 0), new Vector3(1.5f, 1.1f, 1), M("OmbreSavon"), false, new Vector3(90, 0, 0)).transform;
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

        // Le tueur : l'homme-bâton du dessin de Thaïs, façon « lurker » PS1 : corps pâle et lisse, visage vide,
        // deux petits yeux cerclés de rouge, basse résolution tramée (Assets/Art/Tueur/TUE_Tueur.png). L'image est posée sur un plan qui se tourne vers la caméra (KillerRig).
        // Environ 4,7 m (4,3 m × 1,1). « Tete » marque la hauteur de la tête (les directeurs la font osciller).
        internal const string KillerTex = "Assets/Art/Tueur/TUE_Tueur.png";
        internal const float KillerH = 4.3f;

        internal static Transform BuildKiller(out Transform head)
        {
            var k = new GameObject("Tueur").transform;
            k.localScale = Vector3.one * 1.1f;

            AssetDatabase.ImportAsset(KillerTex);
            var ti = (TextureImporter)AssetImporter.GetAtPath(KillerTex);
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048; ti.sRGBTexture = true;
            ti.filterMode = FilterMode.Point;                 // gros pixels nets, façon PS1
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(KillerTex);
            var mat = SaveMat("TueurPeint", CuisineArt.Unlit(Color.white).WithTex(tex).Cutout(.4f));

            const int frames = 4;                                // planche : 4 images du cycle de marche côte à côte
            float w = KillerH * tex.width / frames / tex.height;
            var q = Prim(PrimitiveType.Quad, "Silhouette peinte", k, new Vector3(0, KillerH / 2, 0), new Vector3(w, KillerH, 1), mat, false);
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            head = new GameObject("Tete").transform; head.SetParent(k, false); head.localPosition = new Vector3(0, KillerH * .937f, -.05f);

            // yeux qui luisent dans le noir : deux points rouge-rose en additif, juste devant l'image
            var gt = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float v = 0;
                    foreach (var ex in new[] { 16f, 48f })
                    {
                        float dd = Mathf.Sqrt((x + .5f - ex) * (x + .5f - ex) + (y + .5f - 16) * (y + .5f - 16));
                        v += Mathf.Exp(-(dd / 2.2f) * (dd / 2.2f)) + .35f * Mathf.Exp(-(dd / 7f) * (dd / 7f));
                    }
                    gt.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(v)));
                }
            gt.Apply();
            var glowTex = SaveTex(gt, "TueurYeuxLueur", false, false);
            var glowMat = SaveMat("TueurYeuxLueur", CuisineArt.Unlit(new Color(1f, .3f, .38f, 1)).WithTex(glowTex).Transparent(true));
            // positions des yeux dans l'image : x = 0,302 et 0,404 de la largeur, y = 0,065 depuis le haut
            var glow = Prim(PrimitiveType.Quad, "Yeux (lueur)", q.transform, new Vector3(-.147f, .435f, -.003f), new Vector3(.204f, .035f, 1), glowMat, false);
            glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var rig = k.gameObject.AddComponent<KillerRig>();
            rig.sprite = q.transform; rig.spriteRenderer = q.GetComponent<Renderer>();
            rig.eyeGlow = glow.GetComponent<Renderer>();
            rig.frames = frames;
            k.gameObject.SetActive(false);
            return k;
        }

        internal static Fx BuildFx(Transform parent)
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

        internal static CuisineHud BuildHud(Tex t, CuisineGame game)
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

        // ordre du jeu : la salle de bain (si elle existe), la cuisine, puis la poursuite ; les autres scènes sont désactivées
        internal static void AddToBuildSettings()
        {
            const string bath = "Assets/Scenes/Proto_SalleDeBain.unity";
            var order = new List<string>();
            if (File.Exists(bath)) order.Add(bath);
            if (File.Exists(ScenePath)) order.Add(ScenePath);
            const string chase = "Assets/Scenes/Proto_Poursuite.unity";
            if (File.Exists(chase)) order.Add(chase);
            var list = order.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            foreach (var s in EditorBuildSettings.scenes) if (!order.Contains(s.path)) list.Add(new EditorBuildSettingsScene(s.path, false));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
