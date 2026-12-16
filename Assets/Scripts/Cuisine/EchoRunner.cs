using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Rythme à motifs (repris du proto web) : sur une tache, un court décompte (« PRÊT… 2, 1 »),
    // puis le joueur frotte en suivant le motif de la tache. Les gouttes du robinet tombent pile sur chaque note
    // (guide sonore) et la partition s'affiche à l'écran (PatternHud). Tout le motif juste = tache nettoyée d'un coup ;
    // sinon on recommence deux temps plus tard. Les notes longues se tiennent (bouton maintenu).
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
        public readonly List<NoteState> notes = new List<NoteState>();

        public bool Active => stain != null;
        // appel et réponse : la mesure d'écoute (gouttes seules) précède la mesure jouée n0
        public bool Call => stain != null && stain.callResponse;
        public double ListenTime(NoteState s) => T0 + (n0 - 4 + s.n.o) * Spb;
        double Spb => game.Spb;
        double T0 => game.clock.T0;
        // de mémoire, sans goutte à suivre : la fenêtre est plus large
        double W => game.clock.windowMs / 1000.0 * (Call ? game.echoWindowScale : 1);
        public double Window => W;
        // écho : nombre de passages ratés sur cette tache ; après un raté, les gouttes reviennent tout bas pour aider
        int callFails; Stain failsFor;
        public bool CallHelp => Call && callFails > 0;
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
                if (near != null && g.water >= 8 && !g.director.WatchActive(t) && g.alertUntil == 0) Begin(near, t, null);
                return;
            }
            // on s'éloigne, la tache est propre, ou il regarde : la phrase s'arrête
            if (stain.done || Mathf.Abs(g.soap.X - stain.X) > 2.2f || Mathf.Abs(g.soap.Y - stain.Y) > .6f
                || g.director.WatchActive(t) || g.alertUntil > 0) { Stop(); return; }

            double w = W;
            foreach (var s in notes)
            {
                double nt = NoteTime(s);
                if (!s.lit && t >= nt) { s.lit = true; g.fx.Burst(new Vector3(stain.X, stain.ViewY + .15f, stain.ViewZ), 4, "#7cc8ff"); }
                if (s.held && !s.judged && t >= nt + s.n.h * Spb - w * .5) { s.held = false; Hit(s, s.perfect, t, true); }
                if (!s.judged && !s.held && t > nt + w) Miss(s, "RATÉ", t);
            }
            if (stain == null) return;

            if (!done && notes.All(s => s.judged))
            {
                done = true;
                bool all = notes.All(s => s.ok), perfectAll = all && notes.All(s => s.perfect);
                if (all && !stain.done)
                {
                    stain.hp = 0; g.sfx.Play("echoPerfect"); g.hud.BigText(perfectAll ? "ÉCHO PARFAIT !" : "BIEN JOUÉ !", "#f2c94c");
                    g.CleanStain(stain);
                }
                else if (!stain.done)
                {
                    // un passage où moins des trois quarts des notes sont réussies ne fait pas avancer la tache
                    // (le sang séché, qui ne compte que les PARFAIT, garde ce qu'on a gagné)
                    int ok = notes.Count(s => s.ok), need = Mathf.Max(2, Mathf.RoundToInt(notes.Count * .75f));
                    if (ok < need && !stain.dried && stain.hp < hpAtStart)
                    {
                        stain.hp = hpAtStart; g.UpdateStain(stain);
                        g.hud.Pop("PAS ASSEZ EN RYTHME · LA MOUSSE RETOMBE", "#ff9a3c");
                        if (CuisineGame.Learn("resetTuto")) g.hud.Tip("RÉUSSIS AU MOINS " + need + " NOTES SUR " + notes.Count + " POUR QUE ÇA COMPTE", "#ff9a3c", 3f);
                    }
                    else g.hud.Pop("ENCORE UNE FOIS…", "#7cc8ff");
                    if (Call && callFails++ == 0) g.hud.Tip("LES GOUTTES T'AIDENT TOUT BAS · REJOUE LE MÊME RYTHME", "#7cc8ff", 3f);
                }
            }
            double endT = T0 + (n0 + 4) * Spb;
            if (done && t > endT - Spb * .2)
            {
                // on enchaîne : deux temps de pause, puis le motif recommence (appel et réponse : d'abord la mesure d'écoute)
                var st = stain; double nx = n0 + 6 + (Call ? 4 : 0);
                Stop();
                if (!st.done && g.water >= 8 && g.NearStain() == st && !g.director.WatchActive(t)) Begin(st, t, nx);
            }
        }

        void Begin(Stain s, double t, double? force)
        {
            var g = game;
            double p = (t - T0) / Spb;
            if (s != failsFor) { callFails = 0; failsFor = s; }   // une autre tache : l'aide repart de zéro
            stain = s; done = false; hpAtStart = s.hp;
            pattern = StainPatterns.Get(s.pattern);
            // le motif se complique quand le combo est haut (pas sur la grande flaque ni le sang séché)
            int level = s.final || s.dried || s.callResponse ? 0 : g.combo >= g.hardCombo2 ? 2 : g.combo >= g.hardCombo1 ? 1 : 0;
            if (level > 0)
            {
                pattern = StainPatterns.Harden(pattern, level, g.rng);
                if (g.Once("harder" + level)) g.hud.Tip(level >= 2 ? "COMBO ÉNORME : ENCORE PLUS DE NOTES" : "GROS COMBO : LE MOTIF SE COMPLIQUE", "#f2c94c");
            }
            bool call = s.callResponse;
            n0 = force ?? Math.Ceiling((p + 2.6) / 2) * 2 + (call ? 4 : 0);
            notes.Clear();
            foreach (var n in pattern.notes) notes.Add(new NoteState { n = n });
            // décompte : un « tic » par temps jusqu'à la première note (le dernier plus aigu) ;
            // appel et réponse : jusqu'à la mesure d'écoute, puis un tic discret par temps pendant qu'on rejoue
            double first = call ? n0 - 4 : n0;
            for (double b = Math.Ceiling(p + .1); b < first; b++) g.sfx.ScheduleSfx(b >= first - 1 ? "tickHi" : "tickLo", T0 + b * Spb, .9f);
            if (call) for (int b = 0; b < 4; b++) g.sfx.ScheduleSfx("tickLo", T0 + (n0 + b) * Spb, .6f);
            // gouttes du robinet : pile sur chaque note (appel et réponse : dans la mesure d'écoute seulement)
            for (int i = 0; i < notes.Count; i++)
            {
                double at = T0 + (first + notes[i].n.o) * Spb;
                g.sfx.ScheduleSfx("plic" + (i % 6), at);
                if (notes[i].n.h > 0) g.sfx.ScheduleSfx("stream", at, .8f);
                // écho raté une fois : la goutte revient tout bas sur la réponse
                if (call && callFails > 0) g.sfx.ScheduleSfx("plic" + (i % 6), T0 + (n0 + notes[i].n.o) * Spb, .3f);
            }
            // une règle à la fois : chaque nouveauté est expliquée la première fois qu'on la rencontre
            string key = g.hud.scrubLabel;
            if (call && CuisineGame.Learn("callTuto")) g.hud.Banner("ÉCHO", "Écoute les gouttes… puis rejoue-les de mémoire, sans elles", 3.6f, "#7cc8ff", true);
            else if (CuisineGame.Learn("echoTuto")) g.hud.Banner("FROTTE EN RYTHME", $"Appuie sur {key} en même temps que chaque goutte du robinet", 3.6f, "#7cc8ff", true);
            else if (pattern.HasHold && CuisineGame.Learn("holdTuto")) g.hud.Banner("NOTE LONGUE", $"Garde {key} enfoncé tant que la barre bleue dure", 3.4f, "#bfe6ff", true);
            else if (s.dried && CuisineGame.Learn("driedTuto")) g.hud.Banner("SANG SÉCHÉ", "Seuls les PARFAIT comptent : frappe pile sur la goutte", 3.4f, "#c46a5a", true);
        }

        // éclat de la tache : saute sur chaque note du motif (et pendant le décompte, sur chaque temps)
        public float NotePulse(double t)
        {
            float best = 0;
            double b = BeatIn(t);
            // appel et réponse, mesure d'écoute : la tache saute sur chaque goutte
            if (Call && b >= -4 && b < 0)
            {
                float lb = 0;
                foreach (var s in notes)
                {
                    double d = (t - ListenTime(s)) / Spb;
                    if (d >= -.04 && d < .3) lb = Mathf.Max(lb, 1 - (float)Math.Max(0, d) / .3f);
                }
                return lb;
            }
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
            double b = BeatIn(t);
            if (Call && b >= -4 && b < 0) return -1;   // on écoute : pas de cercle « frappe maintenant »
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
        public void Stop() { stain = null; notes.Clear(); if (game && game.sfx) game.sfx.CancelScheduledSfx(); }

        // ---------------- appuis ----------------
        public void Press(double t)
        {
            var g = game;
            double w = W;
            if (t < StartTime - w) { g.hud.Pop(Call && t >= StartTime - 4 * Spb ? "ÉCOUTE D'ABORD…" : "PRÊT…", "#7cc8ff"); return; } // pendant le décompte (et l'écoute) : rien ne compte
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
                if (best.n.h > 0) { best.held = true; best.perfect = perfect; g.sfx.Play(perfect ? "scrubPerfect" : "scrub", .7f); g.hud.Pop("TIENS…", "#7cc8ff"); }
                else Hit(best, perfect, t, false);
            }
            else
            {
                g.ComboBreak(); g.sfx.Play("squeak"); g.AddNoise(6, t); g.shake = Mathf.Max(g.shake, .06f);
                g.hud.Pop(best != null && t < NoteTime(best) ? "COUIC ! TROP TÔT" : "COUIC ! PAS DANS LE RYTHME", "#ff9a3c");
                Regrow();
                g.PressError(t); g.CountMiss();
            }
        }

        public void Release(double t)
        {
            if (stain == null) return;
            double w = W;
            foreach (var s in notes)
                if (s.held && !s.judged && t < NoteTime(s) + s.n.h * Spb - w * 1.2) { s.held = false; Miss(s, "LÂCHÉ TROP TÔT", t); }
        }

        void Hit(NoteState s, bool perfect, double t, bool hold)
        {
            var g = game; var st = stain;
            s.judged = true;
            var pos = new Vector3(st.X, st.ViewY + .2f, st.ViewZ);
            if (g.water < 8)
            {
                s.ok = false; g.sfx.Play("dry"); g.hud.Pop("TROP SEC !", "#e8b878"); g.dryHintUntil = t + 4;
                g.fx.Burst(pos, 6, "#b89a80"); return;
            }
            if (st.dried && !perfect)
            {
                // un « bien » sur du sang séché n'enlève rien, mais ne casse pas le combo
                s.ok = false; g.CountHit(false); g.sfx.Play("dry"); g.hud.Pop("SANG SÉCHÉ : PARFAIT SEULEMENT", "#c46a5a");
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
            g.hud.Pop(hold ? "TENU !" : perfect ? "PARFAIT" : "BIEN", perfect ? "#f2c94c" : "#f4f1e8");
            g.fx.Burst(pos, perfect ? 14 : 8, Color.white);
            g.fovKick = Mathf.Max(g.fovKick, perfect ? 2.5f : 1.2f); g.shake = Mathf.Max(g.shake, .05f); g.lightBoost = perfect ? 1.2f : .6f;
            g.ComboUp(perfect);
            g.UpdateStain(st);
        }

        void Miss(NoteState s, string why, double t)
        {
            var g = game;
            s.judged = true; s.ok = false;
            g.ComboBreak(); g.sfx.Play("squeak"); g.AddNoise(6, t); g.hud.Pop(why, "#ff9a3c"); g.shake = Mathf.Max(g.shake, .06f);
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
