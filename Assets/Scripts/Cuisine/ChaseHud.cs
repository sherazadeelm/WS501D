using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // Interface de la poursuite, construite au lancement (rien à régler dans la scène) :
    // pièce et distance, score, vies, jauge d'eau, partition de la série de taches qui arrive,
    // gros textes, messages, éclairs, et l'écran de fin. Même style que l'interface de la maison (CuisineHud).
    public class ChaseHud : MonoBehaviour
    {
        [Header("Ressources (données par le constructeur de scène)")]
        public TMP_FontAsset font;
        public Sprite circle, vignetteSprite, gaugeWater;
        public string osdDate = "NOV. 26 1998  04:01 AM";   // après la salle de bain (3 h 12) et la cuisine (3 h 47)

        [HideInInspector] public ChaseGame game;

        VhsText roomName, roomInfo, score, combo, pop, bigText, bannerTitle, bannerSub, hint, osdDateText;
        VhsText endTitle, endSub, endScore, endLeft, endRight, endCta;
        Image vignette, flash, gWater;
        readonly List<Image> lives = new List<Image>();
        CanvasGroup endGroup;

        // partition de la série
        RectTransform runPanel, track, head;
        Image headLine; TextMeshProUGUI headTri;
        Image[] waterCells;
        TextMeshProUGUI runStatus, runTitle;
        readonly List<Image> noteImgs = new List<Image>();
        ChaseGame.Run shownRun;

        float popT = 9, bigT = 9, flashA, bannerUntil, endShowAt = -1;
        Vector2 popBase;
        Color flashCol;

        const float TrackW = 760, TrackH = 46;
        static readonly Color Gold = OsdKit.Gold, Blue = OsdKit.Cyan, Red = OsdKit.Red, Idle = OsdKit.NoteIdle;

        public bool EndVisible => endGroup && endGroup.alpha > .99f;

        public void Build(ChaseGame g)
        {
            game = g;
            var canvas = gameObject.GetComponent<Canvas>();
            if (!canvas)
            {
                canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
                var sc = gameObject.AddComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
                gameObject.AddComponent<GraphicRaycaster>();
            }
            var root = (RectTransform)transform;
            Color osd = CuisineArt.Hex("#f4f1e8"), muted = CuisineArt.Hex("#cfcab8");

            vignette = Img("Vignette", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, vignetteSprite, Color.clear);
            PixelLook.DrawInScene(vignette, Camera.main);   // plein écran en 1080p, elle coûterait trop cher

            roomName = Txt("NomPiece", root, new Vector2(0, 1), new Vector2(61, -60), new Vector2(900, 64), 60, CuisineArt.Hex("#ff5a5a"), TextAlignmentOptions.TopLeft, Night.Level > 0 ? "POURSUITE · " + Night.Label : "POURSUITE");
            roomInfo = Txt("Distance", root, new Vector2(0, 1), new Vector2(61, -117), new Vector2(1100, 40), 33, muted, TextAlignmentOptions.TopLeft, "");
            score = Txt("Score", root, new Vector2(1, 1), new Vector2(-61, -43), new Vector2(700, 64), 60, osd, TextAlignmentOptions.TopRight, "0");
            combo = Txt("Combo", root, new Vector2(1, 1), new Vector2(-61, -100), new Vector2(900, 40), 33, muted, TextAlignmentOptions.TopRight, "");
            osdDateText = Txt("OsdDate", root, new Vector2(1, 0), new Vector2(-61, 49), new Vector2(700, 50), 40, osd, TextAlignmentOptions.BottomRight, Night.Date(osdDate), new Vector2(1, 0));

            // vies (trois savons) et eau, en bas à gauche
            var lv = Rect("Vies", root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(61, 96), new Vector2(300, 46));
            Txt("Libelle", lv, new Vector2(0, .5f), Vector2.zero, new Vector2(120, 40), 31, muted, TextAlignmentOptions.Left, "VIES", new Vector2(0, .5f));
            for (int i = 0; i < 3; i++) lives.Add(Img("Vie" + i, lv, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(110 + i * 52, 0), new Vector2(40, 28), circle, CuisineArt.Hex("#f29ab4")));
            var wr = Rect("Eau", root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(61, 52), new Vector2(460, 34));
            Txt("Libelle", wr, new Vector2(0, .5f), Vector2.zero, new Vector2(110, 34), 31, CuisineArt.Hex("#7cc8ff"), TextAlignmentOptions.Left, "EAU", new Vector2(0, .5f));
            waterCells = OsdKit.Segments(wr, 118, 24);   // même jauge en segments que dans la maison

            hint = Txt("Indication", root, new Vector2(.5f, 1), new Vector2(0, -400), new Vector2(1700, 60), 40, Gold, TextAlignmentOptions.Top, "");
            bigText = Txt("GrosTexte", root, new Vector2(.5f, 1), new Vector2(0, -367), new Vector2(1900, 170), 154, Color.white, TextAlignmentOptions.Top, "");
            bannerTitle = Txt("BanniereTitre", root, new Vector2(.5f, 1), new Vector2(0, -238), new Vector2(1900, 130), 120, Color.white, TextAlignmentOptions.Top, "");
            bannerSub = Txt("BanniereSous", root, new Vector2(.5f, 1), new Vector2(0, -372), new Vector2(1700, 100), 40, CuisineArt.Hex("#e4dfcf"), TextAlignmentOptions.Top, "");
            pop = Txt("Pop", root, new Vector2(.5f, .5f), new Vector2(0, -22), new Vector2(1600, 90), 75, Color.white, TextAlignmentOptions.Center, "", new Vector2(.5f, .5f));
            popBase = pop.Rect.anchoredPosition;
            pop.Alpha = 0; bigText.Alpha = 0; bannerTitle.Alpha = 0; bannerSub.Alpha = 0;

            // partition de la série de taches (comme dans la maison)
            runPanel = Rect("Partition", root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 182), new Vector2(TrackW, 100));
            runStatus = Tmp("Etat", runPanel, 40, TextAlignmentOptions.BottomLeft, new Vector2(0, 1), new Vector2(0, 0), new Vector2(520, 50));
            runTitle = Tmp("Serie", runPanel, 26, TextAlignmentOptions.BottomRight, new Vector2(1, 1), new Vector2(0, 0), new Vector2(460, 40));
            runTitle.color = muted;
            track = Rect("Piste", runPanel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, TrackH));
            OsdKit.TapeTrack(track);
            head = OsdKit.Head(track, font, out headLine, out headTri);
            ShadowText.Add(runStatus); ShadowText.Add(runTitle, 2f);
            runPanel.gameObject.SetActive(false);

            flash = Img("Eclair", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, Color.clear);

            // écran de fin
            var end = Rect("Fin", root, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            endGroup = end.gameObject.AddComponent<CanvasGroup>();
            Img("Fond", end, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, vignetteSprite, new Color(0, 0, 0, .95f));
            Img("Assombrir", end, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, .78f));
            endTitle = Txt("Titre", end, new Vector2(.5f, .5f), new Vector2(0, 330), new Vector2(1800, 120), 110, CuisineArt.Hex("#e3202c"), TextAlignmentOptions.Center, "", new Vector2(.5f, .5f));
            endSub = Txt("SousTitre", end, new Vector2(.5f, .5f), new Vector2(0, 245), new Vector2(1600, 50), 36, muted, TextAlignmentOptions.Center, "", new Vector2(.5f, .5f));
            endScore = Txt("Score", end, new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(1000, 110), 100, Color.white, TextAlignmentOptions.Center, "0", new Vector2(.5f, .5f));
            endLeft = Txt("Libelles", end, new Vector2(.5f, .5f), new Vector2(-20, 70), new Vector2(560, 300), 36, osd, TextAlignmentOptions.TopRight, "", new Vector2(1, 1));
            endRight = Txt("Valeurs", end, new Vector2(.5f, .5f), new Vector2(20, 70), new Vector2(400, 300), 36, Gold, TextAlignmentOptions.TopLeft, "", new Vector2(0, 1));
            againBtn = Img("Rejouer", end, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -280), new Vector2(260, 70), null, CuisineArt.Hex("#e3202c"));
            againLabel = Txt("Texte", againBtn.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 70), 44, Color.white, TextAlignmentOptions.Center, "REJOUER", new Vector2(.5f, .5f));
            endCta = Txt("Appuie", end, new Vector2(.5f, .5f), new Vector2(0, -370), new Vector2(1000, 50), 36, OsdKit.White, TextAlignmentOptions.Center, "APPUIE SUR " + Pad.Scrub, new Vector2(.5f, .5f));
            Txt("Stop", end, new Vector2(0, 1), new Vector2(61, -40), new Vector2(600, 50), 34, OsdKit.White, TextAlignmentOptions.TopLeft, Pad.Box(true) + " STOP");
            foreach (var v in new[] { bannerTitle, bigText, endTitle }) TitleFont.Use(v);   // gros titres : la typo du titre du jeu
            // affichage du caméscope : ombre noire nette sur tout sauf les titres
            foreach (var v in GetComponentsInChildren<VhsText>(true)) if (v != bannerTitle && v != bigText && v != endTitle) v.Osd();
            roomInfo.Color = OsdKit.White; combo.Color = OsdKit.Gold;
            score.Size = 76; score.Rect.sizeDelta = new Vector2(700, 80); score.main.characterSpacing = score.red.characterSpacing = 6;
            endScore.Size = 110; endScore.main.characterSpacing = endScore.red.characterSpacing = 8;
            endSub.Color = OsdKit.Grey; endLeft.Color = OsdKit.Grey; endRight.Color = OsdKit.White;
            pop.Size = 50; pop.Rect.sizeDelta = new Vector2(1000, 70);
            OsdKit.VcrButton(againBtn, againLabel, "REJOUER");
            endGroup.alpha = 0; end.gameObject.SetActive(false);
        }

        // ---------------- messages ----------------
        public void Pop(string text, string col) { pop.Text = text; pop.Color = CuisineArt.Hex(col); popT = 0; }
        public void BigText(string text, string col) { if (Time.time < bannerUntil) return; bigText.Text = text; bigText.Color = CuisineArt.Hex(col); bigT = 0; }
        public void Banner(string title, string sub, float sec, string col = "#ffffff")
        {
            bannerTitle.Text = title; bannerTitle.Color = CuisineArt.Hex(col); bannerSub.Text = sub; bannerUntil = Time.time + sec;
        }
        public void Flash(float a, string col) { flashCol = CuisineArt.Hex(col); flashA = a; }

        Image againBtn;
        VhsText againLabel;

        // « REJOUER » ou « NUIT SUIVANTE » (le bouton s'élargit pour le texte)
        public void SetAgainLabel(string text)
        {
            if (againLabel != null && againBtn != null) OsdKit.VcrButton(againBtn, againLabel, text);
        }

        public void ShowEnd(string title, string sub, string col, int pts, List<(string, string)> rows, float delay)
        {
            endTitle.Text = title; endTitle.Color = CuisineArt.Hex(col); endSub.Text = sub;
            endScore.Text = OsdKit.Counter(pts);
            endLeft.Text = string.Join("\n", rows.Select(r => r.Item1));
            endRight.Text = string.Join("\n", rows.Select(r => r.Item2));
            endShowAt = Time.time + delay;
            runPanel.gameObject.SetActive(false);
        }

        // ---------------- chaque image ----------------
        void LateUpdate()
        {
            if (game == null) return;
            var g = game; float dt = Time.deltaTime; double t = g.clock.Now;
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

            roomInfo.Text = $"DISTANCE {Mathf.RoundToInt(g.dist)} M · SORTIE {Mathf.Max(0, Mathf.RoundToInt(g.ExitDistance - g.dist))} M";
            score.Text = OsdKit.Counter(g.score);
            combo.Text = g.combo >= 2 ? $"COMBO ×{g.combo}" : "";
            for (int i = 0; i < lives.Count; i++) lives[i].color = i < g.lives ? CuisineArt.Hex("#f29ab4") : new Color(1, 1, 1, .1f);
            bool dry = g.water < 15, blink = dry && Mathf.FloorToInt(Time.time * 3) % 2 == 0;
            OsdKit.Fill(waterCells, g.water / 100f, i => blink ? OsdKit.Orange : OsdKit.Cyan);
            hint.Text = g.phase == ChaseGame.Phase.Run && Time.time >= bannerUntil && bigT >= 1.1f ? g.Hint(t) : "";   // un seul message à la fois

            Partition(t);

            popT += dt;
            float pk = Mathf.Clamp01(popT / .7f);
            pop.Alpha = popT < .7f ? 1 - pk : 0;
            pop.Rect.anchoredPosition = popBase + new Vector2(0, Mathf.Lerp(-.3f, -1.4f, pk) * -80);
            float psc = Mathf.Lerp(1.15f, 1, pk); pop.Rect.localScale = new Vector3(psc, psc, 1);

            bigT += dt;
            float bk = bigT / 1.1f;
            if (bk < 1)
            {
                float sc = bk < .2f ? Mathf.Lerp(2.2f, 1, bk / .2f) : bk < .75f ? Mathf.Lerp(1, 1.05f, (bk - .2f) / .55f) : Mathf.Lerp(1.05f, 1.3f, (bk - .75f) / .25f);
                bigText.Rect.localScale = new Vector3(sc, sc, 1);
                bigText.Alpha = bk < .75f ? 1 : 1 - (bk - .75f) / .25f;
            }
            else bigText.Alpha = 0;

            float ba = Time.time < bannerUntil ? 1 : 0;
            bannerTitle.Alpha = Mathf.MoveTowards(bannerTitle.Alpha, ba, dt / .25f);
            bannerSub.Alpha = bannerTitle.Alpha;

            flashA = Mathf.Max(0, flashA - dt / .45f);
            var fc = flashCol; fc.a = flashA; flash.color = fc; flash.enabled = flashA > .005f;
            // plus il est proche, plus les bords de l'écran rougissent
            float danger = g.phase == ChaseGame.Phase.Run ? Mathf.Clamp01(1 - (g.kd - 1) / 4f) : 0;
            vignette.color = new Color(170 / 255f, 0, 12 / 255f, danger * .7f);
            vignette.enabled = danger > .01f;

            if (endShowAt > 0 && Time.time >= endShowAt)
            {
                endGroup.gameObject.SetActive(true);
                endGroup.alpha = Mathf.MoveTowards(endGroup.alpha, 1, dt / .3f);
                endCta.Alpha = Mathf.FloorToInt(Time.time / .6f) % 2 == 0 ? 1 : 0;
            }
        }

        void Partition(double t)
        {
            var g = game;
            var run = g.phase == ChaseGame.Phase.Run ? g.CurrentRun(t) : null;
            runPanel.gameObject.SetActive(run != null);
            if (run == null) { shownRun = null; return; }
            if (shownRun != run)
            {
                shownRun = run;
                OsdKit.ClearNotes(noteImgs);
                runTitle.text = run.notes.Any(o => Mathf.Abs(o.x - run.notes[0].x) > .5f) ? Pad.LeftRight : "";   // la série change de voie : le stick
                foreach (var o in run.notes)
                {
                    float x = (o.k - run.k0) / 4f;
                    noteImgs.Add(OsdKit.Note(track, x, 28, 28));
                }
                head.SetAsLastSibling();
            }
            double b = g.BeatIn(t), pre = run.k0 - b;
            runStatus.text = pre > 0 ? Mathf.CeilToInt((float)pre).ToString() : Pad.Scrub;
            runStatus.color = pre > 0 ? OsdKit.White : Gold;
            track.GetComponent<Image>().color = new Color(0, 0, 0, pre > 0 ? .4f : .62f);
            float f = Mathf.Clamp01((float)(b - run.k0) / 4f);
            head.anchorMin = new Vector2(f, 0); head.anchorMax = new Vector2(f, 1);
            double w = g.ScrubWindow;
            for (int i = 0; i < run.notes.Count && i < noteImgs.Count; i++)
            {
                var o = run.notes[i];
                bool due = !o.done && System.Math.Abs(g.NoteTime(o) - t) <= w;
                noteImgs[i].color = o.done ? (o.cleaned ? Gold : Red) : due ? Blue : pre > 0 ? new Color(1, 1, 1, .1f) : Idle;
            }
        }

        // ---------------- fabrique ----------------
        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        Image Img(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Sprite sp, Color c)
        {
            var r = Rect(name, parent, aMin, aMax, new Vector2(.5f, .5f), pos, size);
            var im = r.gameObject.AddComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false;
            return im;
        }

        TextMeshProUGUI Tmp(string name, Transform parent, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var r = Rect(name, parent, anchor, anchor, anchor, pos, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; t.characterSpacing = 4;
            return t;
        }

        VhsText Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fs, Color c, TextAlignmentOptions align, string text, Vector2? pivot = null)
        {
            var r = Rect(name, parent, anchor, anchor, pivot ?? anchor, pos, size);
            r.gameObject.AddComponent<CanvasGroup>();
            var v = r.gameObject.AddComponent<VhsText>();
            float off = fs * .06f;
            v.red = Layer(r, "Rouge", new Color(1, 30 / 255f, 70 / 255f, .7f), -off, fs, align);
            v.cyan = Layer(r, "Cyan", new Color(40 / 255f, 200 / 255f, 1, .7f), off, fs, align);
            v.main = Layer(r, "Texte", c, 0, fs, align);
            v.Text = text;
            return v;
        }

        TMP_Text Layer(RectTransform parent, string name, Color c, float dx, float fs, TextAlignmentOptions align)
        {
            var r = Rect(name, parent, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(dx, 0), Vector2.zero);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = fs; t.color = c; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; t.characterSpacing = 4;
            return t;
        }
    }
}
