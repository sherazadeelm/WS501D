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
        public enum Kind { Face, Eyes, Glitch, Catch, Intro, Scare }

        // Il attrape le savon : la vidéo du jumpscare faite dans Blender (jumpscare_final.mp4, images 27 à 71), découpée en
        // planches de 3 × 5 images de 640 × 360 (Resources/Screamers/attrape_0-2). Pas de lecteur vidéo : sur la borne, une vidéo
        // partirait en retard. On saute des images si ça rame, pour rester calé sur le son.
        // Il démarre à 2 s de la vidéo (image 49) : dans la poursuite il court déjà, on saute le moment où il attend immobile.
        // Les planches commencent à l'image 27 : on saute donc les CatchFirst premières images. Pas de noir avant : il fonce directement.
        const int CatchCols = 3, CatchRows = 5, CatchFrames = 45;
        const float CatchFps = 24, CatchStartSec = 2f;
        const int CatchFirst = (int)(CatchStartSec * CatchFps) + 1 - 27;
        const float CatchBlack = 0;
        public const float CatchLength = CatchBlack + (CatchFrames - CatchFirst) / CatchFps;
        Texture2D[] catchTex;
        RawImage film;
        int catchCue;

        // Fin du salon : le savon voit le monstre au fond du couloir, le monstre lui court dessus (Blender, build_transition.py,
        // 64 images en planches transition_0-4). Pas de noir au début ni à la fin : c'est un changement de plan, et la dernière
        // image reste affichée jusqu'au chargement de la poursuite (coupe franche).
        const int IntroFrames = 64;
        public const float IntroLength = IntroFrames / CatchFps;
        Texture2D[] introTex;
        // le film en cours (attrape ou transition)
        Texture2D[] filmTex; int filmFrames, filmFirst; float filmBlack, filmT; (int frame, string sfx, float vol)[] filmSounds;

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
        // petits screamers (objet qui tombe, trop de bruit) : deux images du collage, à tour de rôle
        Texture2D[] scareTex; int scareNext;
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

        // la transition du salon est-elle prête (planches chargées dans cette scène) ?
        public static bool HasIntro { get { Warm(); return inst.introTex != null && inst.introTex[0]; } }

        // le film de transition du salon est-il encore à l'écran ? (la poursuite attend sa fin pour démarrer)
        public static bool FilmPlaying => inst && inst.dur > 0 && inst.kind == Kind.Intro;

        public static bool Active => inst && inst.dur > 0 && (inst.kind == Kind.Catch || inst.kind == Kind.Intro || Time.unscaledTime < inst.t0 + inst.dur);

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
            SceneManager.sceneLoaded += (s, m) => { Warm(); inst.LoadFilms(); };
        }

        void Awake()
        {
            faceTex = Resources.Load<Texture2D>("Screamers/scream_face");
            eyesTex = Resources.Load<Texture2D>("Screamers/scream_eyes");
            if (faceTex) faceTex.filterMode = FilterMode.Point;
            if (eyesTex) eyesTex.filterMode = FilterMode.Bilinear;
            scareTex = new[] { Resources.Load<Texture2D>("Screamers/scream_main"), Resources.Load<Texture2D>("Screamers/scream_flou") };
            foreach (var st in scareTex) if (st) st.filterMode = FilterMode.Bilinear;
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
            LoadFilms();
            canvas.enabled = false;

            RenderPipelineManager.beginCameraRendering += BeginCam;
            RenderPipelineManager.endCameraRendering += EndCam;
        }

        // chargées dès l'ouverture de la scène, rien au moment du jumpscare : « il attrape » dans la poursuite,
        // la transition dans le salon (là où le tueur défonce la porte et lance la poursuite)
        void LoadFilms()
        {
            if (catchTex == null && FindFirstObjectByType<ChaseGame>())
            {
                catchTex = new Texture2D[3];
                for (int i = 0; i < 3; i++) catchTex[i] = Resources.Load<Texture2D>("Screamers/attrape_" + i);
            }
            if (introTex == null && FindFirstObjectByType<KitchenDirector>())
            {
                introTex = new Texture2D[5];
                for (int i = 0; i < 5; i++) introTex[i] = Resources.Load<Texture2D>("Screamers/transition_" + i);
            }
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
            if (k == Kind.Intro && introTex != null && introTex[0])
            {
                kind = k; t0 = now; dur = IntroLength; filmT = 0; strength = power; catchCue = 0; lastPlay = now;
                filmTex = introTex; filmFrames = IntroFrames; filmBlack = 0; filmSounds = IntroSounds; filmFirst = 0;
                DontDestroyOnLoad(gameObject);   // reste à l'écran pendant que la poursuite se charge dessous
                Debug.Log("[Salon] il te voit et te court après : transition");
                jumpPos = Vector3.zero; jumpRoll = jumpFov = 0;
                SetFilm(true); canvas.enabled = true; HideScene(true);
                Film(0);   // la première image tout de suite : pas une image du salon en trop
                return;
            }
            if (k == Kind.Intro) k = Kind.Eyes;
            if (k == Kind.Catch && catchTex != null && catchTex[0])
            {
                // il passe avant tout le reste, même si un glitch est en cours
                kind = k; t0 = now; dur = CatchLength; filmT = 0; strength = power; catchCue = 0; lastPlay = now;
                filmTex = catchTex; filmFrames = CatchFrames; filmBlack = CatchBlack; filmSounds = CatchSounds; filmFirst = CatchFirst;
                Debug.Log("[Poursuite] il attrape le savon : animation");
                jumpPos = Vector3.zero; jumpRoll = jumpFov = 0;
                SetFilm(true); canvas.enabled = true; HideScene(true);
                return;
            }
            if (k == Kind.Catch) k = Kind.Eyes;
            if (Active && (kind == Kind.Catch || kind == Kind.Intro)) return;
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
                // « screamer » : un des deux vrais cris (Resources/Bruits/screamer_*), jamais deux fois le même d'affilée
                else { sfx.Play("screamer"); sfx.Play("glitch", k == Kind.Scare ? .6f : .8f); }
            }
            var tex = k == Kind.Face ? faceTex : k == Kind.Eyes ? eyesTex : null;
            if (k == Kind.Scare) { tex = scareTex[scareNext % scareTex.Length]; scareNext++; }
            foreach (var s in slices) s.texture = tex;
            ghostR.texture = ghostC.texture = tex;
            canvas.enabled = true;
            nextJump = 0;
        }

        void Update()
        {
            if (dur < 0) return;
            float now = Time.unscaledTime, p = (now - t0) / dur;
            if (kind == Kind.Catch || kind == Kind.Intro)
            {
                // un blocage (chargement d'une scène) ne compte que pour 0,25 s : le film reprend presque là où il en était.
                // En dessous (la borne tourne vers 11 images/s), le temps réel : pas de ralenti.
                filmT += Mathf.Min(Time.unscaledDeltaTime, .25f);
                if (filmT >= dur) { EndFilm(); return; }
                // après un changement de scène, la nouvelle caméra est cachée à son tour sous le film
                if (Camera.main && Camera.main != hiddenCam) { hiddenCam = null; HideScene(true); }
                Film(filmT); return;
            }
            if (p >= 1) { dur = -1; lastEnd = now; SetFilm(false); canvas.enabled = false; jumpPos = Vector3.zero; jumpRoll = jumpFov = 0; HideScene(false); return; }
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
            else if (kind == Kind.Scare)
            {
                // plein écran (toute la largeur, le haut et le bas débordent un peu), qui avance un peu vers nous.
                // La main : on garde le haut de l'image (la tête) ; le visage flou : centré.
                var st = slices[0].texture; float asp = st ? st.width / (float)st.height : 1.2f;
                float ww = 1920 * Mathf.Lerp(1.02f, 1.12f, p), hh = ww / asp, focus = st && st.name == "scream_main" ? .12f : .5f;
                holder.sizeDelta = new Vector2(ww, hh); holder.anchoredPosition = new Vector2(0, (focus - .5f) * (hh - 1080));
            }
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

        void EndFilm()
        {
            bool intro = kind == Kind.Intro;
            dur = -1; lastEnd = Time.unscaledTime; SetFilm(false); canvas.enabled = false; jumpPos = Vector3.zero; jumpRoll = jumpFov = 0; HideScene(false);
            if (intro && !FindFirstObjectByType<KitchenDirector>()) introTex = null;   // plus besoin des planches après le salon
        }

        void SetFilm(bool on)
        {
            film.enabled = on;
            tint.enabled = snow.enabled = !on;
            holder.gameObject.SetActive(!on);
        }

        // sons calés sur l'image : il apparaît, sa tête se tourne vers nous, il bondit en hurlant, la main se referme, on tombe
        static readonly (int frame, string sfx, float vol)[] CatchSounds =
            { (CatchFirst, "glitch", .5f), (CatchFirst, "screamer", 1), (27, "slam", 1), (28, "screamer", .8f), (41, "thud", 1) };

        // sons de la transition : l'ampoule grésille, sa tête claque vers nous, il hurle et court, il arrive sur nous
        static readonly (int frame, string sfx, float vol)[] IntroSounds =
            { (0, "glitch", .4f), (2, "groan", .7f), (13, "sting", 1), (14, "screamer", .7f), (26, "knock3", .7f), (34, "knock3", .8f), (42, "knock3", .9f), (50, "slam", .8f), (57, "screamer", 1) };

        void Film(float t)
        {
            int f = Mathf.Min(filmFrames - 1, filmFirst + Mathf.FloorToInt((t - filmBlack) * CatchFps));
            if (t < filmBlack) f = -1;
            if (!sfx) sfx = FindFirstObjectByType<ProcSfx>();   // les sons de la nouvelle scène après le chargement
            while (sfx && catchCue < filmSounds.Length && f >= filmSounds[catchCue].frame) { sfx.Play(filmSounds[catchCue].sfx, filmSounds[catchCue].vol); catchCue++; }
            if (f < 0) { film.texture = null; film.color = Color.black; return; }
            int per = CatchCols * CatchRows, j = f % per;
            film.texture = filmTex[f / per]; film.color = Color.white;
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
