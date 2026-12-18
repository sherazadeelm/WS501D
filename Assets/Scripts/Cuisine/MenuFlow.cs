using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Cuisine
{
    // Écrans d'avant partie, par-dessus la première pièce (pas de scène en plus) : menu principal → histoire → comment jouer.
    //  - Titre : l'image du manoir (la même qu'à l'écran de chargement, le nom du jeu est dedans) ; meilleurs scores de la borne ; n'importe quel bouton (action « Start ») continue.
    //    Si personne n'appuie, CuisineGame lance la démo, comme avant (DemoMode) ; un appui pendant la démo arrive à l'histoire.
    //  - Histoire : 6 cartons de cassette (la chose cachée dans le grenier), lus par une voix de radio ; un bouton passe tout.
    //  - Comment jouer : les pictogrammes de la borne ; un bouton lance la partie.
    // Style : celui de l'image du manoir (écran de chargement) : rouge, blanc, gris, noir, et une seule typo à empattements.
    // Rendu logiciel : pas de fond noir plein écran dessiné dans l'interface (il coûterait autant que l'ancienne vignette).
    // L'image du titre passe par la caméra, en 640×360 comme le décor ; pour les cartons la caméra n'affiche simplement plus rien.
    public class MenuFlow : MonoBehaviour
    {
        public enum Screen { Title, Story, HowTo, Done }
        public Screen Current { get; private set; }
        public bool Done => Current == Screen.Done;

        // L'histoire : quelque chose vivait caché dans le grenier depuis des mois, sans que personne le sache.
        // Durée minimale de chaque carton : il dure au moins le temps que la voix (Resources/Voix/histoire_i) lise la phrase.
        static readonly float[] StoryTime = { 2.4f, 3.2f, 3.0f, 3.0f, 2.8f, 3.0f };
        static readonly string[] StoryText =
        {
            "NOV. 26 1998 — 03:12",
            "Depuis des mois, quelque chose\nvivait caché dans le grenier.",
            "La nuit, il descendait.\nPersonne ne l'a jamais vu.",
            "Cette nuit, on l'a surpris.\nIl a tué.",
            "Il est toujours\ndans la maison.",
            "Nettoie le sang.\nSans bruit.",
        };
        const float Guard = .35f;      // un appui trop proche du changement d'écran ne compte pas (double appui)
        const float FadeIn = .7f, FadeOut = .5f;   // fondu doux d'un carton à l'autre
        const float VoiceTail = .25f;              // un temps après la fin de la voix
        const int Rows = 5;            // scores montrés

        static readonly string[] DropArt = { "...#....", "...##...", "..####..", ".######.", ".#o#####", "#o######", "#o######", ".######.", "..####.." };
        static Sprite drop, noise;
        static readonly Color Red = CuisineArt.Hex("#d4322c"), White = CuisineArt.Hex("#f1eeea"), Grey = CuisineArt.Hex("#9a9692");

        CuisineGame game;
        InputAction start;
        TMP_FontAsset font;
        Canvas canvas, hudCanvas;
        Camera cam;
        int camMask;
        GameObject backdrop;           // le fond du titre, seul sur le calque UI : la caméra ne dessine plus la pièce
        const int BackdropLayer = 5;
        RectTransform title, story, howTo;
        TextMeshProUGUI prompt, names, points, go, counter;
        TextMeshProUGUI card;
        int page = -1;
        float since, pageSince;        // temps passé sur l'écran, sur le carton
        bool scoresShown;
        readonly Image[] bands = new Image[4];
        readonly RectTransform[] drops = new RectTransform[3];
        RectTransform scrubGlyph;
        MenuMusic music;
        AudioSource voice;
        AudioClip[] voices;
        float pageTime;                // durée du carton en cours

        public void Init(CuisineGame g, InputActionMap map, bool skipTitle)
        {
            game = g;
            font = TitleFont.Or(g.hud.font);
            start = map.FindAction("Start", true);
            hudCanvas = g.hud.GetComponentInParent<Canvas>().rootCanvas;
            hudCanvas.enabled = false;
            cam = Camera.main; camMask = cam.cullingMask;
            MakeSprites();

            var root = new GameObject("Menu (titre, histoire, comment jouer)");
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var sc = root.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;

            BuildTitle(); BuildStory(); BuildHowTo(); LoadVoices();
            music = MenuMusic.Create(g.sfx);
            Show(skipTitle ? Screen.Story : Screen.Title);
        }

        // à appeler à chaque image tant que le menu est ouvert
        public void Tick()
        {
            if (SceneFader.Busy) return;                         // l'histoire attend que le noir se lève
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);   // pas de saut après un chargement
            since += dt; pageSince += dt;
            bool pressed = since > Guard && start.WasPressedThisFrame();
            switch (Current)
            {
                case Screen.Title:
                    Blink(prompt);
                    if (!scoresShown && Anatidae.ScoresReady) FillScores();   // la borne vient de répondre
                    if (pressed) { game.sfx.Play("click"); Show(Screen.Story); }
                    break;
                case Screen.Story:
                    if (pressed) { Show(Screen.HowTo); break; }
                    if (pageSince >= pageTime) { if (page + 1 < StoryText.Length) ShowPage(page + 1); else { Show(Screen.HowTo); break; } }
                    AnimateStory();
                    break;
                case Screen.HowTo:
                    Blink(go);
                    AnimateHowTo();
                    if (pressed) { game.sfx.Play("click"); Current = Screen.Done; }   // l'écran reste affiché jusqu'au départ (Close)
                    break;
            }
        }

        // la partie (ou la démo) commence : on rend l'écran au jeu
        public void Close()
        {
            Current = Screen.Done;
            if (music) music.FadeOut();
            if (!canvas) return;
            Destroy(canvas.gameObject);
            if (backdrop) Destroy(backdrop);
            cam.cullingMask = camMask;
            if (hudCanvas) hudCanvas.enabled = true;
            if (TryGetComponent(out Doodles d)) d.Show(true);
        }

        void Show(Screen s)
        {
            Current = s; since = 0;
            title.gameObject.SetActive(s == Screen.Title);
            story.gameObject.SetActive(s == Screen.Story);
            howTo.gameObject.SetActive(s == Screen.HowTo);
            backdrop.SetActive(s == Screen.Title);
            cam.cullingMask = s == Screen.Title ? 1 << BackdropLayer : 0;   // fond noir gratuit : la caméra ne dessine plus la pièce
            if (TryGetComponent(out Doodles d)) d.Show(false);
            if (s == Screen.Story) ShowPage(0);
            else if (voice) { voice.Stop(); if (music) music.Duck = 1; }
        }

        static void Blink(TMP_Text t) => t.alpha = Mathf.FloorToInt(Time.unscaledTime / .6f) % 2 == 0 ? 1 : .25f;

        // ---------------- titre ----------------
        void BuildTitle()
        {
            var tex = Resources.Load<Texture2D>("Ui/Manoir");
            var image = PixelArt.Img("Manoir", canvas.transform, Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect), Color.white);
            Stretch(image.rectTransform);
            PixelLook.DrawInScene(image, cam);
            backdrop = image.transform.parent.gameObject;
            // fond sombre des scores, dessiné avec l'image (peu coûteux à cette résolution)
            var shade = PixelArt.Img("Fond des scores", image.transform, null, new Color(0, 0, 0, .62f));
            var sr = shade.rectTransform; sr.anchorMin = new Vector2(.06f, .095f); sr.anchorMax = new Vector2(.36f, .43f); sr.offsetMin = sr.offsetMax = Vector2.zero;
            foreach (var t in backdrop.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = BackdropLayer;

            title = Panel("Titre");
            // dans la bande noire sous l'image
            prompt = Text("Appel", title, new Vector2(0, -500), 56, White, "APPUIE SUR UN BOUTON");

            // en bas à gauche, sur le jardin
            const float X = -557;
            Text("ScoresTitre", title, new Vector2(X, -120), 44, Red, "MEILLEURS SCORES");
            names = Text("Noms", title, new Vector2(X - 120, -290), 42, White, ""); names.alignment = TextAlignmentOptions.Left;
            points = Text("Points", title, new Vector2(X + 90, -290), 42, White, ""); points.alignment = TextAlignmentOptions.Right;
            names.rectTransform.sizeDelta = new Vector2(240, 280); points.rectTransform.sizeDelta = new Vector2(300, 280);
            FillScores();
        }

        void FillScores()
        {
            scoresShown = Anatidae.ScoresReady;
            var list = Anatidae.Highscores;
            var a = new StringBuilder(); var b = new StringBuilder();
            for (int i = 0; i < Rows; i++)
            {
                bool has = i < list.Count;
                string gold = i == 0 && has ? "<color=#d4322c>" : "", end = gold.Length > 0 ? "</color>" : "";
                a.Append(gold).Append(i + 1).Append("  ").Append(has ? list[i].name : "---").Append(end).Append('\n');
                b.Append(gold).Append(has ? OsdKit.Counter(list[i].score) : "--- ---").Append(end).Append('\n');
            }
            // hors de la borne (pas de réponse) : le meilleur score gardé sur cette machine
            int local = PlayerPrefs.GetInt("cuisine-best", 0);
            if (list.Count == 0 && local > 0)
            {
                a.Clear().Append("1  ICI\n"); b.Clear().Append(OsdKit.Counter(local)).Append('\n');
                for (int i = 1; i < Rows; i++) { a.Append(i + 1).Append("  ---\n"); b.Append("--- ---\n"); }
            }
            names.text = a.ToString(); points.text = "<mspace=.56em>" + b;   // chiffres alignés
        }

        // ---------------- histoire ----------------
        void BuildStory()
        {
            story = Panel("Histoire");
            Corner(story, new Vector2(0, 1), Pad.Play + " PLAY");
            counter = Corner(story, new Vector2(0, 0), "");
            Corner(story, new Vector2(1, 0), "PASSER").color = Grey;
            Glyph(story, "b" + Pad.ScrubButton, Vector2.zero, 3, new Vector2(1, 0), new Vector2(-250, 43));
            card = Text("Carton", story, Vector2.zero, 100, White, "");
            for (int i = 0; i < bands.Length; i++)
            {
                var im = PixelArt.Img("Neige", story, noise, new Color(1, 1, 1, .5f));
                im.type = Image.Type.Tiled; im.pixelsPerUnitMultiplier = .25f;
                var r = im.rectTransform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(.5f, 0);
                r.sizeDelta = new Vector2(200, 24);   // plus large que l'écran : la neige peut glisser de côté
                bands[i] = im;
            }
        }

        void ShowPage(int i)
        {
            page = i; pageSince = 0;
            card.fontSize = StoryText[i].Contains("\n") ? 100 : 140;   // les dates en grand
            card.text = StoryText[i];
            card.alpha = 0;
            // la voix de radio lit le carton (la friture du début fait la transition) ; le carton dure au moins le temps de la phrase
            var v = voices != null && i < voices.Length ? voices[i] : null;
            pageTime = Mathf.Max(StoryTime[i], v ? v.length + VoiceTail : 0);
            if (v && voice) { voice.Stop(); voice.clip = v; voice.volume = game.sfx.masterVolume * game.sfx.sfxVolume; voice.Play(); }
        }

        // voix de l'histoire : WAV mono 16 bits (en-tête de 44 octets) rangés en .bytes, comme les bruits
        void LoadVoices()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voices = new AudioClip[StoryText.Length];
            for (int i = 0; i < voices.Length; i++)
            {
                var t = Resources.Load<TextAsset>("Voix/histoire_" + i);
                if (!t) continue;
                var d = t.bytes; int rate = System.BitConverter.ToInt32(d, 24);
                var b = new float[(d.Length - 44) / 2];
                for (int k = 0; k < b.Length; k++) b[k] = System.BitConverter.ToInt16(d, 44 + k * 2) / 32768f;
                voices[i] = AudioClip.Create("Voix " + i, b.Length, 1, rate, false);
                voices[i].SetData(b, 0);
            }
        }

        void AnimateStory()
        {
            // fondu doux : le texte apparaît, glisse à peine vers le haut, puis s'efface avant le carton suivant
            float fin = Mathf.SmoothStep(0, 1, pageSince / FadeIn);
            float fout = Mathf.SmoothStep(0, 1, (pageTime - pageSince) / FadeOut);
            card.alpha = Mathf.Min(fin, fout);
            card.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-14, 0, fin) + Mathf.Lerp(10, 0, fout));
            if (music) music.Duck = voice && voice.isPlaying ? .45f : 1;
            // une fine ligne de neige en bas, qui ondule doucement
            for (int i = 0; i < bands.Length; i++)
            {
                bands[i].enabled = i == 0;
                if (i != 0) continue;
                bands[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(since * 1.3f) * 60, 118 + Mathf.PingPong(since * 14, 10));
                bands[i].rectTransform.sizeDelta = new Vector2(200, 8);
            }
            counter.text = "SP 0:00:" + Mathf.FloorToInt(since).ToString("00");
        }

        // ---------------- comment jouer ----------------
        void BuildHowTo()
        {
            howTo = Panel("CommentJouer");
            Corner(howTo, new Vector2(0, 1), "<sprite name=\"box_on\"><sprite name=\"box_on\"> PAUSE");
            Text("Titre", howTo, new Vector2(0, 330), 110, Red, "COMMENT JOUER").rectTransform.localScale = new Vector3(1, 1.35f, 1);

            const float X = 580;
            // bouger / sauter : les deux gestes du stick, côte à côte
            Glyph(howTo, "st_lr", new Vector2(-X - 130, 90), 9); Glyph(howTo, "st_up", new Vector2(-X + 150, 90), 9);
            Text("Bouger", howTo, new Vector2(-X - 130, -90), 60, White, "BOUGER"); Text("Sauter", howTo, new Vector2(-X + 130, -90), 60, White, "SAUTER");
            // frotter en rythme : les gouttes arrivent sur le trait, le bouton s'enfonce quand il faut appuyer
            scrubGlyph = Glyph(howTo, "b" + Pad.ScrubButton, new Vector2(0, 90), 12);
            Text("Frotter", howTo, new Vector2(0, -90), 60, White, "FROTTER EN RYTHME");
            // pouvoir : la bulle qui étouffe le bruit
            Glyph(howTo, "b" + Pad.PowerButton, new Vector2(X, 90), 12);
            Text("Pouvoir", howTo, new Vector2(X, -90), 60, White, "POUVOIR");
            Text("PouvoirAide", howTo, new Vector2(X, -190), 44, Grey, "ÉTOUFFE LE BRUIT");

            // la petite piste du jeu, en modèle réduit
            var track = new GameObject("Piste", typeof(RectTransform)).GetComponent<RectTransform>();
            track.SetParent(howTo, false); track.anchoredPosition = new Vector2(0, -190); track.sizeDelta = new Vector2(TrackW, 64);
            foreach (float y in new[] { 0f, 60f })
            {
                var e = PixelArt.Img("Bord", track, null, new Color(1, 1, 1, .35f));
                e.rectTransform.anchoredPosition = new Vector2(0, -y); e.rectTransform.sizeDelta = new Vector2(TrackW, 4);
            }
            var line = PixelArt.Img("Trait", track, null, White);
            line.rectTransform.anchoredPosition = new Vector2(LineX, 12); line.rectTransform.sizeDelta = new Vector2(4, 88);
            for (int i = 0; i < drops.Length; i++) drops[i] = PixelArt.Img("Goutte", track, drop, Color.white).rectTransform;

            go = Text("Partir", howTo, new Vector2(0, -390), 60, White, "APPUIE SUR UN BOUTON");
        }

        const float TrackW = 440, LineX = 48, BeatX = 130, BeatSec = 60f / 64f;   // au tempo de la salle de bain

        void AnimateHowTo()
        {
            float b = since / BeatSec, f = b - Mathf.Floor(b);
            for (int i = 0; i < drops.Length; i++)
            {
                float x = LineX + (i + 1 - f) * BeatX - 18;
                drops[i].anchoredPosition = new Vector2(Mathf.Round(x / 4) * 4, -14);
            }
            // une goutte touche le trait au début de chaque temps
            scrubGlyph.anchoredPosition = new Vector2(0, f < .22f ? 78 : 90);
            scrubGlyph.localScale = Vector3.one * (f < .22f ? .95f : 1);
        }

        // ---------------- outils ----------------
        static void MakeSprites()
        {
            if (!drop) drop = PixelArt.ArtShadow("goutte-menu", DropArt, PixelArt.Pal(('#', "#f1eeea"), ('o', "#ffffff")));
            if (noise) return;
            var p = new PixelArt.Painter(128, 8);
            var r = new System.Random(1998);
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 128; x++)
                    if (r.NextDouble() < .4) { float v = .45f + .5f * (float)r.NextDouble(); p.Px(x, y, new Color(v, v, v, 1)); }
            noise = p.ToSprite("neige-menu", true);
        }

        RectTransform Panel(string name)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(canvas.transform, false);
            Stretch(r);
            return r;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        TextMeshProUGUI Text(string name, RectTransform parent, Vector2 pos, float size, Color c, string text)
        {
            var o = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = pos; r.sizeDelta = new Vector2(1800, size * 1.3f);
            var t = o.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.text = text;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; t.characterSpacing = 0;
            return t;
        }

        // petit texte dans un coin de l'écran, aux marges de l'affichage du jeu
        TextMeshProUGUI Corner(RectTransform parent, Vector2 corner, string text)
        {
            var t = Text("Coin", parent, Vector2.zero, 40, White, text);
            var r = t.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = corner;
            r.sizeDelta = new Vector2(900, 50);
            r.anchoredPosition = new Vector2(corner.x < .5f ? 61 : -61, corner.y < .5f ? 43 : -43);
            t.alignment = corner.x < .5f ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
            ShadowText.Add(t);
            return t;
        }

        // un pictogramme de la borne (ceux de Pad), en image : un pixel du dessin = « scale » pixels de l'écran
        static RectTransform Glyph(RectTransform parent, string sprite, Vector2 pos, int scale, Vector2? corner = null, Vector2? cornerPos = null)
        {
            var asset = Resources.Load<TMP_SpriteAsset>("Ui/BoutonsBorne");
            var pads = (Texture2D)asset.spriteSheet;
            var g = asset.spriteCharacterTable[asset.GetSpriteIndexFromName(sprite)].glyph.glyphRect;
            var im = PixelArt.Img("Picto " + sprite, parent, Sprite.Create(pads, new Rect(g.x, g.y, g.width, g.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect), Color.white);
            var r = im.rectTransform;
            r.anchorMin = r.anchorMax = corner ?? new Vector2(.5f, .5f);
            r.pivot = corner ?? new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(g.width, g.height) / 3 * scale;   // la planche est dessinée à 3 pixels par pixel
            r.anchoredPosition = cornerPos ?? pos;
            return r;
        }
    }
}
