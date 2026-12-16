using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cuisine
{
    // Partition de la tache (en bas de l'écran) et message « NE BOUGE PLUS » (au centre).
    // Construite au lancement, sous l'interface existante : rien à régler dans la scène.
    public class PatternHud : MonoBehaviour
    {
        CuisineGame game;
        RectTransform panel, track, head;
        Image headLine; TextMeshProUGUI headTri;
        TextMeshProUGUI status, title, watch;
        readonly List<Image> noteImgs = new List<Image>();
        readonly List<TextMeshProUGUI> holdLabels = new List<TextMeshProUGUI>();   // « MAINTIENS » dans chaque note longue (null pour les autres)
        Stain shownFor;
        double shownN0 = double.MinValue;
        // ses pas (pendant la surveillance) : la mesure affichée et les pas qu'elle contient
        double shownStepMeasure = double.MinValue;
        readonly List<KillerSteps.Step> shownSteps = new List<KillerSteps.Step>();
        static readonly Color StepRed = CuisineArt.Hex("#ff3a3a"), StepDim = new Color(1, .23f, .23f, .35f);

        // la barre : une bande de cassette, graduée comme un compteur de magnétoscope
        const float TrackW = 760, TrackH = 48, NoteSize = 28;
        static readonly Color Blue = CuisineArt.Hex("#6fdcff"), Gold = CuisineArt.Hex("#f2c94c"), Red = CuisineArt.Hex("#ff3b4e"),
                              Idle = new Color(1, 1, 1, .5f), IdleLine = new Color(1, 1, 1, .55f), White = CuisineArt.Hex("#f4f1e8");

        public void Init(CuisineGame g)
        {
            game = g;
            var root = (RectTransform)transform;
            var font = g.hud.font;

            panel = Rect("Partition", root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 186), new Vector2(TrackW, 104));
            status = Text("Etat", panel, font, 38, TextAlignmentOptions.BottomLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 8), new Vector2(560, 50));
            title = Text("Motif", panel, font, 26, TextAlignmentOptions.BottomRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, 10), new Vector2(420, 40));
            title.color = CuisineArt.Hex("#b3a99d");
            ShadowText.Add(status); ShadowText.Add(title, 2f);
            track = Rect("Piste", panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, TrackH));
            OsdKit.TapeTrack(track);
            head = OsdKit.Head(track, font, out headLine, out headTri);
            panel.gameObject.SetActive(false);

            watch = Text("NeBougePlus", root, font, 92, TextAlignmentOptions.Center, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -300), new Vector2(1800, 120));
            watch.color = CuisineArt.Hex("#ff3a3a");
            TitleFont.Use(watch);
            watch.text = "";
        }

        void LateUpdate()
        {
            if (game == null) return;
            double t = game.clock.Now;
            var e = game.echo;

            // ---- surveillance
            var d = game.director;
            if (game.phase == CuisineGame.Phase.Play && d.WatchActive(t))
            {
                bool warn = d.WatchWarning(t);
                watch.text = warn ? "IL ARRIVE… ARRÊTE-TOI ET ÉCOUTE" : d.watchCaught ? "IL T'A VU" : game.soap.Hidden ? "CACHÉ… IL NE TE VOIT PAS" : "NE BOUGE PLUS";
                watch.fontSize = warn ? 52 : 92;
                watch.color = warn ? CuisineArt.Hex("#ff9a7a") : CuisineArt.Hex("#ff3a3a");
                watch.alpha = warn && Mathf.FloorToInt(Time.time * 4) % 2 == 0 ? .35f : 1;
            }
            else watch.text = "";

            // ---- ses pas sur la partition (pendant qu'il regarde)
            var ks = game.steps;
            if (game.phase == CuisineGame.Phase.Play && ks != null && ks.Active && d.WatchActive(t))
            {
                panel.gameObject.SetActive(true);
                ShowSteps(ks, d, t);
                return;
            }
            shownStepMeasure = double.MinValue;

            // ---- partition
            bool show = game.usePatterns && e != null && e.Active && game.phase == CuisineGame.Phase.Play;
            panel.gameObject.SetActive(show);
            if (!show) { shownFor = null; return; }
            if (shownFor != e.stain || shownN0 != e.n0) Rebuild(e);

            double b = e.BeatIn(t);
            // appel et réponse : décompte (b < -4), écoute (-4 ≤ b < 0), puis « à toi »
            bool listen = e.Call && b >= -4 && b < 0;
            bool pre = b < 0;
            double cb = e.Call && !listen && pre ? b + 4 : b;   // décompte jusqu'à l'écoute
            status.text = listen ? "ÉCOUTE…" : pre ? "PRÊT… " + Mathf.CeilToInt((float)-cb)
                        : e.Call ? "À TOI ! " + game.hud.scrubLabel + " DE MÉMOIRE" : game.hud.scrubLabel + " AVEC LES GOUTTES";
            status.color = listen ? Blue : pre ? White : Gold;
            track.GetComponent<Image>().color = new Color(0, 0, 0, pre && !listen ? .4f : .62f);
            float hx = Mathf.Clamp01((float)(listen ? b + 4 : b) / 4f);
            head.anchorMin = new Vector2(hx, 0); head.anchorMax = new Vector2(hx, 1);
            HeadColor(listen ? Blue : White);

            double w = e.Window;
            for (int i = 0; i < e.notes.Count && i < noteImgs.Count; i++)
            {
                var s = e.notes[i]; var im = noteImgs[i];
                bool due = !s.judged && !s.held && System.Math.Abs(t - e.NoteTime(s)) <= w;
                // à l'écoute, la note s'allume quand sa goutte tombe
                bool drip = listen && System.Math.Abs(t - e.ListenTime(s)) <= w;
                im.color = s.judged ? (s.ok ? Gold : Red) : s.held ? CuisineArt.Hex("#bfe6ff") : due || drip ? Blue : (pre && !listen ? new Color(1, 1, 1, .1f) : Idle);
                // le mot reste lisible sur la barre claire (tenue, jugée) comme sur la barre sombre (en attente)
                var hl = i < holdLabels.Count ? holdLabels[i] : null;
                if (hl) hl.color = s.judged || s.held || due ? new Color(.04f, .06f, .09f, .95f) : new Color(1, 1, 1, .9f);
            }
        }

        // une mesure de ses pas à la fois : notes rouges, tête de lecture rouge ; un pas couvert devient doré
        void ShowSteps(KillerSteps ks, RoomDirector d, double t)
        {
            double b = ks.BeatIn(t);
            double m = ks.FromBeat + System.Math.Max(0, System.Math.Floor((b - ks.FromBeat) / 4)) * 4;
            if (m != shownStepMeasure) RebuildSteps(ks, m);
            bool pre = b < ks.FromBeat;
            bool safe = game.soap.Hidden || t < game.bubbleUntil;
            status.text = pre ? "ÉCOUTE " + ks.label + "… " + Mathf.CeilToInt((float)(ks.FromBeat - b))
                        : safe ? "CACHÉ · IL NE T'ENTEND PAS" : game.hud.scrubLabel + " SUR " + ks.label;
            status.color = pre ? CuisineArt.Hex("#ff9a7a") : StepRed;
            title.text = "JAMAIS ENTRE";
            track.GetComponent<Image>().color = new Color(.16f, 0, .02f, pre ? .45f : .72f);
            float x = Mathf.Clamp01((float)(b - m) / 4f);
            head.anchorMin = new Vector2(x, 0); head.anchorMax = new Vector2(x, 1);
            HeadColor(StepRed);

            double w = game.clock.windowMs / 1000.0 * 1.2;
            for (int i = 0; i < shownSteps.Count && i < noteImgs.Count; i++)
            {
                var s = shownSteps[i]; double st = ks.StepTime(s);
                bool due = !s.used && System.Math.Abs(t - st) <= w;
                noteImgs[i].color = s.used ? Gold : due ? StepRed : t > st + w ? StepDim : new Color(1, .35f, .35f, .7f);
            }
        }

        void HeadColor(Color c) { headLine.color = c; headTri.color = c; }

        Image Note(string name, float x, float w, float h) => OsdKit.Note(track, x, w, h);

        void Clear() { OsdKit.ClearNotes(noteImgs); holdLabels.Clear(); }

        void RebuildSteps(KillerSteps ks, double m)
        {
            shownStepMeasure = m; shownFor = null; shownN0 = double.MinValue;
            Clear(); shownSteps.Clear();
            foreach (var s in ks.steps)
            {
                if (s.beat < m - .01 || s.beat >= m + 4 - .01) continue;
                float x = (float)(s.beat - m) / 4f;
                noteImgs.Add(Note("Pas", x, NoteSize, NoteSize)); holdLabels.Add(null); shownSteps.Add(s);
            }
            head.SetAsLastSibling();
        }

        void Rebuild(EchoRunner e)
        {
            HeadColor(White);
            shownFor = e.stain; shownN0 = e.n0;
            Clear();
            title.text = (e.stain.dried ? "SANG SÉCHÉ · PARFAIT" : e.pattern.name) + (e.Call ? " · ÉCHO" : e.pattern.HasHold ? " · MAINTIENS" : "");
            foreach (var s in e.notes)
            {
                float x = s.n.o / 4f;
                var im = s.n.h > 0 ? Note("NoteLongue", x, s.n.h / 4f * TrackW - 6, NoteSize - 4) : Note("Note", x, NoteSize, NoteSize);
                var r = im.rectTransform;
                noteImgs.Add(im);
                // note longue : on écrit dedans ce qu'il faut faire
                if (s.n.h > 0)
                {
                    var lbl = Text("Maintiens", r, game.hud.font, 22, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    lbl.rectTransform.pivot = new Vector2(.5f, .5f);
                    lbl.rectTransform.offsetMin = lbl.rectTransform.offsetMax = Vector2.zero;
                    lbl.text = "MAINTIENS"; lbl.color = new Color(1, 1, 1, .9f); lbl.characterSpacing = 2;
                    holdLabels.Add(lbl);
                }
                else holdLabels.Add(null);
            }
            head.SetAsLastSibling();
        }

        static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions align, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 box)
        {
            var r = Rect(name, parent, aMin, aMax, new Vector2(aMin.x, aMin.y), pos, box);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
            t.characterSpacing = 4;
            return t;
        }
    }
}
