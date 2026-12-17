using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    // Construit la scène Proto_SalleDeBain (première pièce) avec les mêmes outils que la cuisine (KitchenBuilder) :
    // mêmes règles (CuisineGame), même savon, même interface, mêmes contraintes de la borne.
    // Les fichiers générés vont dans « Assets/SalleDeBain Generated » : construire une pièce n'efface pas l'autre.
    // Taches de la salle de bain : rythme plus lent (84 BPM), motifs plus simples, pas de Grand Bain,
    // le bruit ne fait pas venir le tueur ; la partie commence savon sec, à côté d'une flaque, pour apprendre l'eau.
    public static class BathroomBuilder
    {
        const string ScenePath = "Assets/Scenes/Proto_SalleDeBain.unity";
        const string Gen = "Assets/SalleDeBain Generated";

        [MenuItem("Cuisine/Construire la scène Proto_SalleDeBain")]
        public static void BuildMenu() => Build(true);

        [MenuItem("Cuisine/Construire la salle de bain sans précalculer les lumières")]
        public static void BuildNoBake() => Build(false);

        public static void Build(bool bake)
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Quitte le mode Play avant de construire la scène."); return; }
            KitchenBuilder.GenDir = Gen; KitchenBuilder.LightingName = "SalleDeBainLighting";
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
            // lumière plus froide que dans la cuisine
            RenderSettings.ambientSkyColor = new Color(.28f, .32f, .36f);
            RenderSettings.ambientEquatorColor = new Color(.19f, .22f, .24f);
            RenderSettings.ambientGroundColor = new Color(.09f, .10f, .11f);
            // dans le miroir : un couloir sombre avec une porte, qui n'est pas dans la maison (repli : l'ancien visage dessiné par code)
            const string facePath = "Assets/Art/Tueur/TUE_Miroir.png";
            AssetDatabase.ImportAsset(facePath);
            if (AssetImporter.GetAtPath(facePath) is TextureImporter fti) { fti.alphaIsTransparency = true; fti.wrapMode = TextureWrapMode.Clamp; fti.SaveAndReimport(); }
            var face = AssetDatabase.LoadAssetAtPath<Texture2D>(facePath);
            if (face == null) face = KitchenBuilder.SaveTex(FaceTexture(), "VisageMiroir", false, false);
            KitchenBuilder.SaveMat("VisageMiroir", CuisineArt.Unlit(Color.white).WithTex(face).Transparent());

            // ---- décor
            var decor = new GameObject("Decor").transform;
            var spriteMat = KitchenBuilder.SaveMat("CalquePeint", new Material(Shader.Find("Sprites/Default")));
            var d2 = BathroomDecor2D.Build(decor, spriteMat);
            var bulbs = new List<Bulb>();
            foreach (var x in new[] { 3f, 10f, 17f })
            {
                // ampoules discrètes : petit verre, petit halo, tout en haut
                var b = KitchenBuilder.MakeBulb(decor, "Ampoule", new Vector3(x, 4.3f, 1.6f), CuisineArt.Hex("#ffd0c0"), 3f, 14f);
                b.glow.transform.localScale = Vector3.one * .13f;
                b.halo.transform.localScale = new Vector3(.6f, .6f, 1);
                bulbs.Add(b);
            }
            KitchenBuilder.BuildProbes(decor);
            BuildProtoFloor(decor);
            AddClimbHints(decor);
            // le visage apparaît dans le miroir du mur du fond
            var mirrorFace = KitchenBuilder.Prim(PrimitiveType.Quad, "VisageMiroir", decor, new Vector3(10.05f, 3.4f, 3.45f), new Vector3(1f, 1.3f, 1), KitchenBuilder.M("VisageMiroir"), false);

            // ---- jeu : taches (de gauche à droite), flaques, objets fragiles
            var gameplay = new GameObject("Gameplay").transform;
            Stain S(float x, float y, float hp, string col, Stain.Mount m = Stain.Mount.Floor, float lift = 0, float dz = .05f)
            {
                var st = KitchenBuilder.MakeStain(gameplay, x, y, hp, col, false);
                st.mount = m; st.lift = lift; st.drawZ = dz; st.tilt = 90;      // à plat sur le sol, comme dans le prototype
                return st;
            }
            S(3.0f, 0, 2, "#7a1121");                                    // au sol, après la première flaque : on apprend l'eau
            S(4.9f, 0, 2, "#6a0f1d", Stain.Mount.Face, .85f, .05f);       // sur la grande serviette, frottée depuis le sol
            S(7.2f, 0, 2, "#7a1121", Stain.Mount.Face, .9f, .05f);        // sur la porte de l'armoire, depuis le sol
            S(7.62f, 3.34f, 2, "#5f7d12");                               // sur le dessus de l'armoire : barre → étagère → armoire
            S(13.6f, 0, 3, "#7a1121", Stain.Mount.Face, .45f, .05f);     // sur la face avant de la baignoire : on passe devant
            S(18.43f, 1.85f, 2, "#9a0f1c", Stain.Mount.Face, -.5f, .05f); // sur la face de la clim, debout dessus (baignoire → clim)
            KitchenBuilder.MakeWater(gameplay, 1.0f, 0);                 // départ : savon sec, la flaque est juste là
            KitchenBuilder.MakeWater(gameplay, 15.2f, .95f);             // dans la baignoire
            KitchenBuilder.MakeBottle(gameplay, 8.45f, 3.34f);           // sur l'armoire


            var soap = KitchenBuilder.BuildSoap(out var soapLight);
            soap.xMax = 23;
            soapLight.color = CuisineArt.Hex("#dfeaff");
            var killer = KitchenBuilder.BuildKiller(out var head);

            // ---- caméra (identique à la cuisine ; la pièce est plus courte)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46; cam.nearClipPlane = .1f; cam.farClipPlane = 80;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.allowHDR = false; cam.allowMSAA = false;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false; camData.antialiasing = AntialiasingMode.None; camData.renderShadows = false;
            camGo.AddComponent<AudioListener>();
            // vue du prototype web : caméra à 2,5 m, 8,4 m devant le savon, penchée de 7,6°, champ de 46°, qui monte avec le savon
            camGo.transform.SetPositionAndRotation(new Vector3(6.4f, 2.5f, -8.4f), Quaternion.Euler(7.6f, 0, 0));
            var cc = camGo.AddComponent<CuisineCamera>();
            cc.distance = 8.4f; cc.height = 2.5f; cc.pitch = 7.6f; cc.followY = .45f; cc.baseFov = 46; cc.follow = 6.5f;
            cc.minX = 6.4f; cc.maxX = 14.9f;

            // ---- règles et mise en scène
            var controls = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/CuisineControls.inputactions");
            var jeu = new GameObject("Jeu");
            var game = jeu.AddComponent<CuisineGame>();
            var clock = jeu.AddComponent<BeatClock>();
            var sfx = jeu.AddComponent<ProcSfx>();
            var dir = jeu.AddComponent<BathroomDirector>();
            var exit = jeu.AddComponent<ArcadeExit>();
            exit.controls = controls;
            var fx = KitchenBuilder.BuildFx(jeu.transform);
            // niveau 1 : lent et tolérant, il accélère à peine (les tests montraient qu'il allait trop vite)
            clock.bpm = 64; clock.windowMs = 170;
            game.controls = controls; game.clock = clock; game.sfx = sfx; game.soap = soap; game.cam = cc; game.director = dir; game.fx = fx;
            game.roomTitle = "SALLE DE BAIN"; game.roomColor = "#8fc4ff";
            game.roomIntro = "Frotte les taches en rythme avec les gouttes · HAUT pour grimper";
            game.musicLabel = "MUSIQUE 1";
            game.nextScene = "Proto_Cuisine";
            game.patternSet = "bathroom";
            game.limitBeats = 86;           // ≈ 1 min 20 à 64 BPM (le tempo monte un peu en route), puis la porte s'ouvre toute seule
            game.speedUpPerStain = .015f; game.maxSpeed = 1.12f;
            game.windowShrinkMs = 4; game.minWindowMs = 150;
            game.startWater = 0;            // savon sec au départ : la première tache apprend l'eau
            game.startDirt = 0;
            game.noiseCanKill = false; game.noiseCap = 90;
            game.allowGrandBain = false; game.spreadStains = false; game.driedEvery = 0;
            game.puddleCapacity = 140;
            cc.game = game;
            dir.game = game; dir.killer = killer; dir.killerHead = head; dir.soapLight = soapLight;
            dir.door = d2.door; dir.doorPlat = d2.doorWall;
            dir.bulbs = bulbs.ToArray();
            dir.mirrorFace = mirrorFace.GetComponent<Renderer>(); dir.mirrorX = 9.8f;
            // il passe devant la grande fenêtre, de droite à gauche
            dir.corridorX1 = 19.4f; dir.corridorX2 = 12.3f; dir.corridorZ = 3.3f; dir.corridorY = 0;
            dir.mirrorX = 10f;
            dir.exitX = 21.1f;

            var hud = KitchenBuilder.BuildHud(tex, game);
            hud.osdDate = "NOV. 26 1998  03:12 AM";
            game.hud = hud;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            KitchenBuilder.AddToBuildSettings();

            if (bake)
            {
                Lightmapping.bakeCompleted -= OnBaked;
                Lightmapping.bakeCompleted += OnBaked;
                Lightmapping.BakeAsync();
                Debug.Log("[Salle de bain] Scène construite, précalcul des lumières en cours…");
            }
            else Debug.Log("[Salle de bain] Scène construite (lumières non précalculées).");
        }

        // le sol du prototype web : carrelage bleu-gris de 50 cm (8 carreaux par motif de 4 m), joints sombres, crasse et
        // petites taches de sang. Texture SDB_SolProto.png peinte avec le même code que le prototype. Vrai sol en 3D,
        // du devant de l'écran jusqu'au mur du fond.
        static void AddClimbHints(Transform decor)
        {
            var mat = KitchenBuilder.SaveMat("IndiceGrimpe", CuisineArt.Unlit(CuisineArt.Hex("#ffd36a")).Transparent(true));
            var root = new GameObject("Indices meubles grimpables").transform;
            root.SetParent(decor, false);
            foreach (var p in decor.GetComponentsInChildren<SidePlatform>())
            {
                // les murs (porte, bords) ne sont pas des meubles
                var c = p.GetComponent<BoxCollider>();
                float x1 = p.transform.position.x - c.size.x / 2, x2 = p.transform.position.x + c.size.x / 2;
                float top = p.transform.position.y + c.size.y / 2;
                if (c.size.y > 1 || top > 6) continue;
                var h = new GameObject("Indice_" + p.name.Replace("Collider_", "")).AddComponent<ClimbHint>();
                h.transform.SetParent(root, false);
                h.x1 = x1; h.x2 = x2; h.top = top;
                float cx = (x1 + x2) / 2, w = x2 - x1;
                // flèche « ^ » au-dessus du meuble
                var arrow = new GameObject("Flèche").transform;
                arrow.SetParent(h.transform, false);
                arrow.localPosition = new Vector3(cx, top + .6f, -.1f);
                var a1 = KitchenBuilder.Prim(PrimitiveType.Quad, "Branche G", arrow, new Vector3(-.13f, 0, 0), new Vector3(.34f, .07f, 1), mat, false, new Vector3(0, 0, 38));
                var a2 = KitchenBuilder.Prim(PrimitiveType.Quad, "Branche D", arrow, new Vector3(.13f, 0, 0), new Vector3(.34f, .07f, 1), mat, false, new Vector3(0, 0, -38));
                var a3 = KitchenBuilder.Prim(PrimitiveType.Quad, "Branche G2", arrow, new Vector3(-.13f, -.2f, 0), new Vector3(.34f, .07f, 1), mat, false, new Vector3(0, 0, 38));
                var a4 = KitchenBuilder.Prim(PrimitiveType.Quad, "Branche D2", arrow, new Vector3(.13f, -.2f, 0), new Vector3(.34f, .07f, 1), mat, false, new Vector3(0, 0, -38));
                h.arrow = arrow;
                h.arrowParts = new[] { a1, a2, a3, a4 }.Select(o => o.GetComponent<Renderer>()).ToArray();
            }
        }

        static void BuildProtoFloor(Transform parent)
        {
            var path = BathroomDecor2D.ArtDir + "/SDB_SolProto.png";
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti && (ti.wrapMode != TextureWrapMode.Repeat || ti.textureType != TextureImporterType.Default))
            {
                ti.textureType = TextureImporterType.Default; ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true; ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            float x1 = -3, x2 = 25, z1 = -4.4f, z2 = 3.6f;
            var mat = KitchenBuilder.SaveMat("SolProto", CuisineArt.Unlit(new Color(.82f, .82f, .82f)).WithTex(tex, new Vector2((x2 - x1) / 4, (z2 - z1) / 4)));
            KitchenBuilder.Prim(PrimitiveType.Quad, "Sol (comme le prototype)", parent, new Vector3((x1 + x2) / 2, 0, (z1 + z2) / 2),
                new Vector3(x2 - x1, z2 - z1, 1), mat, true, new Vector3(90, 0, 0));
        }

        static void OnBaked()
        {
            Lightmapping.bakeCompleted -= OnBaked;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Salle de bain] Lumières précalculées et scène enregistrée.");
        }

        // visage pâle aux yeux vides et au grand sourire (provisoire, à remplacer par le dessin des créas)
        static Texture2D FaceTexture()
        {
            var p = new CuisineArt.Painter(96, 128, Color.clear, 7);
            var skin = CuisineArt.Hex("#d9d2c4"); var dark = CuisineArt.Hex("#080606");
            for (int k = 0; k < 3; k++) p.Blob(48, 56, 34, 50, skin);
            p.Disc(48, 56, 30, skin, 6);
            p.Disc(35, 46, 9, dark); p.Disc(61, 46, 9, dark);                       // yeux vides
            p.Disc(35, 46, 3, CuisineArt.Hex("#eef0ff")); p.Disc(61, 46, 3, CuisineArt.Hex("#eef0ff"));
            p.Rect(30, 80, 36, 14, dark);                                           // bouche
            for (int i = 0; i < 6; i++) p.Rect(32 + i * 6, 80, 3, 5, CuisineArt.Hex("#e8e2cf"));   // dents
            return p.ToTexture("VisageMiroir", false);
        }
    }
}
