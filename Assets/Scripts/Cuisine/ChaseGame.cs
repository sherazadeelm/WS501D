using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // La poursuite (dernière partie), reprise du prototype web.
    // Le savon court tout seul dans un long couloir, en rythme : chaque temps de musique = 3 m.
    // Le tueur est juste derrière. On esquive (◀ ▶ changer de voie, ▲ sauter, ▼ glisser), on passe par la bonne porte,
    // on ramasse de l'eau, et on enchaîne des SÉRIES de taches en rythme (décompte « PRÊT… 2, 1 », puis une tache par note).
    // Une série parfaite fait reculer le tueur. La musique accélère tous les 16 temps.
    // Perdu : plus de vies, ou il te rattrape. Gagné : atteindre la sortie.
    // Le couloir (obstacles, taches, portes) est tiré au hasard à chaque partie.
    public class ChaseGame : MonoBehaviour
    {
        public enum Phase { Wait, Run, Over }

        [Header("Liens (posés par le constructeur de scène)")]
        public InputActionAsset controls;
        public BeatClock clock;
        public ProcSfx sfx;
        public Fx fx;
        public ChaseHud hud;
        public Camera cam;
        public Transform soap, soapBody;
        public Renderer beatRing;
        public Light soapLight;
        public Transform killer;
        public Light killerLight;
        [Tooltip("Lumière au bout du couloir : allumée seulement à l'approche, pour garder au plus 2 lumières temps réel")]
        public Light exitLight;
        public Material wood, dark, doorLit, stainMat, ringMat, waterMat, trailMat;

        [Header("Règles")]
        [Tooltip("Longueur du couloir, en temps de musique (3 m par temps)")]
        public int lengthBeats = 132;
        [Tooltip("Mètres parcourus par temps")]
        public float metersPerBeat = 3;
        [Tooltip("Le tempo monte de tant de BPM tous les 16 temps…")]
        public float bpmStep = 10;
        [Tooltip("… jusqu'à ce maximum au-dessus du tempo de départ")]
        public float bpmMaxAdd = 60;
        public int startLives = 3;
        [Tooltip("Ce que le tueur regagne à chaque temps (mètres)")]
        public float killerGain = .12f;
        [Tooltip("Distance du tueur au départ (m) ; à 0, il t'attrape")]
        public float startKillerDistance = 7;
        [Tooltip("Eau au départ (la traînée savonneuse en coûte 25)")]
        public float startWater = 60;
        [Tooltip("Mode test : on ne peut pas perdre")]
        public bool godMode;

        [Header("État (lecture seule)")]
        public Phase phase = Phase.Wait;
        public int score, combo, maxCombo, onBeat, cleaned, lives;
        public float water, kd, dist;

        public class Obs { public float k, z, x, good; public string type; public bool done, cleaned, lookHid; public readonly List<GameObject> objs = new List<GameObject>(); public Transform ring; public Run run; }
        public class Run { public int k0; public string name; public readonly List<Obs> notes = new List<Obs>(); public int hits; public bool failed, resolved; }

        readonly List<Obs> obs = new List<Obs>();
        readonly List<Run> runs = new List<Run>();
        readonly Queue<double> scrubPresses = new Queue<double>();
        InputAction move, jump, crouch, scrub, power, submit, look;
        System.Random rng;
        float baseBpm, x, y, vy, latV, camX, camY, camRoll, lookK, fovKick, fovRun, shake, bump, lightBoost, baseFov = 62;
        // on arrive de la transition du salon (le monstre fonce sur nous) : la caméra commence face à lui, puis pivote vers le couloir
        public static bool FromSalon;
        bool turnIn;
        double slideUntil, speedUpAt, nextBeat, waitDsp;
        int beatIdx, lastBeatSeen = int.MinValue, best;
        bool lookScared, camInit;
        Transform[] arms;
        Vector3 camPos;
        readonly List<(Transform t, float life)> trails = new List<(Transform, float)>();
        Vector3 soapBase;

        const float Lane = 1.8f, HalfW = 2.8f;
        double Spb => clock.Spb;
        public double ScrubWindow => clock.windowMs / 1000.0 * 1.5;
        public float ExitDistance => lengthBeats * metersPerBeat;
        public double BeatIn(double t) => (t - clock.T0) / Spb;
        public double NoteTime(Obs o) => clock.T0 + o.k * Spb;
        float Mult => 1 + Mathf.Min(3, Mathf.Floor(combo / 5f) * .5f);

        static readonly (string name, float[] o, bool zig)[] RUNS =
        {
            ("SÉRIE ×4", new[] { 0f, 1, 2, 3 }, false),
            ("SÉRIE ×5", new[] { 0f, 1, 1.5f, 2, 3 }, false),
            ("SÉRIE ×5", new[] { 0f, .5f, 1, 2, 3 }, false),
            ("ZIGZAG ×4", new[] { 0f, 1, 2, 3 }, true),
            ("SÉRIE ×6", new[] { 0f, .5f, 1, 2, 2.5f, 3 }, false),
            ("ZIGZAG ×5", new[] { 0f, 1, 1.5f, 2.5f, 3 }, true),
            ("SÉRIE ×6", new[] { 0f, 1, 1.5f, 2, 2.5f, 3.5f }, false),
        };

        void Start()
        {
            var map = controls.FindActionMap("Cuisine", true);
            gameMap = map;
            StickFix.Apply(controls);
            move = map.FindAction("Move", true); jump = map.FindAction("Jump", true); crouch = map.FindAction("Crouch", true);
            scrub = map.FindAction("Scrub", true); power = map.FindAction("Power", true); submit = map.FindAction("Submit", true);
            look = map.FindAction("Look", false);
            scrub.performed += OnScrubPerformed;   // retiré dans OnDestroy (l'asset survit aux scènes)
            map.Enable();

            rng = new System.Random(DailyNight.Seed("poursuite"));   // nuit du jour
            if (!exitLight) { var el = GameObject.Find("Lumiere de la sortie"); if (el) exitLight = el.GetComponent<Light>(); }
            // nuit suivante : plus rapide, plus long, il part plus près et rattrape plus vite
            if (Night.Level > 0)
            {
                clock.bpm += Night.Grow(8, 40);
                bpmMaxAdd += Night.Grow(10, 50);
                lengthBeats += Mathf.RoundToInt(Night.Grow(12, 72));
                startKillerDistance = Mathf.Max(4, startKillerDistance - Night.Grow(.5f, 3));
                killerGain += Night.Grow(.025f, .13f);
            }
            baseBpm = clock.bpm;
            lives = startLives; kd = startKillerDistance; water = startWater;
            score = CuisineGame.CarryScore; CuisineGame.CarryScore = 0;
            turnIn = FromSalon; FromSalon = false;
            best = PlayerPrefs.GetInt("cuisine-best", 0);
            soapBase = soapBody ? soapBody.localScale : Vector3.one;
            arms = killer ? killer.GetComponentsInChildren<Transform>(true).Where(c => c.name == "Bras").ToArray() : new Transform[0];
            if (killer) killer.gameObject.SetActive(true);
            // taches des séries : la même éclaboussure de sang rouge foncé que dans les pièces
            var blood = Stain.Blood(false, 0);
            if (blood && stainMat)
                stainMat = Stain.BloodMaterial(blood);
            if (ringMat) { ringMat = new Material(ringMat); var rw = OsdKit.White; rw.a = ringMat.GetColor("_BaseColor").a; ringMat.SetColor("_BaseColor", rw); }
            BuildCorridor();

            if (beatRing) { var bc = OsdKit.White; bc.a = beatRing.material.GetColor("_BaseColor").a; beatRing.material.SetColor("_BaseColor", bc); }
            hud.Build(this);
            sfx.BuildMusic(Spb);
            phase = Phase.Wait;
            waitDsp = AudioSettings.dspTime;
            x = 0; y = 0;
            PlaceSoap(0, 0);
            hud.Banner(Night.Level > 0 ? "POURSUITE · " + Night.Label : "POURSUITE", Pad.Scrub, 3600f, "#ff4040");   // le bouton à presser, sans phrase
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int BrowserAudioRunning();
        bool AudioUnlocked() => BrowserAudioRunning() == 1;
#else
        bool AudioUnlocked() => AudioSettings.dspTime > waitDsp + .05;
#endif

        InputActionMap gameMap;
        readonly StartGate gate = new StartGate();

        void Begin()
        {
            // réglages du back-office de la borne (extradata Anatidae) : 1 = normal
            clock.speed = Anatidae.Speed;
            clock.windowMs *= Anatidae.Tolerance;
            // quatre temps de décompte (3, 2, 1, COURS !) avant le départ
            clock.StartAt(4 * Spb + .1);
            nextBeat = clock.T0 - 4 * Spb; beatIdx = -4;
            phase = Phase.Run;
            sfx.Play("scream");
            Screamer.Play(Screamer.Kind.Glitch, .6f);
            var fr = gameObject.AddComponent<Frissons>();
            fr.sfx = sfx; fr.active = () => phase == Phase.Run;
            fr.firstDelay = 9; fr.minGap = 6; fr.maxGap = 11; fr.glitchChance = .08f;
            fr.pool = new[] { "whisper", "scratch", "groan", "heart", "boom" };
            Frissons.House(gameObject, sfx, () => phase == Phase.Run, false);   // ses pas à lui s'entendent déjà
            // les commandes en une rangée de pictos : esquiver, sauter, glisser, frotter, se retourner
            hud.Banner("", Pad.LeftRight + "    " + Pad.Up + "    " + Pad.Down + "    " + Pad.Scrub + "    " + Pad.Look, 4.2f, "#ff4040");
        }

        // ---------------- le couloir, tiré au hasard ----------------
        float ZOf(int k) => k * metersPerBeat;

        void BuildCorridor()
        {
            var root = new GameObject("Couloir (tiré au hasard)").transform;
            int k = 12, nextRun = 16, runIdx = 0, L = lengthBeats;
            float[] lanes = { -Lane, 0, Lane };
            while (k < L - 8)
            {
                if (k >= nextRun && k + 6 < L - 6)
                {
                    var R = RUNS[Mathf.Min(runIdx, RUNS.Length - 1)];
                    float lane = lanes[rng.Next(3)], l2 = lane == 0 ? Lane : 0;
                    var run = new Run { k0 = k + 2, name = R.name };
                    for (int i = 0; i < R.o.Length; i++)
                    {
                        float off = R.o[i];
                        var o = StainObs(root, run.k0 + off, R.zig && i % 2 == 1 ? l2 : lane);
                        o.run = run; run.notes.Add(o);
                    }
                    runs.Add(run); runIdx++;
                    k = run.k0 + Mathf.CeilToInt(R.o[R.o.Length - 1]) + 3; nextRun = k + (runIdx < 3 ? 8 : 6);
                    continue;
                }
                string type;
                if (k % 24 == 0) type = "doors";
                else { double r = rng.NextDouble(); type = r < .27 ? "low" : r < .52 ? "high" : r < .7 ? "left" : r < .88 ? "right" : "water"; }
                var ob = new Obs { k = k, z = ZOf(k), type = type };
                float z = ob.z;
                switch (type)
                {
                    case "low": ob.objs.Add(Box(root, "Planche basse (sauter)", -3.5f, 0, z - .3f, 3.5f, .55f, z + .3f, wood)); break;
                    case "high":
                        ob.objs.Add(Box(root, "Planche haute (glisser)", -3.5f, .62f, z - .25f, 3.5f, 1.02f, z + .25f, wood));
                        foreach (var px in new[] { -3.3f, 3.3f }) ob.objs.Add(Box(root, "Pied", px - .1f, 0, z - .1f, px + .1f, .62f, z + .1f, wood));
                        break;
                    case "left": ob.objs.Add(Box(root, "Meuble à gauche (passer à droite)", -3.5f, 0, z - .5f, .3f, 1.3f, z + .5f, wood)); break;
                    case "right": ob.objs.Add(Box(root, "Meuble à droite (passer à gauche)", -.3f, 0, z - .5f, 3.5f, 1.3f, z + .5f, wood)); break;
                    case "water":
                        ob.x = lanes[rng.Next(3)];
                        ob.objs.Add(Quad(root, "Flaque", new Vector3(ob.x, .03f, z), 2, waterMat));
                        break;
                    case "doors":
                        ob.good = rng.NextDouble() < .5 ? -Lane : Lane;
                        ob.objs.Add(Box(root, "Cloison", -3.5f, 0, z - .2f, -2.6f, 4, z + .2f, dark));
                        ob.objs.Add(Box(root, "Cloison", -1, 0, z - .2f, 1, 4, z + .2f, dark));
                        ob.objs.Add(Box(root, "Cloison", 2.6f, 0, z - .2f, 3.5f, 4, z + .2f, dark));
                        ob.objs.Add(Box(root, "Linteau", -3.5f, 2.7f, z - .2f, 3.5f, 4, z + .2f, dark));
                        ob.objs.Add(Box(root, "Mauvaise porte (fermée)", -ob.good - .8f, 0, z - .05f, -ob.good + .8f, 2.7f, z + .05f, dark));
                        var lit = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(lit.GetComponent<Collider>());
                        lit.name = "Bonne porte (éclairée)"; lit.transform.SetParent(root, false);
                        lit.transform.SetPositionAndRotation(new Vector3(ob.good, 1.35f, z + .3f), Quaternion.Euler(0, 180, 0));
                        lit.transform.localScale = new Vector3(1.6f, 2.7f, 1); lit.GetComponent<Renderer>().sharedMaterial = doorLit;
                        ob.objs.Add(lit);
                        break;
                }
                obs.Add(ob);
                k += type == "doors" ? 4 : k < 44 ? (rng.Next(2) == 0 ? 3 : 4) : (Night.Level >= 2 ? new[] { 2, 2, 3, 3 } : new[] { 2, 3, 3, 4 })[rng.Next(4)];   // obstacles plus serrés à partir de la 3e nuit
                if (k > nextRun - 2 && k < nextRun) k = nextRun;
            }
            obs.Sort((a, b) => a.z.CompareTo(b.z));
        }

        Obs StainObs(Transform root, float kk, float lx)
        {
            var o = new Obs { type = "stain", k = kk, x = lx, z = kk * metersPerBeat };   // k : temps (demi-temps possibles)
            o.objs.Add(Quad(root, "Tache (série)", new Vector3(lx, .03f, o.z), 2.3f, stainMat));
            var rg = Quad(root, "Anneau", new Vector3(lx, .04f, o.z), 1.9f, ringMat);
            o.ring = rg.transform; o.objs.Add(rg);
            obs.Add(o);
            return o;
        }

        static GameObject Box(Transform p, string name, float x1, float y1, float z1, float x2, float y2, float z2, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(p, false);
            g.transform.localPosition = new Vector3((x1 + x2) / 2, (y1 + y2) / 2, (z1 + z2) / 2);
            g.transform.localScale = new Vector3(x2 - x1, y2 - y1, z2 - z1);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static GameObject Quad(Transform p, string name, Vector3 pos, float size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(g.GetComponent<Collider>());
            g.name = name; g.transform.SetParent(p, false);
            g.transform.SetPositionAndRotation(pos, Quaternion.Euler(90, 0, 0));
            g.transform.localScale = new Vector3(size, size, 1);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        // ---------------- boucle ----------------
        void Update()
        {
            float dt = Mathf.Min(.05f, Time.deltaTime);
            double t = clock.Now;
            if (phase != Phase.Run) scrubPresses.Clear();

            if (phase == Phase.Wait)
            {
                // on arrive du salon : la scène s'est chargée sous le film de transition, on démarre à la dernière image
                if (turnIn && Screamer.FilmPlaying) { Visuals(t, dt); return; }
                if (gate.Ready(AudioUnlocked(), StartGate.AnyPressed(gameMap), false)) Begin();
                else { Visuals(t, dt); return; }
            }
            if (phase == Phase.Over)
            {
                // fin de la partie (pas une nuit gagnée en mode sans fin) : record de la borne ?
                if (hud.EndVisible && !scoreAsked && !(won && Night.Endless)) { scoreAsked = true; ScoreEntry.AskIfRecord(hud.font, controls, score); }
                if (hud.EndVisible && !ScoreEntry.Blocking && submit.WasPressedThisFrame()) Restart();
                // l'image reste figée à l'instant de la fin : le savon ne continue pas à courir
                Visuals(overAt, dt);
                return;
            }

            // musique (accélère tous les 16 temps)
            while (nextBeat < AudioClock.Dsp + .12)
            {
                if (beatIdx > 0 && beatIdx % 16 == 0)
                {
                    float bpm = Mathf.Min(baseBpm + bpmMaxAdd, baseBpm + bpmStep * (beatIdx / 16));
                    float sp = bpm / baseBpm * Anatidae.Speed;
                    if (Mathf.Abs(sp - clock.speed) > 1e-4f) { clock.SetSpeed(nextBeat, sp); speedUpAt = nextBeat; }
                }
                if (nextBeat >= AudioClock.Dsp - .05) sfx.ScheduleBeat(Mathf.Max(0, beatIdx), nextBeat, Spb, beatIdx < 0 ? 0 : 3);
                nextBeat += Spb; beatIdx++;
            }

            var bd = clock.BeatDelta(t);
            if (bd.n != lastBeatSeen) { lastBeatSeen = bd.n; OnBeat(bd.n); }

            while (scrubPresses.Count > 0)
            {
                double age = System.Math.Max(0, InputState.currentTime - scrubPresses.Dequeue());
                if (age > .25) age = 0;
                OnScrub(t - age);
            }
            if (jump.WasPressedThisFrame() && y <= .01f) { vy = 7; sfx.Play("jump"); }
            if (crouch.WasPressedThisFrame() && t >= slideUntil) { slideUntil = t + .6; sfx.Play("slide"); }
            if (power.WasPressedThisFrame()) OnPower(t);
            if (look != null && look.WasPressedThisFrame()) sfx.Play("slide", .5f);

            Rules(t, dt);
            Visuals(t, dt);
        }

        void OnBeat(int n)
        {
            bump = n % 4 == 0 ? .06f : .03f;
            if (n < 0 && n >= -3) { hud.BigText((-n).ToString(), "#ffffff"); sfx.Play("tickLo"); }
            if (n == 0) { hud.BigText("COURS !", "#ff4040"); sfx.Play("tickHi"); }
            if (n >= 0) { kd = Mathf.Min(8, kd + killerGain); if (n % 2 == 0) sfx.Play("step", Mathf.Lerp(1, .3f, kd / 8)); }   // il court derrière : plus il est près, plus c'est fort
            // décompte de la série qui arrive : deux « tic » avant la première tache
            foreach (var r in runs) if (n == r.k0 - 2 || n == r.k0 - 1) sfx.Play(n == r.k0 - 1 ? "tickHi" : "tickLo", .8f);
        }

        void Rules(double t, float dt)
        {
            if (speedUpAt > 0 && t >= speedUpAt) { speedUpAt = 0; hud.Pop("PLUS VITE !", "#ff5a5a"); fovKick = 7; }
            double p = BeatIn(t);
            float z = (float)System.Math.Max(-4, p) * metersPerBeat;
            dist = (float)System.Math.Max(0, p) * metersPerBeat;
            float sp01 = Mathf.Clamp01((metersPerBeat / (float)Spb - 7) / 3f);

            float sx = move.ReadValue<float>();
            if (TrailerFlags.Auto) sx = AutoPilot(t, z);
            latV += (sx * (7.5f + 2.5f * sp01) - latV) * Mathf.Min(1, dt * 12);
            x = Mathf.Clamp(x + latV * dt, -HalfW, HalfW); if (Mathf.Abs(x) >= HalfW) latV = 0;
            vy -= 24 * dt; y = Mathf.Max(0, y + vy * dt); if (y == 0) vy = 0;
            bool sliding = t < slideUntil;
            double wS = ScrubWindow;

            foreach (var o in obs)
            {
                if (o.done || z < o.z) continue;
                if (o.type == "stain" && t < NoteTime(o) + wS) continue;    // on peut frotter un peu en retard
                o.done = true;
                switch (o.type)
                {
                    case "low": if (y > .45f) Dodge("SAUT", 80); else Hurt("AÏE"); break;
                    case "high": if (sliding) Dodge("GLISSE", 80); else Hurt("AÏE"); break;
                    case "left": if (x > .9f) score += 50; else Hurt("AÏE"); break;
                    case "right": if (x < -.9f) score += 50; else Hurt("AÏE"); break;
                    case "doors": if (Mathf.Abs(x - o.good) < .95f) { Dodge("BONNE PORTE", 200); sfx.Play("door"); } else Hurt("MAUVAISE PORTE"); break;
                    case "water":
                        if (Mathf.Abs(x - o.x) < 1.2f) { water = Mathf.Min(100, water + 45); sfx.Play("glug"); hud.Pop("+ EAU", "#5bb8ff"); Hide(o); }
                        break;
                    case "stain":
                        if (!o.cleaned)
                        {
                            water = Mathf.Max(0, water - 8); ComboBreak(); sfx.Play("squeak"); hud.Pop("RATÉ", "#ff9a3c");
                            if (o.run != null) { o.run.failed = true; RunCheck(o.run); }
                        }
                        break;
                }
            }

            if ((lives <= 0 || kd <= 0) && !godMode) { EndGame(false); return; }
            if (godMode && (lives <= 0 || kd <= 0)) { lives = Mathf.Max(1, lives); kd = 3; }
            if (p > lengthBeats + 1) EndGame(true);

            for (int i = trails.Count - 1; i >= 0; i--)
            {
                var tr = trails[i]; tr.life -= dt; trails[i] = tr;
                if (tr.life <= 0) { Destroy(tr.t.gameObject); trails.RemoveAt(i); }
            }
        }

        // pilote automatique (tournage de la bande-annonce) : se place dans la bonne voie, saute, glisse, frotte pile sur les notes
        float AutoPilot(double t, float z)
        {
            float speed = metersPerBeat / (float)Spb, want = 0;
            Obs next = null;
            foreach (var o in obs) if (!o.done && o.z > z - .5f && o.z < z + 14) { next = o; break; }
            if (next != null)
            {
                float ahead = next.z - z;
                switch (next.type)
                {
                    case "left": want = Lane; break;
                    case "right": want = -Lane; break;
                    case "doors": want = next.good; break;
                    case "water": case "stain": want = next.x; break;
                    case "low": want = x; if (ahead < speed * .2f && y <= .01f) { vy = 7; sfx.Play("jump"); } break;
                    case "high": want = x; if (ahead < speed * .25f && t >= slideUntil) { slideUntil = t + .6; sfx.Play("slide"); } break;
                }
            }
            foreach (var o in obs)
                if (!o.done && o.type == "stain" && t >= NoteTime(o) && Mathf.Abs(o.x - x) < 1.7f) OnScrub(NoteTime(o));
            return Mathf.Clamp((want - x) * 2.5f, -1, 1);
        }

        void Dodge(string msg, int pts) { score += Mathf.RoundToInt(pts * Mult); ComboUp(); hud.Pop(msg, msg == "BONNE PORTE" ? "#f1eeea" : "#f1eeea"); }

        void Hurt(string msg)
        {
            if (godMode) { hud.Flash(.4f, "#ff0010"); hud.Pop(msg, "#ff6060"); return; }
            lives--; kd -= 2.2f; ComboBreak(); sfx.Play("crash"); hud.Flash(.55f, "#ff0010"); shake = .45f; fovKick = -6; hud.Pop(msg, "#ff6060");
        }

        void Hide(Obs o) { foreach (var g in o.objs) if (g) g.SetActive(false); }

        void OnScrub(double t)
        {
            if (phase != Phase.Run) return;
            double w = ScrubWindow, bd = double.MaxValue;
            Obs best = null;
            foreach (var o in obs)
            {
                if (o.done || o.type != "stain" || Mathf.Abs(o.x - x) >= 1.7f) continue;
                double d = System.Math.Abs(NoteTime(o) - t);
                if (d <= w && d < bd) { bd = d; best = o; }
            }
            if (best == null) { ComboBreak(); sfx.Play("squeak"); hud.Pop("COUIC !", "#ff9a3c"); return; }
            best.done = true; best.cleaned = true; Hide(best);
            onBeat++; cleaned++; score += Mathf.RoundToInt(150 * Mult);
            int i = best.run != null ? best.run.notes.IndexOf(best) : 0;
            sfx.Play("scrubPerfect"); sfx.Play("note" + (i % 6), .9f);
            hud.Pop(best.run != null ? $"{i + 1} / {best.run.notes.Count}" : "NETTOYÉ", "#f1eeea");
            fx.Burst(new Vector3(best.x, .3f, best.z), 16, "#ffffff");
            lightBoost = 1.2f; fovKick = Mathf.Max(fovKick, 2.5f);
            ComboUp();
            if (best.run != null) { best.run.hits++; RunCheck(best.run); }
        }

        void OnPower(double t)
        {
            if (water < 25) { sfx.Play("empty"); hud.Pop("PLUS D'EAU", "#5bb8ff"); return; }
            water -= 25; kd = Mathf.Min(9, kd + 2.5f); sfx.Play("slide");
            hud.Pop("IL DÉRAPE", "#bfe6ff");
            // une traînée blanche derrière le savon
            var tr = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(tr.GetComponent<Collider>());
            tr.name = "Traînée"; tr.transform.SetPositionAndRotation(new Vector3(x, .04f, soap.position.z - 3.5f), Quaternion.Euler(90, 0, 0));
            tr.transform.localScale = new Vector3(1.1f, 7, 1); tr.GetComponent<Renderer>().sharedMaterial = trailMat;
            trails.Add((tr.transform, 4));
        }

        void RunCheck(Run run)
        {
            if (run.resolved || run.notes.Any(o => !o.done)) return;
            run.resolved = true;
            if (!run.failed && run.hits == run.notes.Count)
            {
                int bonus = Mathf.RoundToInt(120 * run.notes.Count * Mult);
                score += bonus; kd = Mathf.Min(9, kd + 1.5f);
                hud.Pop($"+{bonus}", "#f1eeea");   // il recule : ça se voit
                sfx.Play("comboUp"); fovKick = 8; lightBoost = 2;
            }
            else hud.Pop($"{run.hits} / {run.notes.Count}", "#ff9a3c");
        }

        // la série affichée en bas : de 2,6 temps avant sa première tache à la fin de sa mesure
        public Run CurrentRun(double t)
        {
            double b = BeatIn(t);
            return runs.FirstOrDefault(r => !r.resolved && b > r.k0 - 2.6 && b < r.k0 + 4.6);
        }

        public string Hint(double t)
        {
            if (BeatIn(t) < 0) return "";   // le décompte est déjà sur la barre
            if (lives == 1) return "PLUS QU'UNE VIE !";
            if (kd < 2.5f && water >= 25) return "IL EST SUR TOI   " + Pad.Power;
            return "";
        }

        void ComboUp() { combo++; maxCombo = Mathf.Max(maxCombo, combo); if (combo % 10 == 0) hud.BigText("COMBO ×" + combo, "#f1eeea"); }
        void ComboBreak() { combo = 0; }

        // ---------------- image : savon, tueur, caméra ----------------
        void PlaceSoap(double t, float dt)
        {
            double p = clock.T0 > 0 ? BeatIn(t) : -4;
            float z = (float)System.Math.Max(-4, p) * metersPerBeat;
            float ph = clock.T0 > 0 ? clock.Phase01(t) : 0;
            float bob = .1f * Mathf.Max(0, 1 - ph * 3);
            soap.position = new Vector3(x, y + bob, z);
            soap.rotation = Quaternion.Euler(0, 90 - latV * 2f, 0);   // le savon est allongé dans le sens de la course
            bool sl = t < slideUntil;
            if (soapBody)
            {
                float wk = .62f + .38f * Mathf.SmoothStep(0, 1, Mathf.Min(1, water / 80f));   // moins d'eau = savon plus petit
                soapBody.localScale = (sl ? Vector3.Scale(soapBase, new Vector3(1.2f, .5f, 1)) : soapBase) * wk;
            }
        }

        void Visuals(double t, float dt)
        {
            PlaceSoap(t, dt);
            bool started = phase != Phase.Wait;
            float ph = started ? clock.Phase01(t) : 0, pulse = Mathf.Max(0, 1 - ph * 4);
            var sp = soap.position;
            double p = started ? BeatIn(t) : -4;
            float sp01 = Mathf.Clamp01((metersPerBeat / (float)Spb - 7) / 3f);

            if (beatRing)
            {
                beatRing.transform.SetPositionAndRotation(new Vector3(sp.x, y + .05f, sp.z), Quaternion.Euler(90, 0, 0));
                float rk = (1 + (1 - ph)) * 2f; beatRing.transform.localScale = new Vector3(rk, rk, 1);
            }
            foreach (var o in obs) if (o.ring && !o.done) { float k = 1.9f * (1 + .15f * pulse); o.ring.localScale = new Vector3(k, k, 1); }
            if (soapLight)
            {
                soapLight.transform.position = new Vector3(sp.x, 3.4f + y, sp.z - .8f);
                soapLight.intensity = .65f + .5f * pulse + lightBoost * .4f;
            }
            lightBoost = Mathf.Max(0, lightBoost - dt * 4);
            // borne sans carte graphique : au plus deux lumières temps réel (savon + tueur, ou savon + sortie).
            // La sortie ne s'allume qu'à l'approche, et s'éteint quand on se retourne (on regarde le tueur).
            if (exitLight)
            {
                exitLight.enabled = ExitDistance - dist < 45 && lookK < .3f;
            }

            // tueur : il court juste derrière, plus ou moins près
            if (killer)
            {
                float kph = (float)p, s = Mathf.Sin(kph * Mathf.PI), kb = Mathf.Abs(s);
                // la course (bras, jambes, corps qui monte et descend) est dans les images du monstre : KillerRig
                killer.position = new Vector3(x * .6f, 0, sp.z - kd);
                killer.rotation = Quaternion.Euler(0, 180, 0);
                if (killerLight)
                {
                    killerLight.intensity = Mathf.Clamp(1.6f - kd * .15f, 0, 1.6f) + lookK * 1.4f;
                    killerLight.transform.position = new Vector3(x * .6f, 2.4f, sp.z - Mathf.Max(1.2f, kd * .55f));
                    killerLight.enabled = killerLight.intensity > .02f && !(exitLight && exitLight.enabled);
                }
            }

            // caméra
            bool lookHeld = look != null && look.IsPressed() && phase == Phase.Run;
            lookK += ((lookHeld ? 1 : 0) - lookK) * (1 - Mathf.Pow(.0005f, dt));
            Vector3 target; float roll = 0, run = 0;
            if (!started || p < -1)
            {
                // décompte : la caméra est devant le savon et regarde le tueur derrière lui
                Vector3 want = new Vector3(sp.x, 1.6f, sp.z + 4);
                if (!camInit) { camPos = want; camInit = true; }
                float k = 1 - Mathf.Pow(.0015f, dt);
                camPos += (want - camPos) * k;
                target = new Vector3(sp.x, 2, sp.z - 6);
                if (turnIn && started)
                {
                    // le savon se retourne et s'enfuit : la caméra tourne autour de lui (180°) jusqu'à la vue de course
                    float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(((float)p + 3.8f) / 2.6f)), th = e * Mathf.PI;
                    camPos = new Vector3(sp.x + Mathf.Sin(th) * 2.2f, Mathf.Lerp(1.6f, 1.9f, e), sp.z + Mathf.Cos(th) * Mathf.Lerp(4f, 4.3f, e));
                    target = new Vector3(sp.x * (1 - e), Mathf.Lerp(2f, .95f, e), sp.z - Mathf.Cos(th) * Mathf.Lerp(6f, 9f, e));
                    camX = x * .7f; camY = 1.9f; camInit = true;
                    run = 10 * Mathf.Sin(th);   // le champ s'élargit pendant le pivot : effet de vitesse
                }
            }
            else
            {
                // course : basse, juste derrière, qui se balance à chaque pas et penche dans les esquives
                bool sl = t < slideUntil;
                camX += (x * .7f - camX) * (1 - Mathf.Pow(.004f, dt));
                camY += ((sl ? 1.35f : 1.9f) + y * .55f - camY) * (1 - Mathf.Pow(.002f, dt));
                float bobY = Mathf.Abs(Mathf.Sin((float)p * Mathf.PI)) * (.07f + .06f * sp01), bobX = Mathf.Sin((float)p * Mathf.PI) * (.06f + .03f * sp01);
                camPos = new Vector3(camX + bobX, camY + bobY, sp.z - 4.3f + sp01 * .5f);
                target = new Vector3(camX * .5f + x * .3f, .95f + y * .3f - (sl ? .25f : 0), sp.z + 9);
                camRoll += ((-latV * .018f + Mathf.Sin((float)p * Mathf.PI) * .008f) - camRoll) * (1 - Mathf.Pow(.01f, dt));
                roll = camRoll * Mathf.Rad2Deg; run = 4 + sp01 * 12;
                // se retourner : la caméra passe devant le savon et regarde derrière
                if (lookK > .001f)
                {
                    float e = lookK * lookK * (3 - 2 * lookK);
                    var back = new Vector3(camX * .8f, 1.7f + y * .5f + bobY, sp.z + 1.5f);
                    camPos = Vector3.Lerp(camPos, back, e);
                    float ang = e * Mathf.PI;
                    target = new Vector3(target.x + (x * .4f - target.x) * e + Mathf.Sin(ang) * 2.5f, target.y + (1.9f - target.y) * e, sp.z + Mathf.Cos(ang) * 9);
                    roll *= 1 - e; run = Mathf.Lerp(run, -12, e);   // vue resserrée : il paraît plus grand
                    if (lookK > .5f && !lookScared && kd < 4) { lookScared = true; Screamer.Play(Screamer.Kind.Glitch, .4f, .8f); sfx.Play("screamer", .8f); shake = Mathf.Max(shake, .2f); }
                }
                if (lookK < .1f) lookScared = false;
                // en se retournant, on cache ce qui est juste derrière la caméra
                foreach (var o in obs)
                {
                    bool near = lookK > .3f && o.z > sp.z && o.z < sp.z + 3.5f;
                    if (near && !o.lookHid) { o.lookHid = true; foreach (var g in o.objs) if (g) g.SetActive(false); }
                    else if (!near && o.lookHid) { o.lookHid = false; if (!o.done || (o.type != "stain" && o.type != "water")) foreach (var g in o.objs) if (g) g.SetActive(true); }
                }
            }
            var cp = camPos;
            if (shake > 0) { cp += new Vector3(Random.value - .5f, Random.value - .5f, 0) * shake; shake = Mathf.Max(0, shake - dt * .8f); }
            cp.y += bump; bump *= .82f;
            cam.transform.position = cp;
            cam.transform.rotation = Quaternion.LookRotation(target - cp) * Quaternion.Euler(0, 0, roll);
            fovRun += (run - fovRun) * Mathf.Min(1, dt * 3);
            cam.fieldOfView = baseFov + fovRun + fovKick; fovKick *= Mathf.Pow(.02f, dt);
        }

        // ---------------- fin ----------------
        void EndGame(bool win)
        {
            if (phase == Phase.Over) return;
            phase = Phase.Over;
            overAt = clock.Now;
            sfx.StopMusic();
            if (win) { sfx.Play("win"); sfx.Play("doorOpen", .8f); }
            if (win) score += 5000;
            score += Mathf.RoundToInt(dist) * 10;
            if (score > best) { best = score; PlayerPrefs.SetInt("cuisine-best", best); PlayerPrefs.Save(); }
            best = Mathf.Max(best, Anatidae.BestOnCabinet);
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var rows = new List<(string, string)>
            {
                ("Taches de séries nettoyées", cleaned.ToString()),
                ("Combo max", "×" + maxCombo),
                ("Distance", Mathf.RoundToInt(dist) + " m"),
                ("Bonus fuite", win ? "+ 5 000" : "0"),
                ("Meilleur score", best.ToString("N0", fr)),
            };
            won = win;
            if (!win) Screamer.Play(Screamer.Kind.Catch);   // l'animation, puis l'écran de fin
            hud.SetAgainLabel(win && Night.Endless ? "NUIT SUIVANTE" : "REJOUER");
            hud.ShowEnd(win ? "TU T'ES ÉCHAPPÉ" : "IL T'A ATTRAPÉ",
                win ? (Night.Endless ? "… pour cette nuit. Il revient, plus vite." : "Tu as trouvé la sortie.") : "Il était juste derrière toi.", win ? "#f1eeea" : "#e3202c", score, rows, win ? .9f : Screamer.CatchLength - .05f);
        }

        bool won, scoreAsked;
        double overAt;

        // gagné : on repart dans la salle de bain pour la nuit suivante, en gardant le score ; perdu : tout recommence
        public void Restart()
        {
            if (won && Night.Endless)
            {
                Night.Next();
                CuisineGame.CarryScore = score;
                SceneFader.Load(0);
                return;
            }
            Night.Reset();
            CuisineGame.CarryScore = 0;
            if (SceneManager.sceneCountInBuildSettings > 0) SceneFader.Load(Anatidae.StartScene);
            else SceneFader.Load(SceneManager.GetActiveScene().name);
        }

        void OnScrubPerformed(InputAction.CallbackContext ctx) => scrubPresses.Enqueue(ctx.time);

        void OnDisable() { controls?.FindActionMap("Cuisine")?.Disable(); }

        void OnDestroy() { if (scrub != null) scrub.performed -= OnScrubPerformed; }
    }
}
