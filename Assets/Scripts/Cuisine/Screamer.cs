using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cuisine
{
    // Screamers : le tueur surgit en plein écran et l'image « glitche » (tranches décalées, couleurs séparées,
    // neige, coupures), pendant que la caméra saute (tremblement, roulis, champ de vision).
    // Glitch seul : la même casse d'image, sans visage, pour les petites frayeurs.
    // Créé à la demande, un par scène : Screamer.Play(Screamer.Kind.Face).
    public class Screamer : MonoBehaviour
    {
        public enum Kind { Face, Eyes, Glitch, Catch }

        // Il attrape le savon : la vidéo du jumpscare faite dans Blender (jumpscare_final.mp4, images 27 à 71), découpée en
        // planches de 3 × 5 images de 640 × 360 (Resources/Screamers/attrape_0-2). Pas de lecteur vidéo : sur la borne, une vidéo
        // partirait en retard. On saute des images si ça rame, pour rester calé sur le son.
        const int CatchCols = 3, CatchRows = 5, CatchFrames = 45;
        const float CatchFps = 24, CatchBlack = .3f;
        public const float CatchLength = CatchBlack + CatchFrames / CatchFps;
        Texture2D[] catchTex;
        RawImage film;
        int catchCue;

        static Screamer inst;
        const int Slices = 12;
        // Sur la borne (rendu logiciel, peu d'images par seconde), des glitchs enchaînés donnaient une image
        // cassée pendant plusieurs secondes : un glitch dure au plus MaxGlitch, même prolongé par un autre,
        // et il faut GlitchRest secondes de calme avant le suivant.
        const float MaxGlitch = .7f, GlitchRest = .6f;

        Canvas canvas;
        RectTransform holder;
        readonly RawImage[] slices = new RawImage[Slices];
        RawImage ghostR, ghostC, snow, tint;
        Texture2D faceTex, eyesTex, snowTex;
        Color32[] snowPx;
        ProcSfx sfx;

        Kind kind;
        float t0, dur = -1, strength, nextSnow, nextJump, lastPlay = -10, lastEnd = -10;
        float[] sliceOff = new float[Slices];
        bool[] sliceCut = new bool[Slices];
        bool hidden;

        // caméra : décalée juste pour le rendu, remise en place après (les scripts de caméra n'en voient rien)
        Camera cam;
        Vector3 camPos; Quaternion camRot; float camFov; bool camMoved;
        Vector3 jumpPos; float jumpRoll, jumpFov;

        public static bool Active => inst && inst.dur > 0 && Time.unscaledTime < inst.t0 + inst.dur;

        public static void Play(Kind k, float duration = .8f, float power = 1f)
        {
            Warm();
            inst.Run(k, duration, power);
        }

        // Créé dès le chargement de chaque scène : les images du tueur sont chargées à ce moment-là,
        // et pas au premier jumpscare (sur la borne, ce chargement figeait le jeu en plein effet).
        public static void Warm()
        {
            if (!inst) inst = new GameObject("Screamer").AddComponent<Screamer>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookScenes()
        {
            Warm();
            SceneManager.sceneLoaded += (s, m) => Warm();
        }

        void Awake()
        {
            faceTex = Resources.Load<Texture2D>("Screamers/scream_face");
            eyesTex = Resources.Load<Texture2D>("Screamers/scream_eyes");
            if (faceTex) faceTex.filterMode = FilterMode.Point;
            if (eyesTex) eyesTex.filterMode = FilterMode.Bilinear;
            snowTex = new Texture2D(80, 45, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            snowPx = new Color32[80 * 45];

            var go = new GameObject("Screamer (écran)");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;   // au-dessus du HUD, sous le fondu entre les pièces
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;

            tint = Img("Fond", go.transform, true);
            snow = Img("Neige", go.transform, true);   // derrière le visage : la neige ne le délave pas
            snow.texture = snowTex;
            holder = new GameObject("Image").AddComponent<RectTransform>();
            holder.SetParent(go.transform, false);
            holder.anchorMin = holder.anchorMax = new Vector2(.5f, .5f);
            ghostR = Img("Fantôme rouge", holder, true);
            ghostC = Img("Fantôme cyan", holder, true);
            for (int i = 0; i < Slices; i++)
            {
                var r = Img("Tranche " + i, holder, false);
                r.rectTransform.anchorMin = new Vector2(0, i / (float)Slices);
                r.rectTransform.anchorMax = new Vector2(1, (i + 1) / (float)Slices);
                r.uvRect = new Rect(0, i / (float)Slices, 1, 1f / Slices);
                slices[i] = r;
            }
            film = Img("Film (il attrape le savon)", go.transform, true);
            film.enabled = false;
            // chargées seulement dans la poursuite, dès l'ouverture de la scène : rien à charger au moment du jumpscare
            if (FindFirstObjectByType<ChaseGame>())
            {
                catchTex = new Texture2D[3];
                for (int i = 0; i < 3; i++) catchTex[i] = Resources.Load<Texture2D>("Screamers/attrape_" + i);
            }
            canvas.enabled = false;

            RenderPipelineManager.beginCameraRendering += BeginCam;
            RenderPipelineManager.endCameraRendering += EndCam;
        }

        void OnDestroy()
        {
            HideScene(false);
            RenderPipelineManager.beginCameraRendering -= BeginCam;
            RenderPipelineManager.endCameraRendering -= EndCam;
            if (snowTex) Destroy(snowTex);   // recréée à chaque scène
            if (inst == this) inst = null;
        }

        static RawImage Img(string name, Transform parent, bool full)
        {
            var r = new GameObject(name).AddComponent<RawImage>();
            r.transform.SetParent(parent, false);
            r.raycastTarget = false;
            var rt = r.rectTransform;
            if (full) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; }
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return r;
        }

        void Run(Kind k, float duration, float power)
        {
            // pas deux screamers collés : le second devient un simple glitch
            // pour l'instant, seulement les yeux (le visage est mis de côté)
            if (k == Kind.Face) k = Kind.Eyes;
            float now = Time.unscaledTime;
            if (!sfx) sfx = FindFirstObjectByType<ProcSfx>();
            if (k == Kind.Catch && catchTex != null && catchTex[0])
            {
                // il passe avant tout le reste, même si un glitch est en cours
                kind = k; t0 = now; dur = CatchLength; strength = power; catchCue = 0; lastPlay = now;
                Debug.Log("[Poursuite] il attrape le savon : animation");
                jumpPos = Vector3.zero; jumpRoll = jumpFov = 0;
                SetFilm(true); canvas.enabled = true; HideScene(true);
                return;
            }
            if (k == Kind.Catch) k = Kind.Eyes;
            if (Active && kind == Kind.Catch) return;
            if (k != Kind.Glitch && now - lastPlay < 2.5f) k = Kind.Glitch;
            if (k == Kind.Glitch)
            {
                if (Active)
                {
                    if (kind != Kind.Glitch) return;   // un jumpscare est en cours : il suffit
                    // déjà un glitch : on le prolonge un peu sans le relancer, jamais au-delà de MaxGlitch
                    dur = Mathf.Min(Mathf.Max(t0 + dur, now + duration), t0 + MaxGlitch) - t0;
                    strength = Mathf.Max(strength, power);
                    return;
                }
                if (now - lastEnd < GlitchRest) return;   // trop tôt après le précédent
                duration = Mathf.Min(duration, MaxGlitch);
            }
            kind = k; t0 = now; dur = duration; strength = power;
            if (k != Kind.Glitch) lastPlay = t0;
            if (!sfx) sfx = FindFirstObjectByType<ProcSfx>();
            if (sfx)
            {
                if (k == Kind.Glitch) sfx.Play("glitch", .5f + .5f * Mathf.Clamp01(power));
                else { sfx.Play("screamer"); sfx.Play("glitch", .8f); }
            }
            var tex = k == Kind.Face ? faceTex : k == Kind.Eyes ? eyesTex : null;
            foreach (var s in slices) s.texture = tex;
            ghostR.texture = ghostC.texture = tex;
            canvas.enabled = true;
            nextJump = 0;
        }

        void Update()
        {
            if (dur < 0) return;
            float now = Time.unscaledTime, p = (now - t0) / dur;
            if (p >= 1) { dur = -1; lastEnd = now; SetFilm(false); canvas.enabled = false; jumpPos = Vector3.zero; jumpRoll = jumpFov = 0; HideScene(false); return; }
            if (kind == Kind.Catch) { Film(now - t0); return; }
            bool img = kind != Kind.Glitch;
            // pendant le fond noir du jumpscare, la 3D est entièrement cachée : on ne la dessine plus,
            // ce qui rend des images à la borne au moment où l'effet en demande le plus
            HideScene(img && p >= .12f);
            float k = strength;
            // force du glitch : fort au début, retombe, puis se ranime à la fin
            float g = img ? Mathf.Lerp(1, .35f, Mathf.Clamp01(p * 2.5f)) + (p > .8f ? (p - .8f) * 4 : 0) : (1 - p) * .8f + .2f;
            g *= k;

            // neige animée
            if (now >= nextSnow)
            {
                nextSnow = now + .08f;
                for (int i = 0; i < snowPx.Length; i++) { byte v = (byte)Random.Range(0, 256); snowPx[i] = new Color32(v, v, v, 255); }
                // bandes de « tracking » VHS
                int band = Random.Range(0, 45), bh = Random.Range(1, 4);
                for (int y = band; y < Mathf.Min(45, band + bh); y++) for (int x = 0; x < 80; x++) snowPx[y * 80 + x] = new Color32(255, 255, 255, 255);
                snowTex.SetPixels32(snowPx); snowTex.Apply(false);
                snow.uvRect = new Rect(Random.value, Random.value, 1, 1);
            }
            bool pre = img && p < .07f;   // juste avant l'image : de la neige pure
            snow.color = new Color(1, 1, 1, pre ? .85f : img ? .05f + .12f * g : .04f + .08f * g);

            // fond : noir derrière le visage, flash rouge ou blanc au premier instant
            tint.texture = null;
            if (img) tint.color = p < .05f ? new Color(1, 1, 1, .9f) : p < .12f ? new Color(.8f, 0, .05f, .85f) : new Color(0, 0, 0, 1);
            else tint.color = Random.value < .25f * g ? new Color(Random.value < .5f ? .7f : 0, 0, Random.value < .3f ? .2f : 0, .25f * g) : Color.clear;

            // l'image : le tueur fonce vers l'écran, avec des trous (images sautées)
            if (Random.value < .12f) hidden = !hidden; else if (hidden && Random.value < .5f) hidden = false;
            bool show = img && !pre && !(hidden && p > .15f);
            float zoom = kind == Kind.Face ? Mathf.Lerp(.62f, 1.1f, 1 - Mathf.Pow(1 - p, 3)) : Mathf.Lerp(1.05f, 1.25f, p);
            if (kind == Kind.Face) { holder.sizeDelta = new Vector2(1920, 1920) * zoom; holder.anchoredPosition = new Vector2(0, -276 * zoom); }
            else { holder.sizeDelta = new Vector2(1920, 1920 / 3.9f) * zoom * .95f; holder.anchoredPosition = Vector2.zero; }

            // tranches décalées et coupées, changées par à-coups
            if (Random.value < (img ? .45f : .25f))
                for (int i = 0; i < Slices; i++)
                {
                    sliceOff[i] = Random.value < (img ? .35f : .15f) ? (Random.value - .5f) * (img ? 140 : 60) * g : 0;
                    sliceCut[i] = img && Random.value < .06f * g;
                }
            for (int i = 0; i < Slices; i++)
            {
                var s = slices[i];
                s.enabled = img ? show : sliceCut[i] || sliceOff[i] != 0;
                if (img)
                {
                    s.rectTransform.anchoredPosition = new Vector2(sliceOff[i], 0);
                    s.color = sliceCut[i] ? new Color(.1f, 0, 0, 1) : Color.white;
                }
                else
                {
                    // glitch sans image : bandes noires ou colorées qui déchirent l'écran
                    s.texture = sliceCut[i] ? null : snowTex;
                    s.rectTransform.anchoredPosition = new Vector2(sliceOff[i], 0);
                    s.color = sliceCut[i] ? new Color(0, 0, 0, .85f) : new Color(Random.value < .5f ? 1 : .3f, .2f, Random.value < .5f ? 1 : .4f, .08f * g);
                }
            }
            // couleurs séparées
            ghostR.enabled = ghostC.enabled = show;
            float sp = 14 + 46 * g;
            ghostR.rectTransform.anchoredPosition = new Vector2(sp, Random.Range(-4f, 4f) * g);
            ghostC.rectTransform.anchoredPosition = new Vector2(-sp, Random.Range(-4f, 4f) * g);
            ghostR.color = new Color(1, 0, 0, .55f);
            ghostC.color = new Color(0, 1, 1, .4f);

            // la caméra saute
            if (now >= nextJump)
            {
                nextJump = now + Random.Range(.03f, .09f);
                // glitch seul : juste un léger tremblement ; screamer : la caméra saute franchement
                float a = (img ? 1f : .25f) * g;
                jumpPos = new Vector3(Random.Range(-.2f, .2f), Random.Range(-.15f, .15f), img ? Random.Range(-.25f, .25f) : 0) * a;
                jumpRoll = img ? Random.Range(-5f, 5f) * a : 0;
                jumpFov = img ? Random.Range(-8f, 5f) * a : 0;
            }
        }

        void SetFilm(bool on)
        {
            film.enabled = on;
            tint.enabled = snow.enabled = !on;
            holder.gameObject.SetActive(!on);
        }

        // sons calés sur l'image : il apparaît, sa tête se tourne vers nous, il bondit en hurlant, la main se referme, on tombe
        static readonly (int frame, string sfx, float vol)[] CatchSounds =
            { (0, "glitch", .5f), (1, "groan", .8f), (8, "knock3", .6f), (14, "screamer", 1), (27, "slam", 1), (28, "screamer", 1), (41, "thud", 1) };

        void Film(float t)
        {
            int f = Mathf.Min(CatchFrames - 1, Mathf.FloorToInt((t - CatchBlack) * CatchFps));
            while (sfx && catchCue < CatchSounds.Length && f >= CatchSounds[catchCue].frame) { sfx.Play(CatchSounds[catchCue].sfx, CatchSounds[catchCue].vol); catchCue++; }
            if (f < 0) { film.texture = null; film.color = Color.black; return; }
            int per = CatchCols * CatchRows, j = f % per;
            film.texture = catchTex[f / per]; film.color = Color.white;
            film.uvRect = new Rect((j % CatchCols) / (float)CatchCols, 1 - (j / CatchCols + 1) / (float)CatchRows, 1f / CatchCols, 1f / CatchRows);
        }

        Camera hiddenCam; int hiddenMask;

        void HideScene(bool hide)
        {
            if (hide && !hiddenCam)
            {
                var c = Camera.main;
                if (!c) return;
                hiddenCam = c; hiddenMask = c.cullingMask; c.cullingMask = 0;
            }
            else if (!hide && hiddenCam)
            {
                hiddenCam.cullingMask = hiddenMask; hiddenCam = null;
            }
        }

        void BeginCam(ScriptableRenderContext ctx, Camera c)
        {
            if (dur < 0 || c.cameraType != CameraType.Game) return;
            cam = c; camPos = c.transform.position; camRot = c.transform.rotation; camFov = c.fieldOfView;
            c.transform.position = camPos + c.transform.rotation * jumpPos;
            c.transform.rotation = camRot * Quaternion.Euler(0, 0, jumpRoll);
            c.fieldOfView = Mathf.Clamp(camFov + jumpFov, 20, 120);
            camMoved = true;
        }

        void EndCam(ScriptableRenderContext ctx, Camera c)
        {
            if (!camMoved || c != cam) return;
            c.transform.position = camPos; c.transform.rotation = camRot; c.fieldOfView = camFov;
            camMoved = false;
        }
    }
}
