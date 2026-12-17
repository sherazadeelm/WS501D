using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // La partition, en bas de l'écran : une cassette en pixel art. La bande défile de droite à gauche entre les deux bobines
    // et apporte les gouttes vers la cible (les crochets de mise au point d'un caméscope), 3 temps à l'avance :
    // on frappe quand la goutte passe sous le trait. Pendant qu'il regarde, la bande passe au rouge et apporte ses pas.
    // Au centre : le message « NE BOUGE PLUS ». Construite au lancement, sous l'interface existante : rien à régler dans la scène.
    // Maquette : Screenshots/apercus/maquette_v2_cassette.html
    public class PatternHud : MonoBehaviour
    {
        // ---- la cassette, en pixels rétro (×4 à l'écran)
        const int LW = 210, LH = 42, DY = 7;                       // DY : place de la pile du décompte, au-dessus de la cassette
        const int ReelL = 11, ReelR = 198, ReelY = DY + 17, ReelRadius = 10;
        const int T0X = 22, T1X = 187, TY0 = DY + 11, TY1 = DY + 23;
        const int Target = 42, NoteY = DY + 13, BodyY = DY + 14;
        const float Ahead = 3f, Pxb = (T1X - Target) / Ahead;      // 3 temps visibles avant la cible
        const float BottomY = 146;                                  // bas de la cassette, depuis le bas de l'écran
        const int ReelFrames = 6;                                   // 3 rayons : 120° en 6 images

        static readonly Color White = CuisineArt.Hex("#f4f1e8"), Cream = CuisineArt.Hex("#d9d2c0"), Gold = CuisineArt.Hex("#f2c94c"),
                              StepRed = CuisineArt.Hex("#ff3a3a"), TickSmall = CuisineArt.Hex("#6d655a"), CellOff = CuisineArt.Hex("#333333");

        // ---- dessins (faits une fois, gardés d'une scène à l'autre)
        static Sprite shellN, shellR, dropW, dropC, dropX, dropG, bodyIdle, bodyHeld, stepR, stepG, stepX, corner, tri, battery, scanline;
        static Sprite[] reelF, starF, ringF, dullF;
        static Sprite missX, missEarly, missLate;

        static readonly string[] DropArt = { "...#....", "...##...", "..####..", ".######.", ".#o#####", "#o######", "#o######", ".######.", "..ssss.." };
        static readonly string[] StepArt = { ".###.", "#####", "#####", "#####", ".###.", ".....", ".###.", "#####", ".###." };

        CuisineGame game;
        RectTransform bar, notesBack, notesFront;
        Image shell, headLine, headTri;
        readonly Image[] reels = new Image[2], corners = new Image[4], cells = new Image[4];
        RectTransform batteryRoot;
        readonly List<Image> ticks = new List<Image>();
        TextMeshProUGUI watch;

        // tuto : le bouton de la borne, au-dessus de la cible, qui s'enfonce quand il faut appuyer
        TextMeshProUGUI coachText;
        bool coaching, coachSteps, stepsShown;
        public void Coach(bool on) => coaching = on;

        // résultat d'une frappe, dessiné sur la cible (à la place des mots PARFAIT, BIEN, COUIC…)
        public enum Result { Perfect, Good, Dull, Early, Late, Miss }
        const float FxTime = .45f;
        Image fx;
        Result fxKind;
        float fxAt = -9;

        // une note à l'écran : la goutte (ou l'empreinte) et le filet d'une note longue
        class View { public Image head, body; }
        readonly List<View> views = new List<View>();

        // le message du centre (il arrive, ne bouge plus…) : prioritaire sur tous les autres
        public bool WatchShowing => watch && watch.text.Length > 0;

        public void Init(CuisineGame g)
        {
            game = g;
            MakeSprites();
            var root = (RectTransform)transform;

            var go = new GameObject("Cassette", typeof(RectTransform));
            bar = (RectTransform)go.transform;
            bar.SetParent(root, false);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0); bar.pivot = new Vector2(.5f, 0);
            bar.anchoredPosition = new Vector2(0, BottomY); bar.sizeDelta = new Vector2(LW, LH) * PixelArt.P;

            shell = PixelArt.Img("Boitier", bar, shellN, Color.white);
            for (int i = 0; i < 2; i++)
            {
                reels[i] = PixelArt.Img(i == 0 ? "BobineGauche" : "BobineDroite", bar, reelF[0], Color.white);
                PixelArt.At(reels[i].rectTransform, (i == 0 ? ReelL : ReelR) - ReelRadius - 1, ReelY - ReelRadius);
            }
            // graduations : deux par demi-temps visible (en haut et en bas de la bande)
            for (int i = 0; i < 2 * (int)(Ahead * 2 + 8); i++) ticks.Add(PixelArt.Img("Graduation", bar, null, Cream));
            notesBack = Layer("Filets"); notesFront = Layer("Gouttes");

            headLine = PixelArt.Img("Trait", bar, null, White);
            PixelArt.At(headLine.rectTransform, Target, TY0 - 1); PixelArt.Size(headLine.rectTransform, 1, TY1 - TY0 + 2);
            headTri = PixelArt.Img("Triangle", bar, tri, White);
            PixelArt.At(headTri.rectTransform, Target - 2, TY0 - 5);
            for (int i = 0; i < 4; i++)
            {
                corners[i] = PixelArt.Img("Crochet", bar, corner, Cream);
                corners[i].rectTransform.localScale = new Vector3(i % 2 == 0 ? 1 : -1, i < 2 ? 1 : -1, 1);
            }

            // pile du caméscope : le décompte, une case de plus à chaque tic
            var b = PixelArt.Img("Pile", bar, battery, Color.white);
            batteryRoot = b.rectTransform;
            PixelArt.At(batteryRoot, Target - 10, 0);
            for (int i = 0; i < 4; i++)
            {
                cells[i] = PixelArt.Img("Case", batteryRoot, null, White);
                PixelArt.At(cells[i].rectTransform, 3 + i * 4, 2); PixelArt.Size(cells[i].rectTransform, 3, 3);
            }

            fx = PixelArt.Img("Resultat", bar, starF[0], Color.white);
            PixelArt.At(fx.rectTransform, Target - 15, DY + 17 - 14);
            fx.gameObject.SetActive(false);

            // lignes de balayage par-dessus la cassette (une ligne sombre sur quatre)
            var scan = PixelArt.Img("Balayage", bar, scanline, Color.white);
            scan.type = Image.Type.Tiled;
            PixelArt.At(scan.rectTransform, 0, DY); scan.rectTransform.sizeDelta = new Vector2(LW, LH - DY) * PixelArt.P;

            bar.gameObject.SetActive(false);

            coachText = Text("Tuto", root, g.hud.font, 64, TextAlignmentOptions.Bottom, new Vector2(.5f, 0), Vector2.zero, new Vector2(200, 90));
            coachText.text = "";

            watch = Text("NeBougePlus", root, g.hud.font, 92, TextAlignmentOptions.Center, new Vector2(.5f, 1), new Vector2(0, -300), new Vector2(1800, 120));
            watch.color = StepRed;
            TitleFont.Use(watch);
            watch.text = "";
        }

        RectTransform Layer(string name)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(bar, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        void LateUpdate()
        {
            if (game == null) return;
            double t = game.clock.Now;
            var e = game.echo;
            var d = game.director;
            bool play = game.phase == CuisineGame.Phase.Play;

            // ---- surveillance
            if (play && d.WatchActive(t))
            {
                bool warn = d.WatchWarning(t);
                watch.text = warn ? "IL ARRIVE…" : d.watchCaught ? "IL T'A VU" : game.soap.Hidden ? "CACHÉ" : "NE BOUGE PLUS";
                watch.fontSize = warn ? 72 : 92;
                watch.color = warn ? CuisineArt.Hex("#ff9a7a") : StepRed;
                watch.alpha = warn && Mathf.FloorToInt(Time.time * 4) % 2 == 0 ? .35f : 1;
            }
            else watch.text = "";

            var ks = game.steps;
            bool steps = play && ks != null && ks.Active && d.WatchActive(t);
            if (!steps) stepsShown = false;
            bool pattern = !steps && play && game.usePatterns && e != null && e.Active;
            bar.gameObject.SetActive(steps || pattern);
            if (!steps && !pattern) { coachText.text = ""; return; }

            double beat = (t - game.clock.T0) / game.Spb;
            Spin(beat);
            ShowResult();
            if (steps) ShowSteps(ks, t, beat);
            else ShowPattern(e, t);
        }

        // ---------------- motif de la tache ----------------
        void ShowPattern(EchoRunner e, double t)
        {
            Use(e.notes.Count);
            double b = e.BeatIn(t), w = e.Window;
            Tape(false, b);

            double next = double.MaxValue;
            bool press = false;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (i >= e.notes.Count) { Hide(v); continue; }
                var s = e.notes[i];
                if (s.held && !s.judged) press = true;
                float x = Target + (float)(s.n.o - b) * Pxb;
                bool hold = s.n.h > 0;
                if (!s.judged && !s.held && s.n.o - b > -.1) next = System.Math.Min(next, s.n.o - b);

                // une note réussie disparaît dans la cible ; une note ratée continue sa route, éteinte
                if (s.judged && s.ok) { Hide(v); continue; }
                bool held = s.held && !s.judged;
                if (hold && !s.judged)
                {
                    float x2 = Mathf.Min(T1X - 1, x + s.n.h * Pxb), xs = Mathf.Max(T0X, held ? Target : x);
                    Body(v, xs, x2, held);
                }
                else v.body.gameObject.SetActive(false);
                if (held) { v.head.gameObject.SetActive(false); continue; }
                bool due = !s.judged && System.Math.Abs(t - e.NoteTime(s)) <= w;
                Head(v, x, s.judged ? dropX : due ? dropC : e.stain.dried ? dropG : dropW, 8, false);   // sang séché : gouttes dorées
                if (due) press = true;
            }
            Aim(next, false);
            Battery(b < 0 ? 5 - Mathf.CeilToInt((float)-b) : -1, White);
            ShowCoach(coaching && b >= -.25, press);
        }

        // ---------------- ses pas, pendant qu'il regarde ----------------
        void ShowSteps(KillerSteps ks, double t, double beat)
        {
            Use(ks.steps.Count);
            Tape(true, beat);
            double w = game.clock.windowMs / 1000.0 * 1.2, next = double.MaxValue;
            bool press = false;
            // la première fois qu'il passe : le bouton s'enfonce sur chacun de ses pas
            if (!stepsShown) { stepsShown = true; coachSteps = CuisineGame.Learn("stepsTuto"); }
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (i >= ks.steps.Count) { Hide(v); continue; }
                var s = ks.steps[i];
                double st = ks.StepTime(s);
                bool past = t > st + w;
                if (!s.used && !past) next = System.Math.Min(next, s.beat - beat);
                if (!s.used && System.Math.Abs(t - st) <= w) press = true;
                v.body.gameObject.SetActive(false);
                // un pas couvert devient doré ; un pas passé sans frotter s'éteint ; l'empreinte alterne gauche / droite
                Head(v, Target + (float)(s.beat - beat) * Pxb, s.used ? stepG : past ? stepX : stepR, 5, i % 2 == 1);
            }
            Aim(next, true);
            double pre = ks.FromBeat - beat;
            Battery(pre > 0 ? 5 - Mathf.CeilToInt((float)pre) : -1, StepRed);
            ShowCoach(coachSteps && pre <= .25, press);
        }

        void ShowCoach(bool on, bool press)
        {
            coachText.text = on ? Pad.Button(Pad.ScrubButton) : "";
            if (!on) return;
            // au-dessus de la cible (là où la pile du décompte s'affichait), enfoncé de 2 pixels quand il faut appuyer
            // le bouton allumé est en bas à gauche du bloc des 6 boutons : on décale le bloc pour le poser sur la cible
            float x = (Target + .5f - LW / 2f) * PixelArt.P + 45;
            coachText.rectTransform.anchoredPosition = new Vector2(x, BottomY + LH * PixelArt.P - (press ? 8 : 0));
            coachText.color = press ? Gold : White;
        }

        // ---------------- résultat d'une frappe ----------------
        // éclat doré = parfait, anneau blanc = bien, anneau terne = ne compte pas (sang séché),
        // croix orange = raté, avec une flèche ‹ trop tôt ou › trop tard
        public void Judge(Result r) { fxKind = r; fxAt = Time.time; }

        void ShowResult()
        {
            float a = (Time.time - fxAt) / FxTime;
            fx.gameObject.SetActive(a >= 0 && a < 1);
            if (a < 0 || a >= 1) return;
            int f = Mathf.Min(2, (int)(a * 3));
            var s = fxKind switch
            {
                Result.Perfect => starF[f], Result.Good => ringF[f], Result.Dull => dullF[f],
                Result.Early => missEarly, Result.Late => missLate, _ => missX,
            };
            if (fx.sprite != s) fx.sprite = s;
            fx.color = new Color(1, 1, 1, 1 - a * a);
        }

        // ---------------- pièces de la cassette ----------------
        // bobines : un quart de tour par temps (la droite un peu moins vite : elle est plus pleine)
        void Spin(double beat)
        {
            for (int i = 0; i < 2; i++)
            {
                double turns = beat * .25 * (i == 0 ? 1 : .8);
                int f = (int)(((turns * 3 % 1) + 1) % 1 * ReelFrames) % ReelFrames;
                reels[i].sprite = reelF[f];
            }
        }

        // la bande (rouge pendant qu'il regarde) et ses graduations, qui défilent avec elle
        void Tape(bool red, double b)
        {
            shell.sprite = red ? shellR : shellN;
            headLine.color = headTri.color = red ? StepRed : White;
            int n = 0;
            for (int k = (int)System.Math.Floor(b * 2) - 2; k <= (b + Ahead + 1) * 2 && n + 1 < ticks.Count; k++)
            {
                float x = Mathf.Round(Target + (float)(k / 2.0 - b) * Pxb);
                if (x < T0X || x >= T1X) continue;
                bool big = k % 2 == 0;
                int h = big ? 2 : 1;
                for (int side = 0; side < 2; side++)
                {
                    var im = ticks[n++];
                    im.gameObject.SetActive(true);
                    im.color = big ? Cream : TickSmall;
                    PixelArt.At(im.rectTransform, x, side == 0 ? TY0 : TY1 - h);
                    PixelArt.Size(im.rectTransform, 1, h);
                }
            }
            for (; n < ticks.Count; n++) ticks[n].gameObject.SetActive(false);
        }

        // crochets de mise au point : ouverts, ils se referment sur la prochaine note pendant le dernier temps
        void Aim(double next, bool red)
        {
            float o = next <= 1 ? Mathf.Clamp01((float)next) : 1;
            Color c = red ? StepRed : next <= 1 ? Gold : Cream;
            int w = Mathf.RoundToInt(6 + o * 7), h = Mathf.RoundToInt(6 + o * 4), cy = DY + 17;
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, bottom = i >= 2;
                // un crochet retourné pivote sur son coin haut gauche : on le décale d'un pixel
                float x = right ? Target + w + 1 : Target - w, y = bottom ? cy + h + 1 : cy - h;
                corners[i].color = c;
                PixelArt.At(corners[i].rectTransform, x, y);
            }
        }

        // pile : lit = nombre de cases allumées (−1 = cachée)
        void Battery(int lit, Color c)
        {
            batteryRoot.gameObject.SetActive(lit >= 0);
            for (int i = 0; i < 4; i++) cells[i].color = i < lit ? c : CellOff;
        }

        void Use(int count)
        {
            while (views.Count < count)
            {
                var v = new View { body = PixelArt.Img("Filet", notesBack, bodyIdle, Color.white), head = PixelArt.Img("Goutte", notesFront, dropW, Color.white) };
                v.body.type = Image.Type.Tiled; v.body.pixelsPerUnitMultiplier = 1f / PixelArt.P;
                views.Add(v);
            }
        }

        static void Hide(View v) { v.head.gameObject.SetActive(false); v.body.gameObject.SetActive(false); }

        // la goutte (ou l'empreinte), centrée sur x ; elle apparaît en fondu à l'entrée de la bande
        void Head(View v, float x, Sprite s, int artW, bool flip)
        {
            var im = v.head;
            bool on = x > T0X + artW / 2f && x < T1X - artW / 2f;
            im.gameObject.SetActive(on);
            if (!on) return;
            if (im.sprite != s) { im.sprite = s; im.rectTransform.sizeDelta = s.rect.size * PixelArt.P; }
            im.color = new Color(1, 1, 1, Mathf.Clamp01((T1X - artW / 2f - x) / 10f));
            float left = Mathf.Round(x) - artW / 2 - 1;
            im.rectTransform.localScale = new Vector3(flip ? -1 : 1, 1, 1);
            PixelArt.At(im.rectTransform, flip ? left + s.rect.width : left, NoteY);
        }

        // le filet d'eau d'une note longue, de xs à x2 ; il s'éclaire pendant qu'on tient
        void Body(View v, float xs, float x2, bool held)
        {
            var im = v.body;
            bool on = x2 - xs >= 1 && xs < T1X;
            im.gameObject.SetActive(on);
            if (!on) return;
            im.sprite = held ? bodyHeld : bodyIdle;
            im.color = new Color(1, 1, 1, Mathf.Clamp01((T1X - xs) / 10f));
            PixelArt.At(im.rectTransform, xs, BodyY);
            PixelArt.Size(im.rectTransform, Mathf.Round(x2) - Mathf.Round(xs), 6);
        }

        // ---------------- dessins ----------------
        static void MakeSprites()
        {
            if (shellN) return;
            shellN = Shell(false); shellR = Shell(true);

            dropW = PixelArt.Art("GoutteBlanche", DropArt, PixelArt.Pal(('#', "#f4f1e8"), ('o', "#ffffff"), ('s', "#9b9384")));
            dropC = PixelArt.Art("GoutteBleue", DropArt, PixelArt.Pal(('#', "#6fdcff"), ('o', "#d8f6ff"), ('s', "#2f8fc0")));
            dropG = PixelArt.Art("GoutteSechee", DropArt, PixelArt.Pal(('#', "#f2c94c"), ('o', "#fff1a8"), ('s', "#a8801a")));
            dropX = PixelArt.Art("GoutteRatee", DropArt, PixelArt.Pal(('#', "#7a2a2e"), ('o', "#a84a4a"), ('s', "#4a1416")));
            stepR = PixelArt.Art("PasRouge", StepArt, PixelArt.Pal(('#', "#ff3a3a")));
            stepG = PixelArt.Art("PasDore", StepArt, PixelArt.Pal(('#', "#f2c94c")));
            stepX = PixelArt.Art("PasEteint", StepArt, PixelArt.Pal(('#', "#8a1420")));
            bodyIdle = Body(CuisineArt.Hex("#d8f6ff"), CuisineArt.Hex("#2f8fc0"), CuisineArt.Hex("#2f8fc0"));
            bodyHeld = Body(CuisineArt.Hex("#ffffff"), CuisineArt.Hex("#bfe6ff"), CuisineArt.Hex("#bfe6ff"));
            var w = PixelArt.Pal(('#', "#ffffff"));
            corner = PixelArt.Art("Crochet", new[] { "###", "#..", "#.." }, w, false);
            tri = PixelArt.Art("Triangle", new[] { "#####", ".###.", "..#.." }, w, false);

            var p = new PixelArt.Painter(22, 7);
            p.Box(1, 0, 19, 7, Color.white); p.Box(2, 1, 17, 5, Color.black); p.Box(20, 2, 1, 3, Color.white);
            p.Fringe();
            battery = p.ToSprite("Pile");

            var sc = new PixelArt.Painter(1, 4);
            sc.Px(0, 3, new Color(0, 0, 0, .28f));
            scanline = sc.ToSprite("Balayage", true);

            starF = new Sprite[3]; ringF = new Sprite[3]; dullF = new Sprite[3];
            for (int f = 0; f < 3; f++)
            {
                int r = 5 + f * 4;
                starF[f] = Star(r, CuisineArt.Hex(f == 0 ? "#fff1a8" : "#f2c94c"));
                ringF[f] = Ring(r, CuisineArt.Hex("#f4f1e8"));
                dullF[f] = Ring(r, CuisineArt.Hex("#8a6a60"));
            }
            missX = Miss(0); missEarly = Miss(-1); missLate = Miss(1);

            reelF = new Sprite[ReelFrames];
            for (int f = 0; f < ReelFrames; f++) reelF[f] = Reel(f / (float)ReelFrames * Mathf.PI * 2 / 3);
        }

        // les résultats : une image de 31×29 pixels centrée sur la cible (marge du décalage comprise)
        static PixelArt.Painter FxPainter() => new PixelArt.Painter(31, 29);
        const int FxC = 15, FyC = 14;

        static Sprite Star(int r, Color c)
        {
            var p = FxPainter();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                for (int i = r - 3; i <= r; i++) p.Px(FxC + dx * i, FyC + dy * i, c);
            foreach (var (dx, dy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
                for (int i = r - 4; i <= r - 3; i++) p.Px(FxC + dx * i, FyC + dy * i, c);
            p.Fringe();
            return p.ToSprite("Parfait");
        }

        static Sprite Ring(int r, Color c)
        {
            var p = FxPainter();
            for (int k = 0; k < 48; k++)
            {
                float an = k / 48f * Mathf.PI * 2;
                p.Px(FxC + Mathf.RoundToInt(Mathf.Cos(an) * r), FyC + Mathf.RoundToInt(Mathf.Sin(an) * r * .8f), c);
            }
            p.Fringe();
            return p.ToSprite("Bien");
        }

        // une croix ; side = −1 : flèche ‹ à gauche (trop tôt), 1 : flèche › à droite (trop tard)
        static Sprite Miss(int side)
        {
            var p = FxPainter();
            Color c = CuisineArt.Hex("#ff9a3c");
            for (int i = -3; i <= 3; i++) { p.Px(FxC + i, FyC + i, c); p.Px(FxC + i, FyC - i, c); }
            if (side != 0)
                for (int i = 0; i < 3; i++)
                {
                    int x = FxC + side * (7 + i);
                    p.Px(x, FyC - 2 + i, c); p.Px(x, FyC + 2 - i, c);
                }
            p.Fringe();
            return p.ToSprite("Rate");
        }

        // boîtier de la cassette et bande (rouge pendant qu'il regarde)
        static Sprite Shell(bool red)
        {
            var p = new PixelArt.Painter(LW, LH);
            Color body = CuisineArt.Hex("#0f0a08");
            p.Box(1, DY + 2, LW - 2, 30, body); p.Box(2, DY + 1, LW - 4, 32, body);
            p.Box(2, DY + 1, LW - 4, 1, CuisineArt.Hex("#5a4e44")); p.Box(2, DY + 32, LW - 4, 1, CuisineArt.Hex("#3a302a"));
            p.Box(1, DY + 2, 1, 30, CuisineArt.Hex("#4a3f37")); p.Box(LW - 2, DY + 2, 1, 30, CuisineArt.Hex("#3a302a"));
            foreach (int x in new[] { 26, LW - 27 }) { p.Px(x, DY + 4, CuisineArt.Hex("#7a6c60")); p.Px(x, DY + 29, CuisineArt.Hex("#7a6c60")); }
            p.Box(T0X + 30, DY + 27, T1X - T0X - 60, 3, CuisineArt.Hex("#1c1411")); p.Box(T0X + 30, DY + 4, T1X - T0X - 60, 3, CuisineArt.Hex("#1c1411"));
            p.Box(T0X, TY0, T1X - T0X, TY1 - TY0, CuisineArt.Hex(red ? "#2a0a0e" : "#2a1d18"));
            p.Box(T0X, TY0 + 1, T1X - T0X, 1, CuisineArt.Hex(red ? "#3d1015" : "#3b2a22"));
            p.Box(T0X, TY1 - 2, T1X - T0X, 1, CuisineArt.Hex(red ? "#14040a" : "#170f0c"));
            p.Box(T0X, TY0 - 1, T1X - T0X, 1, CuisineArt.Hex("#8a7a6c")); p.Box(T0X, TY1, T1X - T0X, 1, CuisineArt.Hex("#8a7a6c"));
            p.Fringe();
            return p.ToSprite(red ? "CassetteRouge" : "Cassette");
        }

        // filet d'une note longue : un motif tramé de 2×6 pixels, répété
        static Sprite Body(Color top, Color dots, Color bottom)
        {
            var p = new PixelArt.Painter(2, 6);
            for (int x = 0; x < 2; x++) { p.Px(x, 0, top); p.Px(x, 5, bottom); }
            for (int y = 1; y < 5; y++) for (int x = 0; x < 2; x++) if ((x + y) % 2 == 0) p.Px(x, y, dots);
            return p.ToSprite("Filet", true);
        }

        // bobine : un disque, un moyeu et trois rayons, tournés de « ang »
        static Sprite Reel(float ang)
        {
            int r = ReelRadius;
            var p = new PixelArt.Painter(2 * r + 3, 2 * r + 1);
            Color rim = CuisineArt.Hex("#6d655a"), tape = CuisineArt.Hex("#170f0c"), hub = CuisineArt.Hex("#1a1411"), light = CuisineArt.Hex("#c9c1b0");
            float third = Mathf.PI * 2 / 3;
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    float d = Mathf.Sqrt(x * x + y * y);
                    if (d > r + .3f) continue;
                    Color c = d > r - 1.2f ? rim : d > 4.5f ? tape : light;
                    if (d > 2 && d <= 4.5f) c = hub;
                    float a = Mathf.Atan2(y, x) - ang, k = ((a % third) + third) % third;
                    if (d > 4.5f && d < r - 1.2f && (k < .22f || k > third - .22f)) c = rim;
                    if (d <= 2) c = light;
                    p.Px(x + r + 1, y + r, c);
                }
            p.Fringe();
            return p.ToSprite("Bobine");
        }

        static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
            t.characterSpacing = 4;
            return t;
        }
    }
}
