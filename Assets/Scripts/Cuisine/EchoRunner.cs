using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Rythme à motifs (repris du proto web) : sur une tache, la première goutte attend au bout de la piste
    // et le bouton de la borne clignote ; le joueur appuie pour lancer, puis un court décompte jusqu'à la mesure suivante,
    // puis le joueur frotte en suivant le motif de la tache. Les gouttes du robinet tombent pile sur chaque note
    // (guide sonore) et la partition s'affiche à l'écran (PatternHud). Tout le motif juste = tache nettoyée d'un coup ;
    // sinon on recommence une mesure plus tard. Chaque motif part sur le premier temps d'une mesure. Les notes longues se tiennent (bouton maintenu).
    public class EchoRunner : MonoBehaviour
    {
        public class NoteState
        {
            public PatternNote n;
            public bool lit, judged, ok, perfect, held;
        }

        public CuisineGame game;

        [HideInInspector] public Stain stain;
        [HideInInspector] public StainPattern pattern;
        [HideInInspector] public double n0;
        // santé de la tache au début de ce passage du motif : un passage trop raté la remet ici
        float hpAtStart;
        // part de PARFAIT dans la fenêtre (le reste est BIEN), et ce qu'enlève un BIEN par rapport à un PARFAIT
        public const float PerfectPart = .42f, GoodDamage = .5f;
        [HideInInspector] public bool done;
        // prêt : le savon est sur la tache, le motif attend que le joueur appuie pour partir
        [HideInInspector] public bool Armed;
        double armedAt;
        public double ArmedAt => armedAt;
        public readonly List<NoteState> notes = new List<NoteState>();

        public bool Active => stain != null;
        double Spb => game.Spb;
        double T0 => game.clock.T0;
        double W => game.clock.windowMs / 1000.0;
        public double Window => W;
        public double NoteTime(NoteState s) => T0 + (n0 + s.n.o) * Spb;
        public double StartTime => T0 + n0 * Spb;
        // position dans la mesure jouée, en temps (négatif pendant le décompte)
        public double BeatIn(double t) => (t - T0) / Spb - n0;

        // ---------------- chaque image ----------------
        public void Tick(double t)
        {
            var g = game;
            var near = g.NearStain();
            if (stain == null)
            {
                if (near != null && g.water >= 8 && !g.director.WatchActive(t) && g.alertUntil == 0) Arm(near, t);
                return;
            }
            // on s'éloigne, la tache est propre, ou il regarde : la phrase s'arrête
            if (stain.done || Mathf.Abs(g.soap.X - stain.X) > 2.2f || Mathf.Abs(g.soap.Y - stain.Y) > .6f
                || g.director.WatchActive(t) || g.alertUntil > 0) { Stop(); return; }
            if (Armed) return;   // rien ne défile tant qu'on n'a pas appuyé

            double w = W;
            foreach (var s in notes)
            {
                double nt = NoteTime(s);
                if (!s.lit && t >= nt) { s.lit = true; g.fx.Burst(new Vector3(stain.X, stain.ViewY + .15f, stain.ViewZ), 4, "#7cc8ff"); }
                if (s.held && !s.judged && t >= nt + s.n.h * Spb - w * .5) { s.held = false; Hit(s, s.perfect, t, true); }
                if (!s.judged && !s.held && t > nt + w) Miss(s, PatternHud.Result.Miss, t);
            }
            if (stain == null) return;

            if (!done && notes.All(s => s.judged))
            {
                done = true;
                bool all = notes.All(s => s.ok), perfectAll = all && notes.All(s => s.perfect);
                if (all && !stain.done)
                {
                    stain.hp = 0; g.sfx.Play("echoPerfect");
                    g.CleanStain(stain);
                }
                else if (!stain.done)
                {
                    // un passage où moins des trois quarts des notes sont réussies ne fait pas avancer la tache
                    // (le sang séché, qui ne compte que les PARFAIT, garde ce qu'on a gagné)
                    int ok = notes.Count(s => s.ok), need = Mathf.Max(2, Mathf.RoundToInt(notes.Count * .75f));
                    // la tache reprend sa taille : ça se voit, pas besoin de l'écrire
                    if (ok < need && !stain.dried && stain.hp < hpAtStart) { stain.hp = hpAtStart; g.UpdateStain(stain); }
                }
            }
            double endT = T0 + (n0 + 4) * Spb;
            if (done && t > endT - Spb * .2)
            {
                // passage fini : on se remet en attente, il faut appuyer pour relancer
                var st = stain;
                Stop();
                if (!st.done && g.water >= 8 && g.NearStain() == st && !g.director.WatchActive(t)) Arm(st, t);
            }
        }

        // le savon arrive sur la tache : le motif est choisi et attend l'appui
        void Arm(Stain s, double t)
        {
            var g = game;
            stain = s; done = false; Armed = true; armedAt = t;
            pattern = StainPatterns.Get(s.pattern);
            // le motif se complique quand le combo est haut (pas sur la grande flaque ni le sang séché)
            int level = s.final || s.dried ? 0 : g.combo >= g.hardCombo2 ? 2 : g.combo >= g.hardCombo1 ? 1 : 0;
            if (level > 0)
            {
                pattern = StainPatterns.Harden(pattern, level, g.rng);
            }
            notes.Clear();
            foreach (var n in pattern.notes) notes.Add(new NoteState { n = n });
        }

        // l'appui qui lance : le motif part sur le premier temps de la mesure suivante (au moins 2 temps de décompte),
        // comme les accords de la musique
        void Launch(double t)
        {
            var g = game; var s = stain;
            Armed = false; hpAtStart = s.hp;
            double p = (t - T0) / Spb;
            n0 = Math.Ceiling((p + 2) / 4) * 4;
            g.sfx.Play("click");
            // décompte : un « tic » par temps jusqu'à la première note (le dernier plus aigu)
            for (double b = Math.Ceiling(p + .1); b < n0; b++) g.sfx.ScheduleSfx(b >= n0 - 1 ? "tickHi" : "tickLo", T0 + b * Spb, .9f);
            // gouttes du robinet : pile sur chaque note
            for (int i = 0; i < notes.Count; i++)
            {
                double at = T0 + (n0 + notes[i].n.o) * Spb;
                g.sfx.ScheduleSfx("plic" + (i % 6), at);
                if (notes[i].n.h > 0) g.sfx.ScheduleSfx("stream", at, .8f);
            }
            // une règle à la fois : la première fois qu'on rencontre une nouveauté (frapper, tenir, le sang séché),
            // le bouton de la borne s'enfonce au-dessus de la cible au moment où il faut appuyer (et reste enfoncé pour une note longue)
            bool first = CuisineGame.Learn("echoTuto");
            bool coach = first || (pattern.HasHold && CuisineGame.Learn("holdTuto")) || (s.dried && CuisineGame.Learn("driedTuto"));
            g.partition.Coach(coach);
        }

        // éclat de la tache : saute sur chaque note du motif (et pendant le décompte, sur chaque temps)
        public float NotePulse(double t)
        {
            if (Armed) return 0;
            float best = 0;
            double b = BeatIn(t);
            if (b < 0) return Mathf.Max(0, 1 - (float)((b % 1 + 1) % 1) * 4);
            foreach (var s in notes)
            {
                double d = (t - NoteTime(s)) / Spb;
                if (s.held && d >= 0 && d < s.n.h) best = Mathf.Max(best, .7f);
                else if (d >= -.04 && d < .3) best = Mathf.Max(best, 1 - (float)System.Math.Max(0, d) / .3f);
            }
            return best;
        }

        // cercle qui se resserre : 1 pile sur la prochaine note à frotter (ou le prochain temps du décompte), 0 un temps avant
        public float NextNoteApproach(double t)
        {
            if (Armed) return -1;
            double b = BeatIn(t);
            if (b < 0) return (float)((b % 1 + 1) % 1);
            double best = double.MaxValue;
            foreach (var s in notes)
            {
                if (s.judged || s.held) continue;
                double d = (NoteTime(s) - t) / Spb;
                if (d > -.15 && d < best) best = d;
            }
            if (best == double.MaxValue) return -1;
            return Mathf.Clamp01(1 - (float)best);
        }

        // les gouttes et le décompte déjà programmés sont annulés (les notes d'un motif fini ont toutes déjà sonné)
        public void Stop() { stain = null; Armed = false; notes.Clear(); if (game && game.sfx) game.sfx.CancelScheduledSfx(); }

        // ---------------- appuis ----------------
        public void Press(double t)
        {
            var g = game;
            double w = W;
            if (Armed) { Launch(t); return; }
            if (t < StartTime - w) return;   // pendant le décompte (la pile se remplit) : rien ne compte
            NoteState best = null; double bd = 1e9;
            foreach (var s in notes)
            {
                if (s.judged || s.held) continue;
                double d = Math.Abs(t - NoteTime(s));
                if (d < bd) { bd = d; best = s; }
            }
            if (best != null && bd <= w)
            {
                bool perfect = bd <= w * PerfectPart;
                if (best.n.h > 0) { best.held = true; best.perfect = perfect; g.sfx.Play(perfect ? "scrubPerfect" : "scrub", .7f); }
                else Hit(best, perfect, t, false);
            }
            else
            {
                g.ComboBreak(); g.sfx.Play("squeak"); g.AddNoise(6, t); g.shake = Mathf.Max(g.shake, .06f);
                g.partition.Judge(best == null ? PatternHud.Result.Miss : t < NoteTime(best) ? PatternHud.Result.Early : PatternHud.Result.Late);
                Regrow();
                g.PressError(t); g.CountMiss();
            }
        }

        public void Release(double t)
        {
            if (stain == null || Armed) return;
            double w = W;
            foreach (var s in notes)
                if (s.held && !s.judged && t < NoteTime(s) + s.n.h * Spb - w * 1.2) { s.held = false; Miss(s, PatternHud.Result.Early, t); }
        }

        void Hit(NoteState s, bool perfect, double t, bool hold)
        {
            var g = game; var st = stain;
            s.judged = true;
            var pos = new Vector3(st.X, st.ViewY + .2f, st.ViewZ);
            if (g.water < 8)
            {
                s.ok = false; g.sfx.Play("dry"); g.partition.Judge(PatternHud.Result.Dull); g.dryHintUntil = t + 4;
                g.fx.Burst(pos, 6, "#b89a80"); return;
            }
            if (st.dried && !perfect)
            {
                // un « bien » sur du sang séché n'enlève rien, mais ne casse pas le combo
                s.ok = false; g.CountHit(false); g.sfx.Play("dry"); g.partition.Judge(PatternHud.Result.Dull);
                g.fx.Burst(pos, 5, "#5a1a14"); return;
            }
            s.ok = true; s.perfect = perfect;
            g.water = Mathf.Max(0, g.water - 4);
            g.AddDirt(g.dirtPerHit);     // le sang frotté reste sur le savon
            st.hp -= st.max / notes.Count * (perfect ? 1f : GoodDamage) * 1.05f;
            g.PressOk(); g.CountHit(perfect);
            st.lastHit = t;
            g.onBeat++; g.score += Mathf.RoundToInt((perfect ? 100 : 60) * g.Mult);
            int idx = notes.IndexOf(s);
            g.sfx.Play("note" + (idx % 6)); g.sfx.Play(perfect ? "scrubPerfect" : "scrub", .6f);
            g.partition.Judge(perfect ? PatternHud.Result.Perfect : PatternHud.Result.Good);
            g.fx.Burst(pos, perfect ? 14 : 8, Color.white);
            g.fovKick = Mathf.Max(g.fovKick, perfect ? 2.5f : 1.2f); g.shake = Mathf.Max(g.shake, .05f); g.lightBoost = perfect ? 1.2f : .6f;
            g.ComboUp(perfect);
            g.UpdateStain(st);
        }

        void Miss(NoteState s, PatternHud.Result why, double t)
        {
            var g = game;
            s.judged = true; s.ok = false;
            g.ComboBreak(); g.sfx.Play("squeak"); g.AddNoise(6, t); g.partition.Judge(why); g.shake = Mathf.Max(g.shake, .06f);
            Regrow(); g.CountMiss();
        }

        // un raté : la mousse retombe, la tache reprend un dixième (sans dépasser sa taille de départ)
        void Regrow()
        {
            var st = stain;
            if (st == null || st.done) return;
            float cap = Mathf.Max(st.hp, st.max);
            st.hp = Mathf.Min(cap, st.hp + st.max * .1f);
            st.Refresh();
        }
    }
}
