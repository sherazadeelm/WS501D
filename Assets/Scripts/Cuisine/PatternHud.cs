using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // La partition, en bas de l'écran : une mini barre sombre où les gouttes arrivent de la droite, 4 temps à l'avance,
    // jusqu'au petit trait (la cible). Des graduations défilent avec elles (une par temps, plus haute au début de chaque mesure)
    // et un décompte 4, 3, 2, 1 s'affiche au-dessus du trait avant chaque motif.
    // On frappe quand la goutte touche le trait. Une couleur = une seule chose : bleu = l'eau (toi), rouge = le tueur
    // (ses pas, pendant qu'il regarde) ; le résultat d'une frappe s'affiche un instant sur le trait.
    // Au centre : le message « NE BOUGE PLUS ». Construite au lancement, sous l'interface existante : rien à régler dans la scène.
    // Maquette : Screenshots/apercus/maquette_v3_gouttes.html
    public class PatternHud : MonoBehaviour
    {
        // ---- en pixels rétro (×4 à l'écran)
        const int DY = 7;                                           // place des carrés du décompte, au-dessus du trait
        const int Target = 12, T0X = 0;                             // le trait ; à gauche, la place où s'éteignent les notes ratées
        const float Ahead = 4f, Pxb = 48f;                          // 4 temps visibles, 48 pixels rétro par temps
        const int T1X = Target + (int)(Ahead * Pxb);
        const int LW = T1X + 10, LH = DY + 26;
        const int TY0 = DY + 11, TY1 = DY + 23, NoteY = DY + 13, BodyY = DY + 14;
        const int StripY0 = NoteY - 2, StripY1 = NoteY + 12;       // la mini barre, autour des gouttes
        const float BottomY = 146;                                  // bas de la partition, depuis le bas de l'écran

        static readonly Color White = CuisineArt.Hex("#f4f1e8"), Gold = CuisineArt.Hex("#f1eeea"),
                              StepRed = CuisineArt.Hex("#ff3a3a"), ShadowC = new Color(0, 0, 0, .75f);

        // ---- dessins (faits une fois, gardés d'une scène à l'autre)
        static Sprite drop, bodyIdle, bodyHeld, step, tri;
        static Sprite[] starF, ringF, dullF;
        static Sprite missX, missEarly, missLate;

        static readonly string[] DropArt = { "...#....", "...##...", "..####..", ".######.", ".#o#####", "#o######", "#o######", ".######.", "..ssss.." };
        static readonly string[] StepArt = { ".###.", "#####", "#####", "#####", ".s#s.", ".....", ".###.", "#####", ".sss." };

        CuisineGame game;
        RectTransform bar, notesBack, notesFront;
        Image headLine, headShadow, headTri;
        readonly List<Image> ticks = new List<Image>();
        TextMeshProUGUI count;
        int countShown = -1;
        float countAt;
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

            var go = new GameObject("Partition", typeof(RectTransform));
            bar = (RectTransform)go.transform;
            bar.SetParent(root, false);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0); bar.pivot = new Vector2(.5f, 0);
            bar.anchoredPosition = new Vector2(0, BottomY); bar.sizeDelta = new Vector2(LW, LH) * PixelArt.P;

            // la mini barre : une bande sombre sous les gouttes, bordée d'un filet clair en haut et en bas
            var strip = PixelArt.Img("Barre", bar, null, new Color(0, 0, 0, .5f));
            PixelArt.At(strip.rectTransform, T0X, StripY0); PixelArt.Size(strip.rectTransform, T1X - T0X, StripY1 - StripY0);
            foreach (int y in new[] { StripY0, StripY1 - 1 })
            {
                var edge = PixelArt.Img("Bord", bar, null, new Color(.9f, .85f, .76f, .35f));
                PixelArt.At(edge.rectTransform, T0X, y); PixelArt.Size(edge.rectTransform, T1X - T0X, 1);
            }
            for (int i = 0; i < (int)Ahead + 3; i++) ticks.Add(PixelArt.Img("Graduation", bar, null, Color.white));
            notesBack = Layer("Filets"); notesFront = Layer("Gouttes");

            // le trait : un pixel de large, avec son ombre, et un petit triangle au-dessus
            headShadow = PixelArt.Img("TraitOmbre", bar, null, ShadowC);
            PixelArt.At(headShadow.rectTransform, Target + 1, TY0 - 1); PixelArt.Size(headShadow.rectTransform, 1, TY1 - TY0 + 3);
            headLine = PixelArt.Img("Trait", bar, null, White);
            PixelArt.At(headLine.rectTransform, Target, TY0 - 2); PixelArt.Size(headLine.rectTransform, 1, TY1 - TY0 + 3);
            headTri = PixelArt.Img("Triangle", bar, tri, White);
            PixelArt.At(headTri.rectTransform, Target - 3, TY0 - 5);

            // décompte : le chiffre (4, 3, 2, 1) au-dessus du trait, qui saute sur chaque temps
            count = Text("Decompte", bar, g.hud.font, 64, TextAlignmentOptions.Bottom, new Vector2(0, 1), Vector2.zero, new Vector2(120, 80));
            count.rectTransform.pivot = new Vector2(.5f, 0);   // posé sur le triangle, centré sur le trait (il grossit depuis là)
            count.rectTransform.anchoredPosition = new Vector2((Target + .5f) * PixelArt.P, -(TY0 - 6) * PixelArt.P);
            count.text = "";

            fx = PixelArt.Img("Resultat", bar, starF[0], Color.white);
            PixelArt.At(fx.rectTransform, Target - 15, DY + 17 - 14);
            fx.gameObject.SetActive(false);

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
            ShowResult();
            if (steps) ShowSteps(ks, t, beat);
            else ShowPattern(e, t);
        }

        // ---------------- motif de la tache ----------------
        void ShowPattern(EchoRunner e, double t)
        {
            Use(e.notes.Count);
            double b = e.BeatIn(t), w = e.Window;

            bool press = false;
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i];
                if (i >= e.notes.Count) { Hide(v); continue; }
                var s = e.notes[i];
                if (s.held && !s.judged) press = true;
                float x = Target + (float)(s.n.o - b) * Pxb;
                bool hold = s.n.h > 0;

                // une note réussie éclate dans la cible ; une note ratée continue sa route, à demi effacée
                if (s.judged && s.ok) { Hide(v); continue; }
                bool held = s.held && !s.judged;
                float a = s.judged ? .35f : 1;
                if (hold && !s.judged)
                {
                    float x2 = Mathf.Min(T1X - 1, x + s.n.h * Pxb), xs = Mathf.Max(T0X, held ? Target : x);
                    Body(v, xs, x2, held);
                }
                else v.body.gameObject.SetActive(false);
                if (held) { v.head.gameObject.SetActive(false); continue; }
                if (!s.judged && System.Math.Abs(t - e.NoteTime(s)) <= w) press = true;
                Head(v, x, drop, 8, false, a);
            }
            Ticks(b, 0);
            Countdown(b, White);
            ShowCoach(coaching && b >= -.25, press);
        }

        // ---------------- ses pas, pendant qu'il regarde ----------------
        void ShowSteps(KillerSteps ks, double t, double beat)
        {
            Use(ks.steps.Count);
            double w = game.clock.windowMs / 1000.0 * 1.2;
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
                if (!s.used && System.Math.Abs(t - st) <= w) press = true;
                v.body.gameObject.SetActive(false);
                // un pas couvert disparaît (le résultat éclate sur le trait) ; un pas passé sans frotter continue, à demi effacé ;
                // l'empreinte alterne gauche / droite
                if (s.used) { v.head.gameObject.SetActive(false); continue; }
                Head(v, Target + (float)(s.beat - beat) * Pxb, step, 5, i % 2 == 1, past ? .35f : 1);
            }
            double pre = ks.FromBeat - beat;
            Ticks(beat, 0);
            Countdown(-pre, StepRed);
            ShowCoach(coachSteps && pre <= .25, press);
        }

        void ShowCoach(bool on, bool press)
        {
            coachText.text = on ? Pad.Button(Pad.ScrubButton) : "";
            if (!on) return;
            // au-dessus de la cible, enfoncé de 2 pixels quand il faut appuyer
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

        // décompte : b = position en temps par rapport au départ (négatif avant) ; 4, 3, 2, 1 pendant les 4 derniers temps
        void Countdown(double b, Color c)
        {
            int n = b < 0 && b >= -4 ? Mathf.CeilToInt((float)-b) : 0;
            if (n != countShown) { countShown = n; countAt = Time.time; count.text = n > 0 ? n.ToString() : ""; }
            if (n == 0) return;
            float k = Mathf.Clamp01((Time.time - countAt) / .18f);
            count.color = c;
            count.rectTransform.localScale = Vector3.one * (1.35f - .35f * k);   // il saute sur le temps, puis se pose
        }

        // graduations de la mini barre : une par temps, qui défilent avec les gouttes ; plus haute et plus claire
        // au début de chaque mesure (b0 : décalage pour que b = 0 tombe sur un début de mesure)
        void Ticks(double b, int b0)
        {
            int n = 0;
            for (int k = (int)System.Math.Floor(b) - 1; k <= b + Ahead + 1 && n < ticks.Count; k++)
            {
                float x = Mathf.Round(Target + (float)(k - b) * Pxb);
                if (x <= T0X || x >= T1X - 1) continue;
                bool barLine = ((k + b0) % 4 + 4) % 4 == 0;
                var im = ticks[n++];
                im.gameObject.SetActive(true);
                im.color = barLine ? new Color(.9f, .85f, .76f, .55f) : new Color(.9f, .85f, .76f, .25f);
                int h = barLine ? StripY1 - StripY0 - 2 : 3;
                PixelArt.At(im.rectTransform, x, StripY1 - 1 - h);
                PixelArt.Size(im.rectTransform, 1, h);
            }
            for (; n < ticks.Count; n++) ticks[n].gameObject.SetActive(false);
        }

        void Use(int count)
        {
            while (views.Count < count)
            {
                var v = new View { body = PixelArt.Img("Filet", notesBack, bodyIdle, Color.white), head = PixelArt.Img("Goutte", notesFront, drop, Color.white) };
                v.body.type = Image.Type.Tiled; v.body.pixelsPerUnitMultiplier = 1f / PixelArt.P;
                views.Add(v);
            }
        }

        static void Hide(View v) { v.head.gameObject.SetActive(false); v.body.gameObject.SetActive(false); }

        // la goutte (ou l'empreinte), centrée sur x ; elle apparaît en fondu au bout de la piste (alpha : à demi effacée si ratée)
        void Head(View v, float x, Sprite s, int artW, bool flip, float alpha)
        {
            var im = v.head;
            bool on = x > T0X + artW / 2f && x < T1X - artW / 2f;
            im.gameObject.SetActive(on);
            if (!on) return;
            if (im.sprite != s) { im.sprite = s; im.rectTransform.sizeDelta = s.rect.size * PixelArt.P; }
            im.color = new Color(1, 1, 1, alpha * Mathf.Clamp01((T1X - artW / 2f - x) / 10f) * Mathf.Clamp01((x - T0X - artW / 2f) / 6f));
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
            if (drop) return;
            // bleu = l'eau : toutes les gouttes (le sang séché ne change plus leur couleur) ; rouge = le tueur
            drop = PixelArt.ArtShadow("Goutte", DropArt, PixelArt.Pal(('#', "#5bb8ff"), ('o', "#d6f0ff"), ('s', "#2a6fb0")));
            step = PixelArt.ArtShadow("Pas", StepArt, PixelArt.Pal(('#', "#ff4a4a"), ('s', "#8a1020")));
            bodyIdle = Body(CuisineArt.Hex("#2a6fb0"), CuisineArt.Hex("#5bb8ff"), CuisineArt.Hex("#2a6fb0"));
            bodyHeld = Body(CuisineArt.Hex("#5bb8ff"), CuisineArt.Hex("#d6f0ff"), CuisineArt.Hex("#5bb8ff"));
            tri = PixelArt.ArtShadow("Triangle", new[] { "#####", ".###.", "..#.." }, PixelArt.Pal(('#', "#ffffff")));

            starF = new Sprite[3]; ringF = new Sprite[3]; dullF = new Sprite[3];
            for (int f = 0; f < 3; f++)
            {
                int r = 5 + f * 4;
                starF[f] = Star(r, CuisineArt.Hex(f == 0 ? "#ffffff" : "#f1eeea"));
                ringF[f] = Ring(r, CuisineArt.Hex("#f4f1e8"));
                dullF[f] = Ring(r, CuisineArt.Hex("#8a6a60"));
            }
            missX = Miss(0); missEarly = Miss(-1); missLate = Miss(1);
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
            p.Shadow();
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
            p.Shadow();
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
            p.Shadow();
            return p.ToSprite("Rate");
        }

        // filet d'une note longue : un motif tramé de 2×6 pixels, répété (bord foncé en haut et en bas)
        static Sprite Body(Color top, Color dots, Color bottom)
        {
            var p = new PixelArt.Painter(2, 6);
            for (int x = 0; x < 2; x++) { p.Px(x, 0, top); p.Px(x, 5, bottom); }
            for (int y = 1; y < 5; y++) for (int x = 0; x < 2; x++) p.Px(x, y, (x + y) % 2 == 0 ? dots : top);   // plein : il se lit sur le carrelage
            return p.ToSprite("Filet", true);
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
            t.characterSpacing = 0;
            return t;
        }
    }
}
