using System;
using UnityEngine;

namespace Cuisine
{
    // Horloge du rythme, calée sur l'horloge audio (dspTime) pour que le jugement des frappes
    // corresponde à ce qu'on entend.
    public class BeatClock : MonoBehaviour
    {
        [Tooltip("Tempo de la musique de la cuisine")]
        public float bpm = 110f;
        [Tooltip("Multiplicateur de tempo (réglage « Tempo » du proto)")]
        [Range(0.8f, 1.3f)] public float speed = 1f;
        [Tooltip("Tolérance de timing, en millisecondes de chaque côté du temps")]
        [Range(70f, 220f)] public float windowMs = 175f;
        [Tooltip("Décalage audio : à augmenter si les frappes sont jugées trop tôt")]
        [Range(-150f, 150f)] public float offsetMs = 0f;

        public double Spb => 60.0 / (bpm * speed);
        public double T0 { get; private set; }

        double lastDsp, lastDspReal;

        public void StartAt(double delay) { T0 = AudioClock.Dsp + delay; }

        // change le tempo en gardant le numéro du temps en cours (T0 est recalé : les temps déjà joués ne bougent pas)
        public void SetSpeed(double t, float newSpeed)
        {
            double p = (t - T0) / Spb;
            speed = newSpeed;
            T0 = t - p * Spb;
        }

        // dspTime n'avance que par blocs : on l'extrapole avec l'horloge temps réel entre deux blocs.
        public double DspNow
        {
            get
            {
                double d = AudioClock.Dsp, r = Time.realtimeSinceStartupAsDouble;
                if (d != lastDsp) { lastDsp = d; lastDspReal = r; }
                return d + Math.Min(r - lastDspReal, 0.05);
            }
        }

        // Temps de jeu = temps audio corrigé du décalage choisi.
        public double Now => DspNow - offsetMs / 1000.0;

        public struct Delta { public int n; public double d; }

        public Delta BeatDelta(double t)
        {
            double p = (t - T0) / Spb;
            int n = (int)Math.Round(p);
            return new Delta { n = n, d = (p - n) * Spb };
        }

        public float Phase01(double t)
        {
            double p = (t - T0) / Spb;
            return (float)(((p % 1) + 1) % 1);
        }

        public struct Judgement { public int n; public double d; public bool ok, perfect; }

        public Judgement Judge(double t)
        {
            var bd = BeatDelta(t);
            double w = windowMs / 1000.0, a = Math.Abs(bd.d);
            return new Judgement { n = bd.n, d = bd.d, ok = a <= w, perfect = a <= w * EchoRunner.PerfectPart };
        }
    }
}
