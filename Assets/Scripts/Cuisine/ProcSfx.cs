using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Sons et musique générés par le code, à la manière du proto (Web Audio) :
    // oscillateurs, bruit filtré et enveloppes exponentielles, rendus une fois en AudioClip au démarrage.
    public class ProcSfx : MonoBehaviour
    {
        [Range(0f, 1f)] public float masterVolume = 0.85f;
        [Range(0f, 1f)] public float sfxVolume = 0.9f;
        [Range(0f, 1f)] public float musicVolume = 1f;
        [Tooltip("Écrit dans la console l'état de l'audio toutes les 2 s (pour tester le build WebGL)")]
        public bool diagnostics;

        int sr;
        AudioSource sfxSrc;
        readonly List<AudioSource> musicPool = new List<AudioSource>();
        int musicNext;
        // pistes à part pour les effets calés sur le rythme (gouttes, décompte) : ils ne coupent jamais la musique
        readonly List<AudioSource> beatSfxPool = new List<AudioSource>();
        readonly List<double> beatSfxAt = new List<double>();   // heure audio de départ programmée de chaque piste
        int beatSfxNext;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip[]> variants = new Dictionary<string, AudioClip[]>();
        System.Random rnd = new System.Random(501);

        // musique 2 du proto (cuisine) : la mineur, 110 BPM
        static readonly int[][] Chords = { new[] { 45, 48, 52 }, new[] { 46, 50, 53 }, new[] { 45, 48, 52 }, new[] { 44, 47, 51 } };
        static readonly int[] Box = { 81, 80, 76, 77, 81, 82, 76, 75 };
        static readonly int[] Bass = { 33, 34, 33, 32 };
        static float N(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        float nextDiag;
        int scheduledCount, playedCount;

        void Awake()
        {
            // journal audio : actif dans un build de développement, ou avec ?diag dans l'adresse de la page
            if (!Application.isEditor && (Debug.isDebugBuild || Application.absoluteURL.Contains("diag"))) diagnostics = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            sr = AudioSettings.outputSampleRate;
            sfxSrc = gameObject.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;
            // 36 pistes : une mesure complète (jusqu'à 26 sons) sans couper la nappe d'accords, qui dure 4,2 temps
            for (int i = 0; i < 36; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                musicPool.Add(s);
            }
            for (int i = 0; i < 12; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                beatSfxPool.Add(s);
                beatSfxAt.Add(0);
            }
            BuildSfx();
            LoadReal();
            if (diagnostics) Debug.Log($"[Audio] {clips.Count} sons générés en {sw.ElapsedMilliseconds} ms · {sr} Hz · dspTime={AudioSettings.dspTime:0.000}");
        }

        void Update()
        {
            sfxSrc.volume = masterVolume * sfxVolume;
            if (diagnostics && Time.unscaledTime >= nextDiag)
            {
                nextDiag = Time.unscaledTime + 2;
                int playing = musicPool.Count(s => s.isPlaying);
                Debug.Log($"[Audio] t={Time.unscaledTime:0.0}s images={Time.frameCount} dspTime={AudioSettings.dspTime:0.000} · musique programmée={scheduledCount} · sources musique en lecture={playing} · effets joués={playedCount} · sfx en lecture={sfxSrc.isPlaying}");
            }
        }

        // ---------------- lecture ----------------
        public void Play(string name, float vol = 1f)
        {
            var c = Pick(name);
            if (!c) return;
            sfxSrc.PlayOneShot(c, vol); playedCount++;
            if (diagnostics && real.ContainsKey(name)) Debug.Log("[Audio] bruit " + c.name);
        }

        // placé à gauche (-1) ou à droite (1) : ses pas traversent la maison
        readonly AudioSource[] panPool = new AudioSource[3];
        int panNext;
        public void PlayPan(string name, float vol, float pan)
        {
            var c = Pick(name);
            if (!c) return;
            var src = panPool[panNext];
            if (!src) { src = panPool[panNext] = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }
            panNext = (panNext + 1) % panPool.Length;
            src.Stop(); src.clip = c; src.panStereo = Mathf.Clamp(pan, -1, 1); src.volume = masterVolume * sfxVolume * vol;
            src.Play(); playedCount++;
            if (diagnostics) Debug.Log("[Audio] bruit " + c.name + " à " + pan.ToString("0.0"));
        }

        // ---------------- vrais bruits (Resources/Bruits) ----------------
        // Pas et portes enregistrés, plusieurs versions par nom (step_0, step_1…), tirées sans répéter la dernière.
        // Ils remplacent le son généré du même nom.
        readonly Dictionary<string, List<AudioClip>> real = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, int> lastReal = new Dictionary<string, int>();

        AudioClip Pick(string name)
        {
            if (!real.TryGetValue(name, out var v)) return clips.TryGetValue(name, out var c) ? c : null;
            int i = rnd.Next(v.Count);
            if (v.Count > 1 && lastReal.TryGetValue(name, out int l) && i == l) i = (i + 1) % v.Count;
            lastReal[name] = i;
            return v[i];
        }

        void LoadReal()
        {
            foreach (var t in Resources.LoadAll<TextAsset>("Bruits"))
            {
                int u = t.name.LastIndexOf('_');
                if (u < 0) continue;   // la licence
                // WAV mono 16 bits, en-tête de 44 octets
                var d = t.bytes;
                int rate = BitConverter.ToInt32(d, 24);
                var b = new float[(d.Length - 44) / 2];
                for (int i = 0; i < b.Length; i++) b[i] = BitConverter.ToInt16(d, 44 + i * 2) / 32768f;
                var c = AudioClip.Create(t.name, b.Length, 1, rate, false);
                c.SetData(b, 0);
                string key = t.name.Substring(0, u);
                if (!real.TryGetValue(key, out var v)) real[key] = v = new List<AudioClip>();
                v.Add(c);
            }
        }

        public void PlayVariant(string name, int i)
        {
            if (variants.TryGetValue(name, out var v)) { sfxSrc.PlayOneShot(v[((i % v.Length) + v.Length) % v.Length]); playedCount++; }
        }

        public void PlayRandom(string name) => PlayVariant(name, rnd.Next(1000));

        void Schedule(string name, double dsp)
        {
            if (AudioClock.Silent) return;   // sans son : rien à programmer
            if (!clips.TryGetValue(name, out var c)) return;
            var s = musicPool[musicNext];
            musicNext = (musicNext + 1) % musicPool.Count;
            s.Stop();
            s.clip = c;
            s.volume = masterVolume * musicVolume;
            s.PlayScheduled(dsp);
            scheduledCount++;
        }

        // Effet calé sur l'horloge audio (gouttes du robinet, décompte) : il tombe pile sur le temps voulu.
        public void ScheduleSfx(string name, double dsp, float vol = 1f, float pan = 0)
        {
            if (AudioClock.Silent) return;
            var c = Pick(name);
            if (!c) return;
            var s = beatSfxPool[beatSfxNext];
            beatSfxAt[beatSfxNext] = dsp;
            beatSfxNext = (beatSfxNext + 1) % beatSfxPool.Count;
            s.Stop();
            s.clip = c;
            s.volume = masterVolume * sfxVolume * vol;
            s.panStereo = pan;
            s.PlayScheduled(dsp);
            scheduledCount++;
        }

        // annule les effets calés sur le rythme qui n'ont pas encore commencé (motif interrompu : plus de gouttes fantômes)
        public void CancelScheduledSfx()
        {
            double now = AudioSettings.dspTime;
            for (int i = 0; i < beatSfxPool.Count; i++)
                if (beatSfxAt[i] > now) { beatSfxPool[i].Stop(); beatSfxAt[i] = 0; }
        }

        // un vrai fichier de musique, en boucle, qui part pile à l'heure audio « dsp » (pitch : réglage de vitesse de la borne)
        AudioSource trackSrc;
        public void PlayTrack(AudioClip clip, double dsp, float pitch)
        {
            if (AudioClock.Silent || !clip) return;
            if (!trackSrc) { trackSrc = gameObject.AddComponent<AudioSource>(); trackSrc.playOnAwake = false; }
            trackSrc.Stop();
            trackSrc.clip = clip; trackSrc.loop = true; trackSrc.pitch = pitch;
            trackSrc.volume = masterVolume * musicVolume;
            trackSrc.PlayScheduled(dsp);
        }

        public void StopMusic()
        {
            if (trackSrc) trackSrc.Stop();
            foreach (var s in musicPool) s.Stop();
            foreach (var s in beatSfxPool) s.Stop();
        }

        // Une mesure de 4 temps : accord + grosse caisse, puis mélodie, basse et batterie selon le combo.
        public void ScheduleBeat(int i, double t, double spb, int layers)
        {
            int pos = i % 4, bar = (i / 4) % 4;
            if (pos == 0) Schedule("pad" + bar, t);
            Schedule("kick", t);
            if (layers >= 1) Schedule("box" + (i % 8), t);
            if (layers >= 2) Schedule("bass" + bar, t);
            if (layers >= 3)
            {
                Schedule("hat", t + spb / 2);
                if (pos == 1 || pos == 3) Schedule("snare", t);
                Schedule("hat2", t + spb / 4);
            }
            if (layers < 3) Schedule(pos == 0 ? "tickHi" : "tickLo", t);
            if (i % 16 == 11) Schedule("creak", t);
        }

        public void BuildMusic(double spbD)
        {
            float spb = (float)spbD;
            for (int b = 0; b < 4; b++)
            {
                var buf = Buf(spb * 4.2f + 0.2f);
                foreach (var n in Chords[b]) Pad(buf, N(n), spb * 4.2f, 0.022f, 800f);
                Add("pad" + b, buf);
            }
            for (int k = 0; k < 8; k++)
            {
                var buf = Buf(spb * 1.6f + 0.05f);
                Osc(buf, 0, N(Box[k]), spb * 1.6f, Wave.Tri, 0.04f);
                Add("box" + k, buf);
            }
            for (int b = 0; b < 4; b++)
            {
                var buf = Buf(spb + 0.1f);
                Osc(buf, 0, N(Bass[b]), spb * 0.9f, Wave.Saw, 0.17f, 0, 0.01f, Filt.LP, 900f, 150f, spb);
                Add("bass" + b, buf);
            }
            { var buf = Buf(2 * spb + 0.1f); Osc(buf, 0, 210, spb * 2, Wave.Saw, 0.02f, 170); Add("creak", buf); }
            if (diagnostics) Debug.Log($"[Audio] musique générée ({spb * 1000:0} ms par temps)");
        }

        // ---------------- sons ----------------
        void BuildSfx()
        {
            float[] b;
            b = Buf(.35f); Kick(b, 0, .6f, 120, 40); Add("kick", b);
            b = Buf(.1f); Osc(b, 0, 1760, .035f, Wave.Square, .03f); Add("tickHi", b);
            b = Buf(.1f); Osc(b, 0, 1320, .035f, Wave.Square, .03f); Add("tickLo", b);
            b = Buf(.1f); Noise(b, 0, .04f, Filt.HP, 7000, .1f); Add("hat", b);
            b = Buf(.1f); Noise(b, 0, .03f, Filt.HP, 8500, .05f); Add("hat2", b);
            b = Buf(.2f); Noise(b, 0, .15f, Filt.HP, 1500, .3f); Osc(b, 0, 190, .08f, Wave.Tri, .15f); Add("snare", b);

            b = Buf(.15f); Noise(b, 0, .09f, Filt.BP, 2600, .45f, 2); Add("scrub", b);
            b = Buf(.2f); Noise(b, 0, .09f, Filt.BP, 2600, .45f, 2); Osc(b, 0, 1046, .1f, Wave.Sine, .1f, 1568); Osc(b, .05f, 1568, .08f, Wave.Sine, .06f); Add("scrubPerfect", b);
            b = Buf(.4f); Squeak(b); Add("squeak", b);
            b = Buf(.6f); float[] cf = { 784, 988, 1175, 1568 }; for (int k = 0; k < 4; k++) Osc(b, k * .05f, cf[k], .18f, Wave.Sine, .08f); Noise(b, 0, .5f, Filt.HP, 5000, .25f); Add("clean", b);
            var drips = new AudioClip[4];
            for (int k = 0; k < 4; k++) { b = Buf(.1f); Osc(b, 0, 900 + k * 150, .06f, Wave.Sine, .07f, 500); drips[k] = Make("drip" + k, b); }
            variants["drip"] = drips;
            b = Buf(.7f); Noise(b, 0, .6f, Filt.BP, 400, .5f, 3, 5000); for (int k = 0; k < 6; k++) Osc(b, .05f * k, 1200 + k * 220, .08f, Wave.Sine, .05f); Add("foam", b);
            b = Buf(.55f); Osc(b, 0, 300, .5f, Wave.Sine, .15f, 900); Add("bubble", b);
            b = Buf(.25f); Noise(b, 0, .18f, Filt.BP, 3200, .3f, 6); Osc(b, 0, 1500, .12f, Wave.Square, .04f, 900); Add("dry", b);
            b = Buf(.6f); for (int k = 0; k < 4; k++) Osc(b, k * .09f, 300 + k * 90, .12f, Wave.Sine, .12f, 650 + k * 120); Noise(b, 0, .5f, Filt.LP, 900, .3f); Add("glug", b);
            b = Buf(.5f); float[] ff = { 784, 1046, 1318 }; for (int k = 0; k < 3; k++) Osc(b, k * .07f, ff[k], .25f, Wave.Tri, .08f); Add("full", b);
            b = Buf(.2f); Osc(b, 0, 220, .15f, Wave.Square, .05f, 160); Add("empty", b);
            b = Buf(1.6f); Breath(b); Add("breath", b);
            b = Buf(.6f); Kick(b, 0, 1, 140, 30); Noise(b, 0, .5f, Filt.LP, 1500, .8f); Add("slam", b);
            b = Buf(.6f); Kick(b, 0, .8f, 160, 50); Noise(b, 0, .45f, Filt.HP, 2500, .55f); for (int k = 0; k < 4; k++) Osc(b, k * .04f, 1800 + (float)rnd.NextDouble() * 2600, .25f, Wave.Tri, .05f); Add("crash", b);
            b = Buf(.35f); Kick(b, 0, .7f, 85, 32); Noise(b, 0, .2f, Filt.LP, 350, .45f); Add("step", b);
            b = Buf(1f); foreach (var f in new float[] { 880, 932, 1244, 1318 }) Osc(b, 0, f, .9f, Wave.Saw, .06f, f * .97f); Noise(b, 0, .5f, Filt.HP, 3000, .5f); Kick(b, 0, 1, 90, 30); Add("sting", b);
            var radio = new AudioClip[4];
            float[] rf = { 523, 659, 587, 494 };
            for (int k = 0; k < 4; k++) { b = Buf(.3f); Osc(b, 0, rf[k] * .5f, .22f, Wave.Square, .045f); Noise(b, 0, .2f, Filt.BP, 2500, .12f, 3); radio[k] = Make("radio" + k, b); }
            variants["radio"] = radio;
            b = Buf(.1f); Osc(b, 0, 180, .05f, Wave.Square, .08f); Add("click", b);
            b = Buf(1.2f); Noise(b, 0, 1.1f, Filt.BP, 500, .25f, .7f); Osc(b, 0, 240, 1f, Wave.Saw, .04f, 120); Add("door", b);
            b = Buf(1.4f); foreach (var f in new float[] { 311, 330, 349, 466 }) Osc(b, 0, f, 1.3f, Wave.Saw, .07f, f * .55f); Noise(b, 0, 1f, Filt.BP, 1200, .5f, .8f, 300); Kick(b, 0, 1, 160, 30); Add("scream", b);
            b = Buf(.15f); Noise(b, 0, .1f, Filt.HP, 3000, .1f); Add("jump", b);
            b = Buf(.45f); Noise(b, 0, .4f, Filt.BP, 1800, .25f, 1.5f, 600); Add("slide", b);
            b = Buf(2.3f); Noise(b, 0, 1.4f, Filt.BP, 200, .7f, 1, 6000); float[] uf = { 523, 659, 784, 1046, 1318 }; for (int k = 0; k < 5; k++) Osc(b, k * .06f, uf[k], .5f, Wave.Tri, .1f); Noise(b, 0, 2.2f, Filt.HP, 5000, .35f); Kick(b, 0, 1, 70, 25); Kick(b, .15f, .8f, 60, 25); Add("ulti", b);
            b = Buf(1.7f); Noise(b, 0, 1.4f, Filt.LP, 1200, .7f); foreach (var f in new float[] { 98, 104, 147 }) Osc(b, 0, f, 1.6f, Wave.Saw, .1f, f * .5f); Add("caught", b);
            b = Buf(.9f); float[] wf = { 523, 659, 784, 1046 }; for (int k = 0; k < 4; k++) Osc(b, k * .12f, wf[k], .45f, Wave.Tri, .12f); Add("win", b);
            b = Buf(.3f); float[] cu = { 659, 784, 988 }; for (int k = 0; k < 3; k++) Osc(b, k * .05f, cu[k], .15f, Wave.Tri, .07f); Add("comboUp", b);
            // gouttes du robinet (une note par position du motif) et filet d'eau des notes longues
            float[] pl = { 784, 880, 1046, 1175, 1318, 1568 };
            for (int k = 0; k < pl.Length; k++)
            {
                b = Buf(.2f); Osc(b, 0, pl[k] * 1.6f, .05f, Wave.Sine, .12f, pl[k] * .9f); Noise(b, 0, .04f, Filt.BP, 3000, .12f, 4); Add("plic" + k, b);
                b = Buf(.25f); Osc(b, 0, pl[k], .18f, Wave.Tri, .1f); Add("note" + k, b);
            }
            b = Buf(1.2f); Noise(b, .03f, 1f, Filt.BP, 1800, .1f, 2); Osc(b, .03f, 392, 1f, Wave.Sine, .04f); Add("stream", b);
            b = Buf(.5f); float[] ep = { 784, 988, 1175, 1568 }; for (int k = 0; k < 4; k++) Osc(b, k * .06f, ep[k], .2f, Wave.Tri, .09f); Add("echoPerfect", b);
            BuildScary();
        }

        // ---------------- sons qui font peur ----------------
        // Graves et étouffés plutôt qu'aigus : coups dans les murs, grattements, chuchotements, grognements.
        void BuildScary()
        {
            float[] b;
            // screamer : cri rauque désaccordé qui retombe, souffle saturé, coup sourd dans le grave
            b = Buf(1.4f); Shriek(b, 1.25f, .5f); Kick(b, 0, 1, 70, 24); Noise(b, 0, .9f, Filt.LP, 400, .5f); Drive(b, 2.2f, .9f); Add("screamer", b);
            b = Buf(.45f); GlitchBuzz(b, .4f, .22f); Add("glitch", b);
            b = Buf(2.4f); Whisper(b, 2.2f, .55f); Add("whisper", b);
            b = Buf(1.6f); Scratch(b, 1.4f, .5f); Add("scratch", b);
            b = Buf(1f); for (int k = 0; k < 3; k++) { Kick(b, k * .24f, .75f, 75, 36); Noise(b, k * .24f, .12f, Filt.LP, 500, .35f); } Add("knock3", b);
            b = Buf(2.8f); Groan(b, 2.6f, .32f); Add("groan", b);
            b = Buf(1f); Kick(b, 0, .9f, 58, 26); Noise(b, 0, .6f, Filt.LP, 180, .5f); Add("thud", b);
            b = Buf(2f); Osc(b, 0, 90, 1.8f, Wave.Sine, .8f, 24); Noise(b, 0, 1.6f, Filt.LP, 140, .45f); Osc(b, 0, 180, 1.4f, Wave.Saw, .06f, 60, .005f, Filt.LP, 600, 120, 1.4f); Add("boom", b);
            b = Buf(.7f); Kick(b, 0, .9f, 62, 34); Kick(b, .2f, .6f, 58, 32); Add("heart", b);
            b = Buf(2.3f); Osc(b, 0, 330, 1.9f, Wave.Saw, .03f, 300, .35f, Filt.BP, 900, 700, 2f); Osc(b, 0, 349, 1.9f, Wave.Saw, .025f, 290, .35f, Filt.BP, 900, 700, 2f); Noise(b, 0, 2f, Filt.BP, 250, .18f, 2, 180); Add("creakLong", b);
        }

        // cri : scies désaccordées avec un vibrato nerveux, qui retombent, dans un passe-bande médium
        void Shriek(float[] b, float dur, float vol)
        {
            float[] fs = { 470, 498, 523, 740 };
            double[] ph = new double[fs.Length];
            var bq = new Biquad(); bq.Set(Filt.BP, 1300, .9f, sr);
            var nq = new Biquad(); nq.Set(Filt.BP, 2000, .6f, sr);
            int n = Mathf.Min(b.Length, (int)(dur * sr));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr, u = t / dur;
                float g = vol * Mathf.Min(1, t / .02f) * (1 - u * u);
                float x = 0;
                for (int k = 0; k < fs.Length; k++)
                {
                    float f = fs[k] * (1 - .35f * u) * (1 + .035f * Mathf.Sin(2 * Mathf.PI * 7.5f * t + k));
                    ph[k] += f / sr; x += Shape(Wave.Saw, ph[k]) * .3f;
                }
                b[i] += (bq.Run(x) * 1.6f + nq.Run((float)(rnd.NextDouble() * 2 - 1)) * .6f) * g;
            }
        }

        // saturation douce (tanh), pour un son sale et compact
        static void Drive(float[] b, float k, float outVol)
        {
            float norm = (float)Math.Tanh(k);
            for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * k) / norm * outVol;
        }

        // grésillement numérique : morceaux de bourdonnement et de bruit écrasé, coupés au hasard
        void GlitchBuzz(float[] b, float dur, float vol)
        {
            int n = Mathf.Min(b.Length, (int)(dur * sr)), chunk = sr / 40;
            float[] fq = { 50, 100, 150, 400 };
            int mode = 0; float f = 50, hold = 0; double ph = 0;
            for (int i = 0; i < n; i++)
            {
                if (i % chunk == 0) { mode = rnd.Next(4); f = fq[rnd.Next(fq.Length)]; }
                float t = (float)i / sr, g = vol * (1 - t / dur);
                float x;
                if (mode == 0) x = 0;
                else if (mode == 1) { ph += f / sr; x = Shape(Wave.Square, ph); }
                else { if (i % (mode == 2 ? 24 : 6) == 0) hold = (float)(rnd.NextDouble() * 2 - 1); x = hold; }
                b[i] += x * g;
            }
        }

        // chuchotement : bruit filtré haut, découpé en syllabes
        void Whisper(float[] b, float dur, float vol)
        {
            var bq = new Biquad(); var lo = new Biquad(); lo.Set(Filt.BP, 1300, 2, sr);
            int n = Mathf.Min(b.Length, (int)(dur * sr));
            var starts = new List<(float s, float l, float a)>();
            for (float s0 = .05f; s0 < dur - .2f; s0 += .16f + (float)rnd.NextDouble() * .2f)
                starts.Add((s0, .1f + (float)rnd.NextDouble() * .16f, .5f + (float)rnd.NextDouble() * .5f));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                if ((i & 31) == 0) bq.Set(Filt.BP, 2600 + 1500 * Mathf.Sin(t * 3.1f) * Mathf.Sin(t * 1.7f), 3, sr);
                float env = 0;
                foreach (var st in starts) if (t >= st.s && t < st.s + st.l) { float u = (t - st.s) / st.l; env = Mathf.Max(env, st.a * Mathf.Sin(Mathf.PI * u)); }
                float fade = Mathf.Min(1, t / .3f) * Mathf.Min(1, (dur - t) / .4f);
                float x = (float)(rnd.NextDouble() * 2 - 1);
                b[i] += (bq.Run(x) + lo.Run(x) * .35f) * env * fade * vol;
            }
        }

        // ongles sur le bois : coups de bruit serrés, irréguliers
        void Scratch(float[] b, float dur, float vol)
        {
            var hi = new Biquad(); hi.Set(Filt.BP, 3200, 2.5f, sr);
            var mid = new Biquad(); mid.Set(Filt.BP, 900, 1.5f, sr);
            int n = Mathf.Min(b.Length, (int)(dur * sr));
            float next = 0, start = -1, len = .1f, amp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                if (t >= next)
                {
                    start = t; len = .06f + (float)rnd.NextDouble() * .09f;
                    amp = rnd.NextDouble() < .15 ? 0 : .5f + (float)rnd.NextDouble() * .5f;
                    next = t + len + (float)rnd.NextDouble() * .05f;
                }
                float u = (t - start) / len, g = u < 1 ? amp * (1 - u) * (1 - u) * Mathf.Min(1, u * 20) : 0;
                float x = (float)(rnd.NextDouble() * 2 - 1);
                b[i] += (hi.Run(x) + mid.Run(x) * .5f) * g * vol * Mathf.Min(1, (dur - t) / .2f);
            }
        }

        // grognement grave, lent et tremblant (quelqu'un derrière le mur)
        void Groan(float[] b, float dur, float vol)
        {
            var bq = new Biquad(); bq.Set(Filt.LP, 380, .9f, sr);
            double p1 = 0, p2 = 0;
            int n = Mathf.Min(b.Length, (int)(dur * sr));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr, u = t / dur;
                float f = 70 * (1 + .06f * Mathf.Sin(2 * Mathf.PI * 1.3f * t) + .02f * Mathf.Sin(2 * Mathf.PI * 11 * t)) * (1 - .15f * u);
                p1 += f / sr; p2 += f * 1.5f / sr;
                float g = vol * Mathf.Min(1, t / .5f) * Mathf.Min(1, (dur - t) / .8f);
                b[i] += bq.Run(Shape(Wave.Saw, p1) + Shape(Wave.Saw, p2) * .4f + (float)(rnd.NextDouble() - .5) * .3f) * g;
            }
        }

        // ---------------- synthèse ----------------
        enum Wave { Sine, Square, Saw, Tri }
        enum Filt { None, LP, HP, BP }

        float[] Buf(float sec) => new float[Mathf.CeilToInt(sec * sr)];
        void Add(string name, float[] b) => clips[name] = Make(name, b);
        AudioClip Make(string name, float[] b)
        {
            var c = AudioClip.Create(name, b.Length, 1, sr, false);
            c.SetData(b, 0);
            return c;
        }

        // enveloppe du proto : montée exponentielle en a secondes jusqu'à p, puis descente en d secondes
        static float Env(float t, float a, float p, float d)
        {
            if (t < 0) return 0;
            if (t < a) return 1e-4f * Mathf.Pow(p / 1e-4f, t / a);
            float u = (t - a) / d;
            if (u > 1.2f) return 0;
            return p * Mathf.Pow(1e-4f / p, u);
        }

        static float Shape(Wave w, double ph)
        {
            double x = ph - Math.Floor(ph);
            switch (w)
            {
                case Wave.Sine: return (float)Math.Sin(2 * Math.PI * x);
                case Wave.Square: return x < .5 ? 1f : -1f;
                case Wave.Saw: return (float)(2 * x - 1);
                default: return (float)(x < .5 ? 4 * x - 1 : 3 - 4 * x);
            }
        }

        void Osc(float[] b, float t0, float f0, float dur, Wave w, float vol, float f1 = 0, float a = .005f,
                 Filt filt = Filt.None, float cut0 = 0, float cut1 = 0, float cutDur = 0)
        {
            int s0 = (int)(t0 * sr), n = (int)((a + dur + .05f) * sr);
            double ph = 0;
            var bq = new Biquad();
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = (float)i / sr;
                float f = f1 > 0 ? f0 * Mathf.Pow(f1 / f0, Mathf.Min(1, t / dur)) : f0;
                ph += f / sr;
                float x = Shape(w, ph);
                if (filt != Filt.None)
                {
                    if ((i & 31) == 0)
                    {
                        float c = cut1 > 0 ? cut0 * Mathf.Pow(cut1 / cut0, Mathf.Min(1, t / cutDur)) : cut0;
                        bq.Set(filt, c, .707f, sr);
                    }
                    x = bq.Run(x);
                }
                b[s0 + i] += x * Env(t, a, vol, dur);
            }
        }

        void Kick(float[] b, float t0, float vol, float f0, float f1) => Osc(b, t0, f0, .3f, Wave.Sine, vol, f1, .003f);

        void Noise(float[] b, float t0, float dur, Filt filt, float freq, float vol, float q = 1, float f2 = 0)
        {
            int s0 = (int)(t0 * sr), n = (int)((dur + .05f) * sr);
            var bq = new Biquad();
            for (int i = 0; i < n && s0 + i < b.Length; i++)
            {
                float t = (float)i / sr;
                if ((i & 31) == 0)
                {
                    float f = f2 > 0 ? freq * Mathf.Pow(f2 / freq, Mathf.Min(1, t / dur)) : freq;
                    bq.Set(filt, f, filt == Filt.BP ? q : .707f, sr);
                }
                float x = (float)(rnd.NextDouble() * 2 - 1);
                b[s0 + i] += bq.Run(x) * Env(t, .003f, vol, dur);
            }
        }

        // nappe : trois scies légèrement désaccordées dans un passe-bas, enveloppe lente
        void Pad(float[] b, float f, float dur, float vol, float cut)
        {
            var bq = new Biquad();
            bq.Set(Filt.LP, cut, .707f, sr);
            double ph = rnd.NextDouble();
            float det = Mathf.Pow(2, ((float)rnd.NextDouble() - .5f) * 14 / 1200f);
            int n = Mathf.Min(b.Length, (int)(dur * sr));
            float a = dur * .3f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                ph += f * det / sr;
                float g = t < a ? 1e-4f * Mathf.Pow(vol / 1e-4f, t / a) : vol * Mathf.Pow(1e-4f / vol, (t - a) / (dur - a));
                b[i] += bq.Run(Shape(Wave.Saw, ph)) * g;
            }
        }

        // couinement : onde carrée qui monte, avec un vibrato rapide
        void Squeak(float[] b)
        {
            double ph = 0;
            int n = Mathf.Min(b.Length, (int)(.35f * sr));
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float f = Mathf.Lerp(1100, 1700, Mathf.Min(1, t / .25f)) + 120 * Mathf.Sin(2 * Mathf.PI * 38 * t);
                ph += f / sr;
                b[i] += Shape(Wave.Square, ph) * Env(t, .01f, .09f, .28f);
            }
        }

        void Breath(float[] b)
        {
            var bq = new Biquad();
            bq.Set(Filt.BP, 420, 1.2f, sr);
            for (int i = 0; i < b.Length; i++)
            {
                float t = (float)i / sr;
                float g = t < .7f ? 1e-4f * Mathf.Pow(.35f / 1e-4f, t / .7f) : .35f * Mathf.Pow(1e-4f / .35f, Mathf.Min(1, (t - .7f) / .8f));
                b[i] += bq.Run((float)(rnd.NextDouble() * 2 - 1)) * g;
            }
        }

        class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            bool pass = true;

            public void Set(Filt type, float f, float q, int sr)
            {
                if (type == Filt.None) { pass = true; return; }
                pass = false;
                f = Mathf.Clamp(f, 10, sr * .45f);
                float w = 2 * Mathf.PI * f / sr, c = Mathf.Cos(w), s = Mathf.Sin(w), al = s / (2 * q);
                float B0, B1, B2;
                if (type == Filt.LP) { B0 = (1 - c) / 2; B1 = 1 - c; B2 = (1 - c) / 2; }
                else if (type == Filt.HP) { B0 = (1 + c) / 2; B1 = -(1 + c); B2 = (1 + c) / 2; }
                else { B0 = al; B1 = 0; B2 = -al; }
                float A0 = 1 + al;
                b0 = B0 / A0; b1 = B1 / A0; b2 = B2 / A0; a1 = -2 * c / A0; a2 = (1 - al) / A0;
            }

            public float Run(float x)
            {
                if (pass) return x;
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }
    }
}
