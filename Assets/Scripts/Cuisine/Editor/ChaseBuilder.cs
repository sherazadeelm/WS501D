using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cuisine.EditorTools
{
    // Construit la scène Proto_Poursuite (dernière partie, après la cuisine), d'après le prototype web.
    // Décor PROVISOIRE en attendant les maps des créas : un long couloir en 3D (parquet, murs, plafond),
    // peint avec le même code que le prototype (Assets/Art/Poursuite). Les obstacles, portes, flaques et séries de taches
    // sont créés au lancement par ChaseGame, au hasard à chaque partie.
    // Pas de précalcul des lumières : lumière du savon, lumière rouge du tueur, néons et lumière de la sortie, en temps réel.
    public static class ChaseBuilder
    {
        const string ScenePath = "Assets/Scenes/Proto_Poursuite.unity";
        const string Gen = "Assets/Poursuite Generated";
        const string Art = "Assets/Art/Poursuite";

        // Le monstre de Blender qui court : 12 images du cycle de course, puis une image debout, rendues depuis
        // jumpscare_monstre.blend (TUE_Course.png). Remplace l'image peinte, dans la poursuite seulement.
        public static void UseRunner(Transform killer)
        {
            const string path = "Assets/Art/Tueur/TUE_Course.png";
            const float height = 3.9f;                       // il touche presque le plafond (4 m)
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 4096; ti.filterMode = FilterMode.Bilinear;
            // de loin, des versions réduites de l'image, qui gardent l'épaisseur du cou et des jambes
            ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = .3f;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var rig = killer.GetComponent<KillerRig>();
            var old = KitchenBuilder.GenDir; KitchenBuilder.GenDir = Gen;
            rig.spriteRenderer.sharedMaterial = KitchenBuilder.SaveMat("MonstreCourse", CuisineArt.Unlit(Color.white).WithTex(tex).Cutout(.3f));
            KitchenBuilder.GenDir = old;
            killer.localScale = Vector3.one;
            rig.frames = 12; rig.runSheet = true; rig.stride = 3; rig.jitter = .5f; rig.tint = Color.white;
            rig.sprite.localPosition = new Vector3(0, height / 2, 0);
            rig.sprite.localScale = new Vector3(height * tex.width / 13f / tex.height, height, 1);
            if (rig.eyeGlow) rig.eyeGlow.gameObject.SetActive(false);   // il a les yeux noirs
            rig.eyeGlow = null;
            EditorUtility.SetDirty(rig);
        }

        [MenuItem("Cuisine/Construire la scène Proto_Poursuite")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitte le mode Play avant de construire la scène."); return; }
            KitchenBuilder.GenDir = Gen; KitchenBuilder.LightingName = "PoursuiteLighting";
            AssetDatabase.DeleteAsset(Gen);
            Directory.CreateDirectory(Gen + "/Textures");
            Directory.CreateDirectory(Gen + "/Materials");
            KitchenBuilder.mats.Clear();

            if (!File.Exists(ScenePath))
            {
                var fresh = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(fresh, ScenePath);
            }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);

            KitchenBuilder.ConfigurePipeline();
            var tex = KitchenBuilder.MakeTextures();
            KitchenBuilder.MakeMaterials(tex);
            KitchenBuilder.ConfigureLighting();
            Lightmapping.lightingSettings.bakedGI = false;
            // le couloir rouge de l'animation Blender (jumpscare, transition) : ampoules rouge-orangé, brouillard rouge sombre
            RenderSettings.ambientSkyColor = new Color(.80f, .52f, .46f);
            RenderSettings.ambientEquatorColor = new Color(.62f, .36f, .32f);
            RenderSettings.ambientGroundColor = new Color(.26f, .12f, .10f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = CuisineArt.Hex("#140302"); RenderSettings.fogDensity = .03f;

            int L = 132; float U = 3, len = L * U + 40, zMid = (-15 + L * U + 25) / 2f;

            // ---- matériaux du couloir et des obstacles
            Texture2D Rep(string file)
            {
                var path = $"{Art}/{file}.png";
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti && ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.SaveAndReimport(); }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            // POU_Mur, POU_Parquet, POU_Plafond : photographiés à plat dans la scène Blender (~/Blender/jumpscare/textures_couloir.py).
            // Le mur (7 m × 2,6 m, deux portes) est posé sur 4 m de haut : répété tous les 10,8 m.
            const float WallTile = 4 * 7 / 2.6f;
            var floorM = KitchenBuilder.SaveMat("Parquet", CuisineArt.Lit(Color.white, .1f).WithTex(Rep("POU_Parquet"), new Vector2(7 / 2.5f, len / 2.5f)));
            var wallM = KitchenBuilder.SaveMat("MurCouloir", CuisineArt.Lit(Color.white, .05f).WithTex(Rep("POU_Mur"), new Vector2(len / WallTile, 1)));
            var ceilM = KitchenBuilder.SaveMat("Plafond", CuisineArt.Lit(Color.white, 0).WithTex(Rep("POU_Plafond"), new Vector2(7 / 4f, len / 4)));
            var wood = KitchenBuilder.SaveMat("BoisObstacle", CuisineArt.Lit(CuisineArt.Hex("#5a3d22"), .2f));
            var dark = KitchenBuilder.SaveMat("Cloison", CuisineArt.Lit(CuisineArt.Hex("#150406"), .1f));
            var doorLit = KitchenBuilder.SaveMat("BonnePorte", CuisineArt.Unlit(CuisineArt.Hex("#f2c94c", .45f)).Transparent(true));
            var stainM = KitchenBuilder.SaveMat("Tache8a1424", CuisineArt.Lit(CuisineArt.Hex("#8a1424"), 0).WithTex(tex.splat).Cutout(.35f).Emissive(CuisineArt.Hex("#5a0b17") * .8f));
            var trailM = KitchenBuilder.SaveMat("Trainee", CuisineArt.Unlit(new Color(1, 1, 1, .6f)).WithTex(tex.soft).Transparent());
            var exitM = KitchenBuilder.SaveMat("Sortie", CuisineArt.Unlit(CuisineArt.Hex("#ffe9a8")));
            var waterSprite = KitchenBuilder.SaveSprite(CuisineArt.GaugeFill(CuisineArt.Grad((0, "#2f7fc4"), (1, "#7cc8ff")), "x"), "UI_JaugeEau");

            // ---- le couloir
            var decor = new GameObject("Decor (provisoire, en attendant les maps)").transform;
            var fl = KitchenBuilder.Prim(PrimitiveType.Quad, "Parquet", decor, new Vector3(0, 0, zMid), new Vector3(7, len, 1), floorM, true, new Vector3(90, 0, 0));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Mur gauche", decor, new Vector3(-3.5f, 2, zMid), new Vector3(len, 4, 1), wallM, true, new Vector3(0, -90, 0));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Mur droit", decor, new Vector3(3.5f, 2, zMid), new Vector3(len, 4, 1), wallM, true, new Vector3(0, 90, 0));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Plafond", decor, new Vector3(0, 4, zMid), new Vector3(7, len, 1), ceilM, true, new Vector3(-90, 0, 0));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Fond derrière le tueur", decor, new Vector3(0, 2, -15), new Vector3(7, 4, 1), dark, true, new Vector3(0, 180, 0));
            // ampoules nues qui pendent au plafond (au lieu des néons), et quelques traces de sang
            var bulbM = KitchenBuilder.SaveMat("Ampoule", CuisineArt.Unlit(CuisineArt.Hex("#ff8a5a")));
            var cordM = KitchenBuilder.SaveMat("Fil", CuisineArt.Unlit(CuisineArt.Hex("#0a0202")));
            for (int k = 2; k < L; k += 5)
            {
                float bx = k % 2 == 0 ? .6f : -.6f;
                KitchenBuilder.Prim(PrimitiveType.Cube, "Fil", decor, new Vector3(bx, 3.6f, k * U), new Vector3(.02f, .8f, .02f), cordM, true);
                KitchenBuilder.Prim(PrimitiveType.Sphere, "Ampoule", decor, new Vector3(bx, 3.15f, k * U), new Vector3(.14f, .2f, .14f), bulbM, true);
            }
            var rnd = new System.Random(7);
            for (int k = 0; k < L; k += 6)
            {
                float side = rnd.NextDouble() < .5 ? -3.47f : 3.47f;
                KitchenBuilder.Prim(PrimitiveType.Quad, "Sang au mur", decor, new Vector3(side, 1.4f + (float)rnd.NextDouble(), k * U + (float)rnd.NextDouble() * 6),
                    new Vector3(1.6f, 1.6f, 1), KitchenBuilder.M("Tache6a0f1d"), true, new Vector3(0, side < 0 ? -90 : 90, 0));
            }
            // la sortie, tout au bout
            float exitZ = L * U;
            KitchenBuilder.Prim(PrimitiveType.Quad, "Sortie", decor, new Vector3(0, 1.7f, exitZ + 2), new Vector3(3, 3.4f, 1), exitM, true);
            var exitLight = new GameObject("Lumiere de la sortie").AddComponent<Light>();
            exitLight.transform.SetParent(decor); exitLight.transform.position = new Vector3(0, 2, exitZ);
            exitLight.type = LightType.Point; exitLight.color = CuisineArt.Hex("#ffe9a8"); exitLight.intensity = 3; exitLight.range = 16;
            exitLight.lightmapBakeType = LightmapBakeType.Realtime; exitLight.shadows = LightShadows.None;

            // ---- le savon (vue de dos), son anneau de rythme et sa lumière
            var soap = new GameObject("Savon").transform;
            var body = KitchenBuilder.Prim(PrimitiveType.Sphere, "Corps", soap, new Vector3(0, .36f, 0), new Vector3(1.2f, .72f, .9f), KitchenBuilder.M("Savon"), false);
            KitchenBuilder.Prim(PrimitiveType.Sphere, "Reflet", body.transform, new Vector3(0, .42f, -.05f), new Vector3(.6f, .2f, .5f), KitchenBuilder.M("SavonReflet"), false);
            KitchenBuilder.Prim(PrimitiveType.Quad, "OmbreSavon", soap, new Vector3(0, .012f, 0), new Vector3(1.5f, 1.1f, 1), KitchenBuilder.M("OmbreSavon"), false, new Vector3(90, 0, 0));
            var ring = KitchenBuilder.Prim(PrimitiveType.Quad, "AnneauRythme", null, Vector3.zero, new Vector3(2, 2, 1), KitchenBuilder.M("AnneauRythme"), false, new Vector3(90, 0, 0));
            var soapLight = new GameObject("LumiereSavon (temps réel)").AddComponent<Light>();
            soapLight.type = LightType.Point; soapLight.color = CuisineArt.Hex("#ffd0c0"); soapLight.intensity = 2; soapLight.range = 10;
            soapLight.lightmapBakeType = LightmapBakeType.Realtime; soapLight.shadows = LightShadows.None;

            // ---- le tueur, et sa lumière rouge
            var killer = KitchenBuilder.BuildKiller(out _);
            UseRunner(killer);
            var kl = new GameObject("LumiereTueur").AddComponent<Light>();
            kl.type = LightType.Point; kl.color = CuisineArt.Hex("#ff2a20"); kl.intensity = 1; kl.range = 7;
            kl.lightmapBakeType = LightmapBakeType.Realtime; kl.shadows = LightShadows.None;

            // ---- caméra de course
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62; cam.nearClipPlane = .1f; cam.farClipPlane = 120;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = CuisineArt.Hex("#140302");
            cam.allowHDR = false; cam.allowMSAA = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false; camData.antialiasing = AntialiasingMode.None; camData.renderShadows = false;
            camGo.AddComponent<AudioListener>();
            camGo.transform.SetPositionAndRotation(new Vector3(0, 1.6f, -8), Quaternion.Euler(0, 180, 0));

            // ---- règles
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/CuisineControls.inputactions");
            var jeu = new GameObject("Jeu");
            var clock = jeu.AddComponent<BeatClock>(); clock.bpm = 120;
            var sfx = jeu.AddComponent<ProcSfx>();
            var exit = jeu.AddComponent<ArcadeExit>(); exit.controls = controls;
            var fx = KitchenBuilder.BuildFx(jeu.transform);
            var game = jeu.AddComponent<ChaseGame>();
            game.controls = controls; game.clock = clock; game.sfx = sfx; game.fx = fx; game.cam = cam;
            game.soap = soap; game.soapBody = body.transform; game.beatRing = ring.GetComponent<Renderer>(); game.soapLight = soapLight;
            game.killer = killer; game.killerLight = kl; game.exitLight = exitLight;
            game.wood = wood; game.dark = dark; game.doorLit = doorLit; game.stainMat = stainM; game.ringMat = KitchenBuilder.M("AnneauTache");
            game.waterMat = KitchenBuilder.M("Eau"); game.trailMat = trailM;

            // ---- interface (construite au lancement par ChaseHud)
            var ui = new GameObject("Interface", typeof(RectTransform));
            var hud = ui.AddComponent<ChaseHud>();
            hud.osdDate = "NOV. 26 1998  04:01 AM";
            hud.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/VT323 SDF.asset");
            hud.circle = tex.circle; hud.vignetteSprite = tex.vignette; hud.gaugeWater = waterSprite;
            game.hud = hud;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            KitchenBuilder.AddToBuildSettings();
            Debug.Log("[Poursuite] Scène construite.");
        }
    }
}
