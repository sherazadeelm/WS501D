using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // Interface de la cuisine, disposée comme dans le proto (écran 1920×1080) :
    // en haut à gauche l'affichage magnétoscope et la pièce, en haut à droite le score et le combo,
    // en bas à gauche le rythme, en bas à droite les jauges BRUIT / TEMPS / ULTI.
    public class CuisineHud : MonoBehaviour
    {
        [Header("Textes des touches (à changer pour la borne)")]
        public string scrubLabel = "ESPACE";
        public string powerLabel = "E";
        [Header("Affichage magnétoscope")]
        public string osdDate = "NOV. 26 1998  03:47 AM";
        [Tooltip("Écran allégé : sans « PLAY », compteur de bande, ligne de musique ; jauge BAIN cachée quand le Grand Bain est désactivé ; combo affiché seulement à partir de ×4")]
        public bool simpleHud = true;

        [Header("Ressources")]
        public TMP_FontAsset font;
        public Sprite circle, ring, vignetteSprite, dropFill, dropOutline, gaugeNoise, gaugeTime, gaugeUlti;

        [Header("Construit par le constructeur de scène")]
        public CuisineGame game;
        public VhsText osdPlay, osdTime, osdDateText, roomName, roomInfo, score, combo, bpm, hint, pop, bannerTitle, bannerSub, bigText, lNoise, lTime, lUlti, arrow, cueText, cueLabel;
        public Image[] dots;
        public Image gNoise, gTime, gUlti, cueRing, cueBtn, vignette, flash, dropBg, dropLevel, dropLine, beaconFill, beaconLine;
        public RectTransform drop, beacon;
        public CanvasGroup endGroup;
        public VhsText endTitle, endSub, endScore, endLeft, endRight, endCta;
        public Button againButton;

        float popT = 9, bigT = 9, flashA, bannerUntil, endShowAt = -1;
        Vector2 popBase, bigBase;
        Color flashCol;
        float startTime;
        RectTransform canvasRect;
        Camera cam;

        public bool EndVisible => endGroup.alpha > .99f;

        // couleurs de l'affichage caméscope (une couleur = un sens)
        public static readonly Color OsdWhite = CuisineArt.Hex("#f4f1e8"), OsdGrey = CuisineArt.Hex("#b3a99d"), OsdGold = CuisineArt.Hex("#f1eeea"),
                                     OsdRed = CuisineArt.Hex("#e23b33"), OsdOrange = CuisineArt.Hex("#ff9a3c"), OsdCyan = CuisineArt.Hex("#6fdcff");
        VhsText layers;   // couches de musique, sous le combo

        // jauge en segments, comme un vumètre de magnétoscope : le libellé, les cases, la valeur
        class Seg { public Image[] cells; public VhsText value; }
        Seg sNoise, sTime, sUlti;
        const int SegCount = 24;
        Image bannerStrip, hintStrip;   // bandes noires derrière le sous-titre du bandeau et l'indication

        // toute l'interface dans la typo du jeu (avant que les autres écrans ne la reprennent d'ici)
        void Awake()
        {
            font = TitleFont.Or(font);
            foreach (var t in GetComponentsInChildren<TMP_Text>(true)) TitleFont.Use(t);
        }

        void Start()
        {
            startTime = Time.time;
            canvasRect = (RectTransform)transform;
            cam = Camera.main;
            PixelLook.DrawInScene(vignette, cam);   // plein écran en 1080p, elle coûtait 6 images/s
            // commandes : les boutons de la borne (dans l'éditeur, la touche du clavier en plus)
            scrubLabel = Pad.Scrub; powerLabel = Pad.Power;
            OsdLayout();
            popBase = pop.Rect.anchoredPosition;
            bigBase = bigText.Rect.anchoredPosition;
            pop.Alpha = 0; bigText.Alpha = 0; bannerTitle.Alpha = 0; bannerSub.Alpha = 0;
            flash.color = Color.clear;
            endGroup.alpha = 0; endGroup.blocksRaycasts = false; endGroup.interactable = false;
            endGroup.gameObject.SetActive(false);
            againButton.onClick.AddListener(() => game.Restart());
            roomName.Text = game.roomTitle + (Night.Level > 0 ? " · " + Night.Label : ""); roomName.Color = OsdWhite;
            lUlti.Text = "BAIN";
            if (simpleHud)
            {
                osdTime.gameObject.SetActive(false);
                dots[0].transform.parent.gameObject.SetActive(false);        // ligne « MUSIQUE · BPM · COUCHES » et ses 4 points
                if (!game.allowGrandBain) lUlti.transform.parent.gameObject.SetActive(false);
            }
        }

        // ---------------- messages ----------------
        public void Pop(string text, string col)
        {
            pop.Text = text; pop.Color = CuisineArt.Hex(col); popT = 0;
        }

        // Un seul message à la fois, par ordre de priorité : la surveillance (NE BOUGE PLUS, au centre),
        // puis le bandeau, puis le gros texte (COMBO), puis l'aide du bas. Un message plus important cache les autres.
        bool WatchShowing => game.partition && game.partition.WatchShowing;
        public bool MessageShowing => WatchShowing || BannerShowing || bigT < 1.3f;

        public void BigText(string text, string col)
        {
            if (WatchShowing || BannerShowing) return;
            bigText.Text = text; bigText.Color = CuisineArt.Hex(col); bigT = 0;
        }

        // File des messages : un seul bandeau à la fois, chacun lu jusqu'au bout.
        // urgent = danger immédiat (il arrive, il t'a vu…) : affiché tout de suite, par-dessus le bandeau en cours.
        // Les autres attendent leur tour ; un bandeau en cours est écourté quand d'autres attendent,
        // mais il reste le temps d'être lu (selon la longueur du texte).
        struct Msg { public string title, sub, col; public float sec; }
        readonly List<Msg> queue = new List<Msg>();
        float bannerFrom, bannerMin;
        string bannerKey;
        const int MaxQueued = 3;

        public void Banner(string title, string sub, float sec, string col = "#ffffff", bool urgent = false)
        {
            var m = new Msg { title = title, sub = sub, col = col, sec = sec };
            string key = title + "|" + sub;
            if (urgent || Time.time >= bannerUntil) { Show(m); return; }
            if (key == bannerKey) return;                                   // déjà à l'écran
            foreach (var q in queue) if (q.title + "|" + q.sub == key) return; // déjà en attente
            if (queue.Count >= MaxQueued) queue.RemoveAt(0);                // trop d'attente : le plus ancien n'a plus de sens
            queue.Add(m);
        }

        // conseil court (une ligne, sans titre), qui passe dans la file au lieu d'écraser le texte qui surgit
        public void Tip(string text, string col = "#f1eeea", float sec = 2.2f) => Banner("", text, sec, col);

        public bool BannerShowing => Time.time < bannerUntil;

        void Show(Msg m)
        {
            bannerTitle.Text = m.title; bannerTitle.Color = CuisineArt.Hex(m.col);
            bannerSub.Text = m.sub;
            // sans titre, la ligne prend la couleur du message
            bannerSub.Color = string.IsNullOrEmpty(m.title) ? CuisineArt.Hex(m.col) : Color.white;
            bannerFrom = Time.time; bannerUntil = Time.time + m.sec;
            bannerMin = Mathf.Min(m.sec, 1.2f + .04f * ((m.title?.Length ?? 0) + (m.sub?.Length ?? 0)));
            bannerKey = m.title + "|" + m.sub;
        }

        void PumpQueue()
        {
            if (queue.Count == 0) return;
            // d'autres messages attendent : le bandeau en cours ne reste que le temps d'être lu
            if (Time.time < bannerUntil) bannerUntil = Mathf.Min(bannerUntil, Mathf.Max(bannerFrom + bannerMin, Time.time));
            if (Time.time < bannerUntil) return;
            var m = queue[0]; queue.RemoveAt(0);
            Show(m);
        }

        public void Flash(float a, string col)
        {
            flashCol = CuisineArt.Hex(col); flashA = a;
        }

        public void ShowEnd(string title, string sub, string col, int pts, List<(string, string)> rows, float delay)
        {
            endTitle.Text = title; endTitle.Color = CuisineArt.Hex(col);
            endSub.Text = sub;
            endScore.Text = OsdKit.Counter(pts);
            endLeft.Text = string.Join("\n", rows.Select(r => r.Item1));
            endRight.Text = string.Join("\n", rows.Select(r => r.Item2));
            endShowAt = Time.time + delay;
        }

        // ---------------- chaque image ----------------
        void LateUpdate()
        {
            var g = game; var s = g.soap;
            double t = g.clock.Now;
            float dt = Time.deltaTime, ph = g.clock.Phase01(t);
            PumpQueue();
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

            // magnétoscope
            float el = Time.time - startTime;
            osdTime.Text = $"SP {(int)(el / 3600)}:{(int)(el / 60) % 60:00}:{(int)el % 60:00}";
            osdPlay.Text = g.phase == CuisineGame.Phase.Trans ? "TRACKING…" : Pad.Play + " PLAY";
            osdDateText.Text = Night.Date(osdDate);

            // pièce, score, combo
            int dn = g.stains.Count(x => x.done);
            roomInfo.Text = $"PROPRETÉ {Mathf.RoundToInt(dn * 100f / Mathf.Max(1, g.stains.Count))} % · {dn}/{g.stains.Count} TACHES";
            // compteur de bande : 6 chiffres, « 001 500 »
            score.Text = "<mspace=.56em>" + OsdKit.Counter(g.score);
            combo.Text = g.combo >= 2 ? $"COMBO ×{g.combo}" : "";
            combo.Color = OsdGold;
            roomInfo.Text = "TACHES  " + Boxes(dn, g.stains.Count);
            int ly = g.Layers;
            layers.Text = Layer("MÉLODIE", ly >= 1) + "   " + Layer("BASSE", ly >= 2) + "   " + Layer("BATTERIE", ly >= 3);

            // rythme
            int n = g.clock.BeatDelta(t).n;
            bpm.Text = $"{g.musicLabel} · {Mathf.RoundToInt(g.clock.bpm * g.clock.speed)} BPM · COUCHES {g.Layers}/3";
            for (int i = 0; i < 4; i++)
            {
                bool on = ((n % 4) + 4) % 4 == i && ph < .35f && g.phase == CuisineGame.Phase.Play;
                dots[i].color = on ? CuisineArt.Hex("#f1eeea") : new Color(1, 1, 1, .12f);
            }

            // jauges
            gNoise.fillAmount = g.noise / 100f;
            gTime.fillAmount = Mathf.Max(0, 1 - Mathf.Max(0, g.StoryBeat(n)) / (float)g.limitBeats);
            gUlti.fillAmount = g.ulti / 100f;
            // bruit : blanc, orange quand ça monte, les dernières cases rouges
            bool loud = g.noise > 70;
            SetSeg(sNoise, g.noise / 100f, i => i >= SegCount - 4 ? OsdRed : loud ? OsdOrange : OsdWhite);
            lNoise.Color = loud ? OsdOrange : OsdWhite;
            sNoise.value.Text = Mathf.RoundToInt(g.noise) + " %"; sNoise.value.Color = lNoise.Color;
            // temps : ce qu'il reste avant qu'il ne te trouve, en minutes et secondes ; le dernier quart en rouge
            bool waiting = g.phase == CuisineGame.Phase.Wait;   // avant le début : tout le temps devant soi
            float left = waiting ? 1 : gTime.fillAmount;
            double secLeft = (waiting ? g.limitBeats : Mathf.Max(0, g.limitBeats - Mathf.Max(0, g.StoryBeat(n)))) * g.Spb;
            bool late = left < .25f, blinkT = late && Mathf.FloorToInt(Time.time * 2.5f) % 2 == 0;
            SetSeg(sTime, left, i => i < SegCount / 4 ? OsdRed : OsdWhite);
            sTime.value.Text = $"-{(int)secLeft / 60:00}:{(int)secLeft % 60:00}";
            sTime.value.Color = lTime.Color = late ? (blinkT ? OsdRed : OsdWhite) : OsdWhite;
            // grand bain : cyan, il clignote quand il est prêt
            bool full = g.ulti >= 100, blinkU = full && Mathf.FloorToInt(Time.time * 3) % 2 == 0;
            SetSeg(sUlti, g.ulti / 100f, i => blinkU ? OsdWhite : OsdCyan);
            lUlti.Color = full ? OsdCyan : OsdWhite;
            sUlti.value.Text = full ? "PRÊT " + Pad.Power : "";
            lUlti.Alpha = g.allowGrandBain ? 1 : .3f;

            // indication en haut de l'écran
            ShowHint(g.phase == CuisineGame.Phase.Play && !MessageShowing && !DemoMode.Active ? Hint(t) : (HintIcon.None, ""));   // jamais par-dessus un autre message

            // signal « frappe maintenant »
            // ancien signal « frappe maintenant » : remplacé par la partition quand les motifs sont actifs
            bool cue = !g.usePatterns && g.phase == CuisineGame.Phase.Play && g.NearStain() != null && g.alertUntil == 0;
            cueRing.transform.parent.gameObject.SetActive(cue);
            if (cue)
            {
                float sc = 1 + 1.4f * (1 - ph);
                cueRing.rectTransform.localScale = new Vector3(sc, sc, 1);
                var rc = CuisineArt.Hex("#f1eeea"); rc.a = .35f + .65f * ph; cueRing.color = rc;
                bool on = ph < .16f || ph > .94f;
                cueBtn.color = on ? CuisineArt.Hex("#f1eeea") : CuisineArt.Hex("#3a2a06");
                cueText.Color = on ? CuisineArt.Hex("#1a1406") : CuisineArt.Hex("#f1eeea");
                cueText.Text = scrubLabel.Length > 3 ? scrubLabel.Substring(0, 3) : scrubLabel;
                cueLabel.Alpha = on ? 1 : 0;
            }

            // goutte d'eau au-dessus du savon
            Place(drop, new Vector3(s.X, s.Y + 1.25f + s.Gulp * .15f, 0));
            float wv = g.water / 100f; bool dry = g.water < 8, blink = dry && Mathf.FloorToInt(Time.time * 3) % 2 == 0;
            dropLevel.fillAmount = wv;
            dropLine.color = dry ? (blink ? CuisineArt.Hex("#ff5a3c") : CuisineArt.Hex("#e8b878")) : CuisineArt.Hex("#dff2ff");
            drop.gameObject.SetActive(g.phase == CuisineGame.Phase.Play || g.phase == CuisineGame.Phase.Wait);

            // quand l'eau manque : une goutte rebondit au-dessus de la flaque la plus proche
            bool low = g.phase == CuisineGame.Phase.Play && (g.water < 30 || t < g.dryHintUntil) && !g.onWater;
            var nw = low ? g.NearestWater() : null;
            beacon.gameObject.SetActive(nw != null);
            arrow.Alpha = 0;
            if (nw != null)
            {
                float b = Mathf.Abs(Mathf.Sin(Time.time * 4));
                Place(beacon, new Vector3(nw.X, nw.Y + .9f + b * .45f, .1f));
                var v = cam.WorldToViewportPoint(new Vector3(nw.X, nw.Y + .5f, .1f));
                if (v.x < .025f) { arrow.Alpha = 1; arrow.Text = "< EAU"; arrow.Rect.anchorMin = arrow.Rect.anchorMax = new Vector2(.02f, .42f); arrow.Rect.pivot = new Vector2(0, .5f); }
                else if (v.x > .975f) { arrow.Alpha = 1; arrow.Text = "EAU >"; arrow.Rect.anchorMin = arrow.Rect.anchorMax = new Vector2(.98f, .42f); arrow.Rect.pivot = new Vector2(1, .5f); }
                arrow.Rect.anchoredPosition = new Vector2(0, Mathf.Sin(Time.time * 5) * 6);
            }

            // retour de frappe : petit, à droite du savon (le haut de l'écran reste aux consignes), il monte et s'efface
            popT += dt;
            float pk = Mathf.Clamp01(popT / .7f);
            pop.Alpha = popT < .7f ? 1 - pk * pk : 0;
            if (popT < .7f)
            {
                var sp = cam.WorldToScreenPoint(new Vector3(s.X, s.Y + .7f, 0));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var lp);
                pop.Rect.anchoredPosition = lp + new Vector2(150, 20 + pk * 50);
            }
            float psc = Mathf.Lerp(1.2f, 1, Mathf.Clamp01(popT / .12f)); pop.Rect.localScale = new Vector3(psc, psc, 1);

            bigT += dt;
            float bk = bigT / 1.3f;
            if (bk < 1)
            {
                float sc = bk < .2f ? Mathf.Lerp(2.2f, 1, bk / .2f) : bk < .75f ? Mathf.Lerp(1, 1.05f, (bk - .2f) / .55f) : Mathf.Lerp(1.05f, 1.3f, (bk - .75f) / .25f);
                bigText.Rect.localScale = new Vector3(sc, sc, 1);
                bigText.Alpha = bk < .75f ? 1 : 1 - (bk - .75f) / .25f;
            }
            else bigText.Alpha = 0;

            float ba = Time.time < bannerUntil && !WatchShowing ? 1 : 0;
            if (WatchShowing || BannerShowing) bigText.Alpha = 0;
            bannerTitle.Alpha = Mathf.MoveTowards(bannerTitle.Alpha, ba, dt / .25f);
            bannerSub.Alpha = bannerTitle.Alpha;
            FitStrip(bannerStrip, bannerSub, bannerSub.Alpha);

            // éclair plein écran et vignette rouge selon la menace
            flashA = Mathf.Max(0, flashA - dt / .45f);
            // désactivés quand ils sont invisibles : une image plein écran coûte cher en rendu logiciel
            var fc = flashCol; fc.a = flashA; flash.color = fc;
            flash.enabled = flashA > .005f;
            float danger = g.phase == CuisineGame.Phase.Play ? g.noise / 100f * .6f : g.phase == CuisineGame.Phase.Wait ? 0 : 1;
            vignette.color = new Color(170 / 255f, 0, 12 / 255f, danger * .6f);
            vignette.enabled = danger > .01f && !PerfDebug.CutVignette;

            // écran de fin
            if (endShowAt > 0 && Time.time >= endShowAt)
            {
                endGroup.gameObject.SetActive(true);
                endGroup.alpha = Mathf.MoveTowards(endGroup.alpha, 1, dt / .3f);
                endGroup.blocksRaycasts = endGroup.interactable = true;
                endCta.Alpha = Mathf.FloorToInt(Time.time / .6f) % 2 == 0 ? 1 : 0;
            }
        }

        // ---------------- affichage caméscope ----------------
        // Les quatre coins comme sur l'écran d'un caméscope de 1998 ; texte blanc avec une ombre noire nette.
        void OsdLayout()
        {
            foreach (var f in typeof(CuisineHud).GetFields())
                if (f.FieldType == typeof(VhsText) && f.GetValue(this) is VhsText v && v) v.Osd();
            void At(VhsText v, Vector2 pos, float size) { v.Rect.anchoredPosition = pos; v.Size = size; }
            // en haut à gauche : PLAY, la pièce, les taches
            At(osdPlay, new Vector2(61, -40), 34); osdPlay.Color = OsdWhite;
            At(roomName, new Vector2(61, -80), 60);
            At(roomInfo, new Vector2(61, -146), 34); roomInfo.Color = OsdWhite;
            roomInfo.Rect.sizeDelta = new Vector2(900, 44);
            hint.Color = OsdWhite;
            // en haut à droite : le compteur, le combo, les couches de musique
            At(score, new Vector2(-61, -36), 76); score.Color = OsdWhite; score.Rect.sizeDelta = new Vector2(700, 80);
            score.main.characterSpacing = score.red.characterSpacing = 6;
            At(combo, new Vector2(-61, -116), 38);
            layers = Instantiate(combo, combo.transform.parent);
            layers.name = "Couches"; layers.Osd(); layers.Text = "";   // la copie ne sait pas qu'elle a déjà ce style
            layers.transform.SetSiblingIndex(combo.transform.GetSiblingIndex() + 1);   // sous l'écran de fin, pas par-dessus
            At(layers, new Vector2(-61, -160), 27); layers.Color = OsdWhite;
            // jauges : en bas à gauche, en segments (la date reste en bas à droite)
            var gauges = (RectTransform)lNoise.transform.parent.parent;
            gauges.anchorMin = gauges.anchorMax = gauges.pivot = Vector2.zero;
            gauges.sizeDelta = new Vector2(620, 120);
            gauges.anchoredPosition = new Vector2(61, 44);
            osdTime.gameObject.SetActive(false);
            sNoise = MakeSeg(lNoise); sTime = MakeSeg(lTime); sUlti = MakeSeg(lUlti);
            // bandes noires à 60 % derrière les phrases du centre : lisibles sur n'importe quel décor
            bannerStrip = Strip(bannerSub); hintStrip = Strip(hint);

            // écran de fin : magnétoscope à l'arrêt (■ STOP), compteur de bande, ligne « ▶ REJOUER » inversée
            var dim = endGroup.transform.Find("Assombrir");
            if (dim && dim.TryGetComponent(out Image dimImg)) dimImg.color = new Color(0, 0, 0, .78f);   // le décor ne gêne plus la lecture
            var stop = Instantiate(osdPlay, endGroup.transform);
            stop.name = "Stop"; stop.Text = Pad.Box(true) + " STOP"; stop.Color = OsdWhite;
            endScore.Size = 110; endScore.main.characterSpacing = endScore.red.characterSpacing = 8;
            endScore.Color = OsdWhite;
            endSub.Color = OsdGrey; endLeft.Color = OsdGrey; endRight.Color = OsdWhite;
            var again = againButton.GetComponent<Image>();
            OsdKit.VcrButton(again, againButton.GetComponentInChildren<VhsText>(), "REJOUER");
            endCta.Text = "APPUIE SUR " + Pad.Scrub;
            endCta.Color = OsdWhite;

            // retour de frappe : plus petit, centré sur sa position (placé au-dessus du savon)
            pop.Size = 50;
            pop.Rect.sizeDelta = new Vector2(700, 70);
            pop.Rect.pivot = new Vector2(0, .5f);
            pop.main.alignment = pop.red.alignment = TMPro.TextAlignmentOptions.Left;
        }

        Seg MakeSeg(VhsText label)
        {
            var row = (RectTransform)label.transform.parent;
            foreach (Transform c in row) if (!c.GetComponent<VhsText>()) c.gameObject.SetActive(false);   // l'ancienne barre pleine
            label.Size = 30; label.Color = OsdWhite;
            label.Rect.sizeDelta = new Vector2(120, 34);
            const float x0 = 118, cw = 10, gap = 3, ch = 22;
            var seg = new Seg { cells = new Image[SegCount] };
            var back = Img("Cases", row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x0 - 4, 0), new Vector2(SegCount * (cw + gap) + 5, ch + 8), null, new Color(0, 0, 0, .55f));
            back.rectTransform.pivot = new Vector2(0, .5f);
            for (int i = 0; i < SegCount; i++)
            {
                var c = Img("Case", row, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(x0 + i * (cw + gap), 0), new Vector2(cw, ch), null, Color.white);
                c.rectTransform.pivot = new Vector2(0, .5f);
                seg.cells[i] = c;
            }
            seg.value = Instantiate(label, row);
            seg.value.name = "Valeur"; seg.value.Text = "";
            seg.value.Rect.anchoredPosition = new Vector2(x0 + SegCount * (cw + gap) + 14, 0);
            seg.value.Rect.sizeDelta = new Vector2(160, 34);
            return seg;
        }

        static readonly Color SegOff = new Color(1, 1, 1, .12f);

        static void SetSeg(Seg s, float v, System.Func<int, Color> col)
        {
            int lit = Mathf.Clamp(Mathf.CeilToInt(v * SegCount - .001f), 0, SegCount);
            for (int i = 0; i < SegCount; i++) s.cells[i].color = i < lit ? col(i) : SegOff;
        }

        Image Strip(VhsText t)
        {
            var im = Img("Bande", t.transform.parent, t.Rect.anchorMin, t.Rect.anchorMax, Vector2.zero, Vector2.zero, null, new Color(0, 0, 0, 0));
            im.transform.SetSiblingIndex(t.transform.GetSiblingIndex());
            im.rectTransform.pivot = new Vector2(.5f, 1);
            return im;
        }

        // la bande suit la taille du texte (une ligne ou deux) et sa transparence
        static void FitStrip(Image strip, VhsText t, float alpha)
        {
            bool on = !string.IsNullOrEmpty(t.Text) && alpha > .01f;
            strip.enabled = on;
            if (!on) return;
            var size = t.main.GetRenderedValues(false);
            if (size.x <= 0 || size.x > 4000) { strip.enabled = false; return; }
            strip.rectTransform.anchoredPosition = t.Rect.anchoredPosition + new Vector2(0, 6);
            strip.rectTransform.sizeDelta = new Vector2(size.x + 56, size.y + 18);
            strip.color = new Color(0, 0, 0, .6f * alpha);
        }

        static string Boxes(int done, int total)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < total; i++) sb.Append(Pad.Box(i < done));
            return sb.ToString();
        }

        static string Layer(string name, bool on) => on ? Pad.Box(true) + " " + name : "<color=#b3a99d>" + Pad.Box(false) + " " + name + "</color>";

        void Place(RectTransform r, Vector3 world)
        {
            var sp = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out var lp);
            r.anchoredPosition = lp;
        }

        // ---------------- aide du haut : un picto en pixel art, suivi au besoin d'un bouton de la borne ou d'une flèche
        public enum HintIcon { None, Water, Lock, Radio, Fragile, Bubble, Hidden, Stain, Door }
        static Sprite[] hintSprites;
        Image hintIcon;
        Vector2 hintBase;
        const int IconScale = 5;   // un pixel du picto = 5 px de l'écran (à la taille du texte)

        (HintIcon icon, string text) Hint(double t)
        {
            var g = game; var s = g.soap; var near = g.NearStain();
            string KA = Pad.Scrub, KB = Pad.Power;
            bool nearRadio = g.radio && g.radio.on && Mathf.Abs(s.X - g.radio.X) < 1.6f && Mathf.Abs(s.Y - 1.05f) < .35f;
            var fin = g.stains.FirstOrDefault(x => x.final);
            string Toward(float x) => x < s.X ? "<" : ">";
            if (g.alertUntil > 0) return (HintIcon.None, "IL ARRIVE…");
            if (g.director.WatchActive(t)) return (HintIcon.None, "");
            // la grande flaque, fermée tant que le reste n'est pas propre ; ouverte : on la frotte, puis on court à la porte
            if (fin && g.FinalLocked && Mathf.Abs(s.X - fin.X) < 2.6f) return (HintIcon.Lock, "");
            if (near && near.final) return (HintIcon.Door, KA);
            if (nearRadio) return (HintIcon.Radio, KA);
            if (g.radio && g.radio.on) return (HintIcon.Radio, Pad.Up);
            if (near && g.water < 8) { var w = g.NearestWater(); return (HintIcon.Water, w ? Toward(w.X) : ""); }
            if (near && g.usePatterns) return (HintIcon.None, "");
            if (near) return (HintIcon.Stain, KA);
            if (g.Calm && near == null)
            {
                // début de la partie : on montre où aller
                var first = g.stains.Where(x => !x.done && !x.final).OrderBy(x => Mathf.Abs(x.X - s.X)).FirstOrDefault();
                if (first) return (HintIcon.Stain, Toward(first.X));
            }
            if (!s.Crouch && g.props.Any(p => !p.fallen && Mathf.Abs(p.X - s.X) < 1.8f && Mathf.Abs(p.Y - s.Y) < .5f)) return (HintIcon.Fragile, Pad.Down + "  " + Pad.Up);
            if (g.onWater) return (g.water >= 100 ? HintIcon.Stain : HintIcon.None, "");
            if (g.noise > 65 && t >= g.bubbleUntil) return (HintIcon.Bubble, KB);
            if (t < g.bubbleUntil) return (HintIcon.None, "");
            if (s.Hidden) return (HintIcon.Hidden, "");
            if (g.water < 8) { var w = g.NearestWater(); return (HintIcon.Water, w ? Toward(w.X) : ""); }
            if (g.stains.Any(x => !x.done && x.Y > s.Y + .5f && Mathf.Abs(x.X - s.X) < 4.5f)) return (HintIcon.Stain, Pad.Up);
            return (HintIcon.None, "");
        }

        // le picto à gauche du texte, le tout centré, sur la même bande noire
        void ShowHint((HintIcon icon, string text) h)
        {
            if (!hintIcon)
            {
                MakeHintSprites();
                hintBase = hint.Rect.anchoredPosition;
                hintIcon = PixelArt.Img("PictoAide", hint.transform.parent, null, Color.white);
                var r = hintIcon.rectTransform;
                r.anchorMin = r.anchorMax = hint.Rect.anchorMin; r.pivot = new Vector2(.5f, 1);
                r.SetSiblingIndex(hint.transform.GetSiblingIndex() + 1);
            }
            hint.Text = h.text;
            bool icon = h.icon != HintIcon.None;
            hintIcon.enabled = icon;
            float tw = string.IsNullOrEmpty(h.text) ? 0 : hint.main.GetRenderedValues(false).x;
            if (tw <= 0 || tw > 4000) tw = 0;
            var sp = icon ? hintSprites[(int)h.icon] : null;
            float iw = icon ? sp.rect.width * IconScale : 0, ih = icon ? sp.rect.height * IconScale : 0, gap = icon && tw > 0 ? 24 : 0;
            float total = iw + gap + tw, left = hintBase.x - total / 2;
            hint.Rect.anchoredPosition = new Vector2(left + iw + gap + tw / 2, hintBase.y);
            FitStrip(hintStrip, hint, hint.Alpha);
            if (!icon) return;
            hintIcon.sprite = sp;
            hintIcon.rectTransform.sizeDelta = new Vector2(iw, ih);
            hintIcon.rectTransform.anchoredPosition = new Vector2(left + iw / 2, hintBase.y - 2);
            // l'eau qui manque clignote
            hintIcon.color = h.icon == HintIcon.Water && Mathf.FloorToInt(Time.time * 3) % 2 == 0 ? new Color(1, 1, 1, .35f) : Color.white;
            // la bande noire passe derrière le picto et le texte
            hintStrip.enabled = true;
            hintStrip.rectTransform.anchoredPosition = new Vector2(hintBase.x, hintBase.y + 6);
            hintStrip.rectTransform.sizeDelta = new Vector2(total + 56, Mathf.Max(ih, tw > 0 ? hintStrip.rectTransform.sizeDelta.y - 18 : 0) + 18);
            hintStrip.color = new Color(0, 0, 0, .6f * hint.Alpha);
        }

        static void MakeHintSprites()
        {
            if (hintSprites != null && hintSprites[1]) return;
            string[][] art =
            {
                null,
                new[] { "....#....", "...#.#...", "..#...#..", ".#.....#.", "#.......#", "#.......#", "#.......#", ".#.....#.", "..#####.." },   // eau
                new[] { "..#####..", ".#.....#.", ".#.....#.", "#########", "#########", "####.####", "####.####", "#########", "#########" }, // cadenas
                new[] { "......#..", ".....#...", "#########", "#.......#", "#.###.#.#", "#.#.#...#", "#.###.#.#", "#.......#", "#########" }, // radio
                new[] { "#.......#", "#.......#", ".#.....#.", ".#.....#.", "..#####..", "....#....", "....#....", "....#....", "..#####.." }, // verre fragile
                new[] { "..#####..", ".#.....#.", "#..##...#", "#.#.....#", "#.......#", "#.......#", "#.......#", ".#.....#.", "..#####.." }, // bulle
                new[] { ".........", ".........", "#.......#", ".#.....#.", "..#####..", ".#.#.#.#.", ".........", ".........", "........." }, // œil fermé
                new[] { "..#...#..", ".###.##..", "#######.#", ".######..", "########.", ".#######.", "..#####.#", ".#..##...", "........." }, // tache
                new[] { "#######..", "#.....#..", "#.....#..", "#.....#.#", "#...#.#..", "#.....#..", "#.....#..", "#.....#..", "#######.." }, // porte
            };
            string[] col = { null, "#6fdcff", "#d9d2c0", "#ff9a3c", "#bfe6ff", "#c9b4ff", "#f4f1e8", "#d8262e", "#d9d2c0" };
            hintSprites = new Sprite[art.Length];
            for (int i = 1; i < art.Length; i++) hintSprites[i] = PixelArt.Art("Picto" + (HintIcon)i, art[i], PixelArt.Pal(('#', col[i])));
        }

        // ---------------- construction (appelée par le constructeur de scène, dans l'éditeur) ----------------
        public void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
            var root = (RectTransform)transform;
            Color osd = CuisineArt.Hex("#f4f1e8"), muted = CuisineArt.Hex("#cfcab8"), beat = CuisineArt.Hex("#f1eeea");

            vignette = Img("Vignette", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, vignetteSprite, Color.clear);
            vignette.raycastTarget = false;

            // haut gauche : PLAY et la pièce
            osdPlay = Txt("OsdPlay", root, new Vector2(0, 1), new Vector2(61, -43), new Vector2(600, 50), 40, osd, TextAlignmentOptions.TopLeft, "PLAY >");
            roomName = Txt("NomPiece", root, new Vector2(0, 1), new Vector2(61, -115), new Vector2(900, 64), 60, CuisineArt.Hex("#f1eeea"), TextAlignmentOptions.TopLeft, "SALON");
            roomInfo = Txt("Proprete", root, new Vector2(0, 1), new Vector2(61, -172), new Vector2(900, 40), 33, muted, TextAlignmentOptions.TopLeft, "PROPRETÉ 0 %");
            // haut droite : score
            score = Txt("Score", root, new Vector2(1, 1), new Vector2(-61, -43), new Vector2(700, 64), 60, osd, TextAlignmentOptions.TopRight, "0");
            combo = Txt("Combo", root, new Vector2(1, 1), new Vector2(-61, -100), new Vector2(900, 40), 33, muted, TextAlignmentOptions.TopRight, "COMBO ×0");
            // bas gauche : rythme et compteur
            var beatRow = Rect("Rythme", root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, .5f), new Vector2(61, 136), new Vector2(1000, 32));
            dots = new Image[4];
            for (int i = 0; i < 4; i++) dots[i] = Img("Temps" + i, beatRow, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(i * 36 + 12, 0), new Vector2(24, 24), null, new Color(1, 1, 1, .12f));
            bpm = Txt("Bpm", beatRow, new Vector2(0, .5f), new Vector2(160, 0), new Vector2(800, 40), 31, muted, TextAlignmentOptions.Left, "MUSIQUE 2", new Vector2(0, .5f));
            osdTime = Txt("OsdTemps", root, new Vector2(0, 0), new Vector2(61, 49), new Vector2(600, 50), 40, osd, TextAlignmentOptions.BottomLeft, "SP 0:00:00", new Vector2(0, 0));
            osdDateText = Txt("OsdDate", root, new Vector2(1, 0), new Vector2(-61, 49), new Vector2(700, 50), 40, osd, TextAlignmentOptions.BottomRight, osdDate, new Vector2(1, 0));
            // bas droite : jauges
            var gauges = Rect("Jauges", root, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-61, 120), new Vector2(460, 120));
            lNoise = Gauge(gauges, "BRUIT", 2, gaugeNoise, muted, out gNoise);
            lTime = Gauge(gauges, "TEMPS", 1, gaugeTime, CuisineArt.Hex("#e8d9b0"), out gTime);
            lUlti = Gauge(gauges, "ULTI", 0, gaugeUlti, muted, out gUlti);

            // centre : indication, signal de frappe, messages
            hint = Txt("Indication", root, new Vector2(.5f, 1), new Vector2(0, -400), new Vector2(1700, 120), 42, beat, TextAlignmentOptions.Top, "");
            hint.main.textWrappingMode = hint.red.textWrappingMode = hint.cyan.textWrappingMode = TextWrappingModes.Normal;
            var cue = Rect("Signal", root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, .5f), new Vector2(0, 274), new Vector2(92, 92));
            cueRing = Img("Anneau", cue, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, ring, beat);
            cueBtn = Img("Bouton", cue, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, circle, CuisineArt.Hex("#3a2a06"));
            cueBtn.rectTransform.sizeDelta = new Vector2(-10, -10);
            cueText = Txt("Touche", cue, new Vector2(.5f, .5f), Vector2.zero, new Vector2(92, 92), 38, beat, TextAlignmentOptions.Center, "ESP", new Vector2(.5f, .5f));
            cueLabel = Txt("Maintenant", cue, new Vector2(.5f, 0), new Vector2(0, -10), new Vector2(400, 50), 40, beat, TextAlignmentOptions.Top, "MAINTENANT");
            arrow = Txt("FlecheEau", root, new Vector2(.02f, .42f), Vector2.zero, new Vector2(300, 60), 48, CuisineArt.Hex("#7cc8ff"), TextAlignmentOptions.Left, "< EAU", new Vector2(0, .5f));
            arrow.Alpha = 0;
            bigText = Txt("GrosTexte", root, new Vector2(.5f, 1), new Vector2(0, -367), new Vector2(1900, 170), 154, Color.white, TextAlignmentOptions.Top, "");
            bannerTitle = Txt("BanniereTitre", root, new Vector2(.5f, 1), new Vector2(0, -238), new Vector2(1900, 130), 120, Color.white, TextAlignmentOptions.Top, "");
            bannerSub = Txt("BanniereSous", root, new Vector2(.5f, 1), new Vector2(0, -372), new Vector2(1600, 100), 40, CuisineArt.Hex("#e4dfcf"), TextAlignmentOptions.Top, "");
            bannerSub.main.textWrappingMode = bannerSub.red.textWrappingMode = bannerSub.cyan.textWrappingMode = TextWrappingModes.Normal;
            pop = Txt("Pop", root, new Vector2(.5f, .5f), new Vector2(0, -22), new Vector2(1600, 90), 75, Color.white, TextAlignmentOptions.Center, "", new Vector2(.5f, .5f));

            // goutte d'eau au-dessus du savon et balise au-dessus de la flaque
            drop = DropIcon("GoutteSavon", root, .42f, out dropBg, out dropLevel, out dropLine);
            beacon = DropIcon("GoutteFlaque", root, .5f, out _, out beaconFill, out beaconLine);
            beaconFill.fillAmount = 1;

            flash = Img("Eclair", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, Color.clear);
            flash.raycastTarget = false;

            // écran de fin
            var end = Rect("Fin", root, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            endGroup = end.gameObject.AddComponent<CanvasGroup>();
            var bg = Img("Fond", end, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, vignetteSprite, new Color(0, 0, 0, .95f));
            bg.type = Image.Type.Simple;
            Img("Assombrir", end, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, null, new Color(.03f, .05f, .08f, .55f));
            endTitle = Txt("Titre", end, new Vector2(.5f, .5f), new Vector2(0, 330), new Vector2(1800, 120), 110, CuisineArt.Hex("#e3202c"), TextAlignmentOptions.Center, "IL T'A TROUVÉ", new Vector2(.5f, .5f));
            endSub = Txt("SousTitre", end, new Vector2(.5f, .5f), new Vector2(0, 245), new Vector2(1600, 50), 36, muted, TextAlignmentOptions.Center, "", new Vector2(.5f, .5f));
            endScore = Txt("Score", end, new Vector2(.5f, .5f), new Vector2(0, 150), new Vector2(1000, 110), 100, Color.white, TextAlignmentOptions.Center, "0", new Vector2(.5f, .5f));
            endLeft = Txt("Libelles", end, new Vector2(.5f, .5f), new Vector2(-20, 70), new Vector2(560, 260), 36, osd, TextAlignmentOptions.TopRight, "", new Vector2(1, 1));
            endRight = Txt("Valeurs", end, new Vector2(.5f, .5f), new Vector2(20, 70), new Vector2(400, 260), 36, beat, TextAlignmentOptions.TopLeft, "", new Vector2(0, 1));
            var btnImg = Img("Rejouer", end, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -260), new Vector2(260, 70), null, CuisineArt.Hex("#e3202c"));
            againButton = btnImg.gameObject.AddComponent<Button>();
            againButton.targetGraphic = btnImg;
            var bt = Txt("Texte", btnImg.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(260, 70), 44, Color.white, TextAlignmentOptions.Center, "REJOUER", new Vector2(.5f, .5f));
            bt.main.raycastTarget = false;
            endCta = Txt("Appuie", end, new Vector2(.5f, .5f), new Vector2(0, -350), new Vector2(1000, 50), 36, beat, TextAlignmentOptions.Center, "ESPACE OU BOUTON A", new Vector2(.5f, .5f));
        }

        RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        Image Img(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Sprite sp, Color c)
        {
            var r = Rect(name, parent, aMin, aMax, new Vector2(.5f, .5f), pos, size);
            var im = r.gameObject.AddComponent<Image>();
            im.sprite = sp; im.color = c; im.raycastTarget = false;
            return im;
        }

        VhsText Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fs, Color c, TextAlignmentOptions align, string text, Vector2? pivot = null)
        {
            var pv = pivot ?? new Vector2(anchor.x, anchor.y);
            var r = Rect(name, parent, anchor, anchor, pv, pos, size);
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
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
            t.characterSpacing = 0;
            return t;
        }

        VhsText Gauge(RectTransform parent, string label, int row, Sprite fill, Color labelCol, out Image fillImg)
        {
            var r = Rect("Jauge" + label, parent, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, row * 40), new Vector2(0, 34));
            var l = Txt("Libelle", r, new Vector2(0, .5f), Vector2.zero, new Vector2(110, 34), 31, labelCol, TextAlignmentOptions.Left, label, new Vector2(0, .5f));
            var bg = Img("Fond", r, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(60, 0), new Vector2(-120, 21), null, new Color(1, 1, 1, .07f));
            fillImg = Img("Remplissage", bg.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, fill, Color.white);
            fillImg.type = Image.Type.Filled; fillImg.fillMethod = Image.FillMethod.Horizontal; fillImg.fillOrigin = 0; fillImg.fillAmount = 0;
            return l;
        }

        RectTransform DropIcon(string name, RectTransform parent, float scale, out Image bg, out Image level, out Image line)
        {
            var r = Rect(name, parent, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(64, 84) * scale * 1.6f);
            bg = Img("Fond", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, dropFill, new Color(10 / 255f, 20 / 255f, 30 / 255f, .55f));
            level = Img("Niveau", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, dropFill, CuisineArt.Hex("#4fb2ff"));
            level.type = Image.Type.Filled; level.fillMethod = Image.FillMethod.Vertical; level.fillOrigin = 0;
            line = Img("Contour", r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, dropOutline, CuisineArt.Hex("#dff2ff"));
            return r;
        }
    }
}
