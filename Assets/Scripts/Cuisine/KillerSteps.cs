using System.Collections.Generic;
using UnityEngine;

namespace Cuisine
{
    // Ses pas sont sur la partition : pendant la surveillance (« NE BOUGE PLUS »), les bruits du tueur (ses pas dans le
    // couloir, ses coups contre la vitre) tombent en rythme et s'affichent en notes rouges (PatternHud).
    // Frotter PILE sur un de ses bruits : il le couvre, on nettoie un peu et on marque des points.
    // Frotter ENTRE ses bruits : il entend (comme avant). Bouger reste interdit. Ne rien faire reste sûr.
    public class KillerSteps : MonoBehaviour
    {
        public class Step { public double beat; public bool used, scheduled; }

        // ses rythmes, sur une mesure de 4 temps (répétée tant qu'il regarde)
        public static readonly Dictionary<string, float[]> Patterns = new Dictionary<string, float[]>
        {
            { "lourds", new[] { 0f, 1f, 2f, 3f } },               // pas lourds, un par temps
            { "traine", new[] { 0f, 2f, 2.5f } },                 // il traîne la jambe
            { "boite", new[] { 0f, 1.5f, 2f, 3f } },              // il boite
            { "rapides", new[] { 0f, .5f, 1f, 2f, 2.5f, 3f } },   // il se presse
        };

        public CuisineGame game;
        [HideInInspector] public string label = "SES PAS", sound = "step";
        public readonly List<Step> steps = new List<Step>();
        double from, until;     // en numéros de temps
        double untilT;

        double Spb => game.Spb;
        double T0 => game.clock.T0;
        // un peu plus large que la fenêtre des taches : rater, ici, fait venir le tueur
        double W => game.clock.windowMs / 1000.0 * 1.2;

        public bool Active => steps.Count > 0 && game.clock.Now < untilT;
        public double StepTime(Step s) => T0 + s.beat * Spb;
        public double FromBeat => from;

        // appelé par RoomDirector.StartWatch : ses bruits commencent quand il regarde, calés sur les temps
        public void Begin(string pattern, double watchFrom, double watchUntil, string sfx, string name)
        {
            steps.Clear();
            sound = sfx; label = name;
            if (!Patterns.TryGetValue(pattern, out var p)) p = Patterns["lourds"];
            from = System.Math.Round((watchFrom - T0) / Spb);
            until = (watchUntil - T0) / Spb;
            untilT = watchUntil;
            for (double m = from; m < until; m += 4)
                foreach (var o in p)
                    if (m + o < until - .25) steps.Add(new Step { beat = m + o });
        }

        public void Clear() { steps.Clear(); untilT = 0; }

        void Update()
        {
            if (game == null || steps.Count == 0) return;
            double t = game.clock.Now;
            if (t > untilT + .3) { steps.Clear(); return; }
            // ses bruits sont programmés juste avant de sonner, sur l'horloge audio (comme la musique)
            float env = 1;
            foreach (var s in steps)
            {
                if (s.scheduled) continue;
                double at = StepTime(s);
                if (at > AudioClock.Dsp + .15) break;
                s.scheduled = true;
                if (at < AudioClock.Dsp - .05) continue;   // déjà passé (onglet bloqué…)
                // de plus en plus fort, puis il s'éloigne
                float k = (float)((s.beat - from) / System.Math.Max(1, until - from));
                env = .45f + .55f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k));
                game.sfx.ScheduleSfx(sound, at, env, sound == "step" ? Mathf.Lerp(-.75f, .75f, k) : 0);
            }
        }

        // un appui pendant sa surveillance : couvert par un de ses bruits ?
        public bool TryCover(double t, out bool perfect)
        {
            perfect = false;
            Step best = null; double bd = 1e9;
            foreach (var s in steps)
            {
                if (s.used) continue;
                double d = System.Math.Abs(t - StepTime(s));
                if (d < bd) { bd = d; best = s; }
            }
            if (best == null || bd > W) return false;
            best.used = true;
            perfect = bd <= W * .45;
            return true;
        }

        // position du pas suivant dans la mesure affichée (pour la partition)
        public double BeatIn(double t) => (t - T0) / Spb;
    }
}
