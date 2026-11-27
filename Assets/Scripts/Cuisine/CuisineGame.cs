using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // Règles de la phase cuisine du proto : frotter sur le temps, eau et mousse, bruit, combo, ulti, fin de partie.
    public class CuisineGame : MonoBehaviour
    {
        public enum Phase { Wait, Play, Trans, Over }

        [Header("Références")]
        public InputActionAsset controls;
        public BeatClock clock;
        public ProcSfx sfx;
        public SavonController soap;
        public CuisineHud hud;
        public CuisineCamera cam;
        public KitchenDirector director;
        public Fx fx;

        [Header("Réglages du prototype")]
        [Tooltip("Vitesse de la jauge de bruit")]
        [Range(.3f, 2f)] public float noiseSpeed = 1f;
        [Tooltip("Durée de la partie, en temps de musique (150 ≈ 1 min 20 à 110 BPM)")]
        public int limitBeats = 150;
        [Tooltip("Invincible (pour tester) : le bruit au maximum ne déclenche pas la fin")]
        public bool god;
        [Tooltip("Eau au départ (le proto commence la cuisine à 40)")]
        public float startWater = 40;
        [Tooltip("Saleté du savon au départ (7 = les taches de la salle de bain déjà nettoyées)")]
        public int startDirt = 7;

        // état
        [HideInInspector] public Phase phase;
        [HideInInspector] public int score, combo, maxCombo, onBeat, cleaned;
        [HideInInspector] public float noise, ulti, water, shake, fovKick, lightBoost, bump;
        [HideInInspector] public int dirt;
        [HideInInspector] public double bubbleUntil, alertUntil, dryHintUntil, transUntil;
        [HideInInspector] public bool onWater;
        [HideInInspector] public List<Stain> stains;
        [HideInInspector] public List<WaterPuddle> waters;
        [HideInInspector] public List<FragileProp> props;
        [HideInInspector] public RadioProp radio;
        [HideInInspector] public string endReason;

        InputAction scrub, power, submit;
        // horodatages (horloge de l'Input System) des appuis sur « frotter » depuis la dernière image
        readonly Queue<double> scrubPresses = new Queue<double>();
        [Tooltip("Juger chaque frappe à l'instant exact de l'appui (horodatage de l'événement) plutôt qu'à l'image suivante")]
        public bool exactInputTiming = true;
        [HideInInspector] public double lastInputLagMs;
        double nextBeat, pendingTransAt = -1;
        int beatIdx, lastBeatSeen = int.MinValue;
        float waterSfx;
        bool fullSaid;
        string pendingReason;
        int best;

        public double Spb => clock.Spb;
        public float Mult => 1 + Mathf.Min(3, Mathf.Floor(combo / 5f) * .5f);
        public int Layers => Time.timeAsDouble < ultiMusicUntil ? 3 : (combo >= 3 ? 1 : 0) + (combo >= 8 ? 1 : 0) + (combo >= 15 ? 1 : 0);
        double ultiMusicUntil;
        public bool FinalLocked => director.stage < 3;

        void Start()
        {
            var map = controls.FindActionMap("Cuisine", true);
            scrub = map.FindAction("Scrub", true);
            scrub.performed += ctx => scrubPresses.Enqueue(ctx.time);
            power = map.FindAction("Power", true);
            submit = map.FindAction("Submit", true);
            map.Enable();

            stains = FindObjectsByType<Stain>(FindObjectsSortMode.None).OrderBy(s => s.X).ToList();
            waters = FindObjectsByType<WaterPuddle>(FindObjectsSortMode.None).ToList();
            props = FindObjectsByType<FragileProp>(FindObjectsSortMode.None).ToList();
            radio = FindFirstObjectByType<RadioProp>();
            best = PlayerPrefs.GetInt("cuisine-best", 0);

            soap.Init(controls);
            water = startWater;
            dirt = startDirt;
            DirtUpdate();

            sfx.BuildMusic(Spb);
            // Le navigateur bloque l'audio jusqu'à la première touche : dspTime reste figé.
            // On attend qu'il avance pour démarrer le rythme (immédiat dans l'éditeur).
            phase = Phase.Wait;
            waitDsp = AudioSettings.dspTime;
            hud.Banner("CUISINE", "Appuie sur une touche", 3600f, "#ffffff");
        }

        double waitDsp;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int BrowserAudioRunning();
        bool AudioUnlocked() => BrowserAudioRunning() == 1;
#else
        bool AudioUnlocked() => AudioSettings.dspTime > waitDsp + .05;
#endif

        void Begin()
        {
            clock.StartAt(.15);
            nextBeat = clock.T0;
            phase = Phase.Play;
            hud.Banner("CUISINE", "Il est tout près. Pas de bruit.", 3.4f, "#ffffff");
        }

        void Update()
        {
            float dt = Mathf.Min(.05f, Time.deltaTime);
            double t = clock.Now;
            if (phase != Phase.Play) scrubPresses.Clear();

            if (phase == Phase.Wait)
            {
                if (AudioUnlocked()) Begin();
                else { soap.Visual(t, dt, 0, this); return; }
            }

            // musique : on programme les temps un peu en avance sur l'horloge audio,
            // sans rattraper des temps déjà passés (après un blocage de l'onglet, par exemple)
            if (phase == Phase.Play)
                while (nextBeat < AudioSettings.dspTime + .12)
                {
                    if (nextBeat < AudioSettings.dspTime - .05) { nextBeat += Spb; beatIdx++; continue; }
                    sfx.ScheduleBeat(beatIdx, nextBeat, Spb, Layers);
                    nextBeat += Spb; beatIdx++;
                }

            if (phase == Phase.Over)
            {
                if (hud.EndVisible && submit.WasPressedThisFrame()) Restart();
                return;
            }

            var bd = clock.BeatDelta(t);
            float ph = clock.Phase01(t);
            if (phase == Phase.Play && bd.n != lastBeatSeen) { lastBeatSeen = bd.n; if (bd.n >= 0) OnBeat(bd.n); }

            if (phase == Phase.Play)
            {
                // L'appui est jugé à l'instant où il a eu lieu : on recule l'heure audio de l'âge de l'événement.
                // Sans cela, à 10 images/s sur la borne, une frappe pourrait être jugée jusqu'à 100 ms trop tard.
                while (scrubPresses.Count > 0)
                {
                    double age = System.Math.Max(0, InputState.currentTime - scrubPresses.Dequeue());
                    if (age > .25) age = 0; // horodatage incohérent (onglet en arrière-plan…) : on garde l'heure de l'image
                    lastInputLagMs = age * 1000;
                    if (sfx.diagnostics) Debug.Log($"[Frappe] appui jugé {lastInputLagMs:0} ms avant l'image");
                    OnScrub(exactInputTiming ? t - age : t);
                }
                if (power.WasPressedThisFrame()) OnPower(t);
                soap.Tick(dt, t, this);
                Rules(t, dt);
            }
            else if (phase == Phase.Trans && t >= transUntil) EndGame();

            soap.Visual(t, dt, ph, this);
            float pulse = Mathf.Max(0, 1 - ph * 4);
            foreach (var s in stains) s.Pulse(pulse);
            float li = .65f + .5f * pulse + lightBoost * .4f;
            lightBoost = Mathf.Max(0, lightBoost - dt * 4);
            director.SoapLight(li, soap.X, soap.Y);
        }

        // ---------------- règles en continu ----------------
        void Rules(double t, float dt)
        {
            bool sliding = soap.Sliding(t);
            foreach (var pr in props)
            {
                if (pr.fallen) continue;
                if (Mathf.Abs(pr.X - soap.X) < pr.r + .5f && Mathf.Abs(pr.Y - soap.Y) < .4f && !(soap.Crouch && soap.V < 2.2f)) Knock(pr, t);
            }
            bool running = soap.V > 5 && !sliding;
            if (running) AddNoise(5 * dt, t);
            float decay = (t < bubbleUntil ? 14 : 1.5f) * (soap.Hidden ? 3 : soap.Crouch ? 1.6f : 1);
            if (alertUntil > 0) decay = t < bubbleUntil || soap.Hidden ? 22 : soap.Crouch ? 13 : 0;
            noise = Mathf.Max(0, noise - decay * dt);

            // eau : les flaques remplissent le savon
            bool on = waters.Any(w => Mathf.Abs(w.X - soap.X) < .85f && Mathf.Abs(w.Y - soap.Y) < .3f);
            if (on && !onWater && water < 95)
            {
                sfx.Play("glug"); soap.Gulp = 1; hud.Pop("GLOU GLOU !", "#7cc8ff");
                fx.Burst(SoapPos(.3f), 18, "#7cc8ff"); fx.Wave(SoapPos(0), 1.8f, .45f, CuisineArt.Hex("#7cc8ff"));
                lightBoost = 1; fullSaid = false;
            }
            if (on && water < 100)
            {
                water = Mathf.Min(100, water + 45 * dt);
                waterSfx -= dt; if (waterSfx <= 0) { sfx.PlayRandom("drip"); waterSfx = .18f; }
                if (water >= 100 && !fullSaid) { fullSaid = true; sfx.Play("full"); hud.Pop("PLEIN D'EAU !", "#bfe8ff"); soap.Gulp = .7f; }
            }
            onWater = on;
            if (on) soap.WetUntil = t + 2.5;

            if (noise >= 99 && alertUntil == 0 && !god)
            {
                alertUntil = t + Spb * 2; hud.Flash(.4f, "#ff0010"); sfx.Play("slam");
                director.BustDoor(soap.X); hud.Banner("IL T'A ENTENDU", "", 1.6f, "#ff4040");
            }
            if (alertUntil > 0 && t > alertUntil) { alertUntil = 0; StartTransition("IL ARRIVE", "heard"); return; }
            if (pendingTransAt > 0 && t >= pendingTransAt) { pendingTransAt = -1; StartTransition("IL T'A TROUVÉ", pendingReason); }
        }

        void OnBeat(int n)
        {
            director.OnBeat(n);
            if (radio && radio.on) { sfx.PlayVariant("radio", n); AddNoise(3.5f, clock.Now); }
            bump = n % 4 == 0 ? .06f : .03f;
            if (n >= limitBeats && phase == Phase.Play && pendingTransAt < 0) StartTransition("IL T'A TROUVÉ", "time");
        }

        // ---------------- actions ----------------
        void OnScrub(double t)
        {
            if (radio && radio.on && Mathf.Abs(soap.X - radio.X) < 1.6f && Mathf.Abs(soap.Y - 1.05f) < .35f)
            {
                radio.Set(false); sfx.Play("click"); hud.Pop("RADIO ÉTEINTE", "#bfe3ff");
                return;
            }
            var s = NearStain();
            if (s == null) { hud.Pop("approche-toi d'une tache", "#8b95a6"); return; }
            var j = clock.Judge(t);
            if (j.ok)
            {
                float dmg = j.perfect ? 1 : .75f;
                bool foam = water >= 8;
                if (!foam)
                {
                    s.hp -= .15f; UpdateStain(s); sfx.Play("dry"); hud.Pop("TROP SEC !", "#e8b878");
                    dryHintUntil = t + 4; shake = Mathf.Max(shake, .05f);
                    fx.Burst(StainPos(s, .3f), 6, "#b89a80");
                    return;
                }
                water -= 8; dmg *= 2; sfx.Play("foam"); fx.Burst(StainPos(s, .3f), 22, Color.white);
                foreach (var o in stains)
                    if (o != s && !o.done && Mathf.Abs(o.X - s.X) < 2.6f && !(o.final && FinalLocked)) { o.hp -= dmg * .5f; UpdateStain(o); }
                s.hp -= dmg; onBeat++; score += Mathf.RoundToInt((j.perfect ? 100 : 60) * Mult);
                sfx.Play(j.perfect ? "scrubPerfect" : "scrub");
                hud.Pop(j.perfect ? "MOUSSE ! PARFAIT" : "MOUSSE !", j.perfect ? "#f2c94c" : "#bfe3ff");
                fx.Burst(StainPos(s, .2f), j.perfect ? 10 : 6, Color.white);
                noise = Mathf.Max(0, noise - 3);
                fovKick = Mathf.Max(fovKick, j.perfect ? 2.5f : 1.2f); shake = Mathf.Max(shake, j.perfect ? .07f : .04f); lightBoost = j.perfect ? 1.2f : .6f;
                fx.Wave(StainPos(s, 0), 1.6f, .35f, Color.white);
                UpdateStain(s); ComboUp(j.perfect);
            }
            else
            {
                s.hp -= .25f; combo = 0; sfx.Play("squeak"); AddNoise(soap.Crouch ? 7 : 15, t);
                hud.Pop(j.d < 0 ? "COUIC ! TROP TÔT" : "COUIC ! TROP TARD", "#ff9a3c"); shake = .08f; UpdateStain(s);
            }
        }

        void OnPower(double t)
        {
            if (water < 25) { sfx.Play("empty"); hud.Pop("PAS ASSEZ D'EAU : VA SUR UNE FLAQUE", "#5bb8ff"); return; }
            water -= 25; bubbleUntil = t + Spb * 8;
            sfx.Play("bubble"); hud.Pop("BULLE DE SILENCE", "#c9b4ff");
        }

        void Knock(FragileProp pr, double t)
        {
            pr.Fall(soap.X);
            sfx.Play("crash"); fx.Burst(new Vector3(pr.X, pr.Y + .3f, 0), 10, "#cfd8e0"); shake = Mathf.Max(shake, .15f);
            AddNoise(35, t);
            hud.Pop(t < bubbleUntil ? "CRASH… LA BULLE T'A PROTÉGÉ" : "CRASH ! + BRUIT", "#ff9a3c");
        }

        public Stain NearStain()
        {
            Stain s = null; float bd = 1e9f;
            foreach (var st in stains)
            {
                if (st.done || (st.final && FinalLocked)) continue;
                float dx = Mathf.Abs(st.X - soap.X) - st.size * .4f;
                if (dx < .75f && Mathf.Abs(st.Y - soap.Y) < .35f && dx < bd) { bd = dx; s = st; }
            }
            return s;
        }

        public WaterPuddle NearestWater()
        {
            WaterPuddle b = null; float bd = 1e9f;
            foreach (var w in waters)
            {
                float d = Mathf.Abs(w.X - soap.X) + Mathf.Abs(w.Y - soap.Y) * 2;
                if (d < bd) { bd = d; b = w; }
            }
            return b;
        }

        public void AddNoise(float v, double t)
        {
            if (t < bubbleUntil) return;
            noise = Mathf.Min(100, noise + v * noiseSpeed);
        }

        void ComboUp(bool perfect)
        {
            combo++; maxCombo = Mathf.Max(maxCombo, combo); AddUlti(perfect ? 6 : 4);
            string name = combo == 3 ? "+ MÉLODIE" : combo == 8 ? "+ BASSE" : combo == 15 ? "+ BATTERIE" : null;
            if (name != null) { hud.BigText("COMBO ×" + combo, "#f2c94c"); hud.Pop(name, "#f2c94c"); sfx.Play("comboUp"); fovKick = 6; }
            else if (combo % 10 == 0) hud.BigText("COMBO ×" + combo, "#f2c94c");
        }

        void AddUlti(float v)
        {
            ulti = Mathf.Min(100, ulti + v);
            if (ulti >= 100 && phase == Phase.Play) Ulti();
        }

        // GRAND BAIN : nettoie tout autour et remet le bruit à zéro
        void Ulti()
        {
            ulti = 0; ultiMusicUntil = Time.timeAsDouble + Spb * 8;
            sfx.Play("ulti"); hud.Flash(.95f, "#ffffff"); shake = .6f;
            hud.BigText("GRAND BAIN !", "#ffffff"); fovKick = 16; lightBoost = 4;
            fx.Wave(SoapPos(0), 14, 1.1f, Color.white); fx.Wave(SoapPos(0), 10, .9f, CuisineArt.Hex("#bfe6ff"));
            foreach (var s in stains.ToList()) if (!s.done && !s.final && Mathf.Abs(s.X - soap.X) < 14) { s.hp = 0; CleanStain(s); }
            noise = 0;
            fx.Burst(SoapPos(.5f), 40, Color.white); // 160 dans le proto : réduit pour le rendu logiciel de la borne
        }

        void UpdateStain(Stain s)
        {
            if (s.hp <= 0) { CleanStain(s); return; }
            s.Refresh();
        }

        void CleanStain(Stain s)
        {
            if (s.done) return;
            s.Hide();
            cleaned++; int pts = Mathf.RoundToInt(250 * Mult); score += pts; AddUlti(10);
            sfx.Play("clean"); fx.Burst(StainPos(s, .3f), 40, CuisineArt.Hex("#dff4ff"));
            hud.Pop("TACHE NETTOYÉE  +" + pts, "#ffffff"); fx.Wave(StainPos(s, 0), 3, .5f, CuisineArt.Hex("#bfe6ff"));
            fovKick = Mathf.Max(fovKick, 5); shake = Mathf.Max(shake, .14f); lightBoost = 2;
            dirt++; DirtUpdate();
            if (s.final)
            {
                sfx.Play("slam"); director.BustDoor(soap.X); hud.Flash(.4f, "#ff0010");
                pendingTransAt = clock.Now + .7; pendingReason = "clean";
            }
        }

        void DirtUpdate() => soap.SetDirt(Mathf.Min(1, dirt / 20f));
        public string SoapState { get { float p = Mathf.Min(1, dirt / 20f); return p < .3f ? "PROPRE" : p < .65f ? "SALE" : "MOISI"; } }

        // ---------------- fin ----------------
        void StartTransition(string reason, string kind)
        {
            if (phase != Phase.Play) return;
            phase = Phase.Trans; endReason = kind;
            transUntil = clock.Now + 2.6;
            sfx.StopMusic();
            director.Lunge(soap.X);
            sfx.Play("scream"); hud.Flash(.8f, "#ff0010"); shake = .35f;
            hud.Banner(reason, "COURS !", 2.5f, "#e3202c");
        }

        void EndGame()
        {
            phase = Phase.Over;
            sfx.Play("caught");
            if (score > best) { best = score; PlayerPrefs.SetInt("cuisine-best", best); PlayerPrefs.Save(); }
            string title, sub, col;
            if (endReason == "clean") { title = "CUISINE NETTOYÉE"; sub = "… mais il t'a trouvé. La poursuite arrive bientôt."; col = "#f2c94c"; }
            else if (endReason == "heard") { title = "IL T'A ENTENDU"; sub = "Trop de bruit dans la cuisine."; col = "#e3202c"; }
            else { title = "IL T'A TROUVÉ"; sub = "Le temps est écoulé."; col = "#e3202c"; }
            var rows = new List<(string, string)>
            {
                ("Frottements sur le temps", onBeat.ToString()),
                ("Taches nettoyées", $"{cleaned} / {stains.Count}"),
                ("Combo max", "×" + maxCombo),
                ("État du savon", SoapState),
                ("Meilleur score", best.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))),
            };
            hud.ShowEnd(title, sub, col, score, rows, .9f);
        }

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : "Proto_Cuisine");

        Vector3 SoapPos(float dy) => new Vector3(soap.X, soap.Y + dy, 0);
        static Vector3 StainPos(Stain s, float dy) => new Vector3(s.X, s.Y + dy, 0);

        void OnDisable() { controls?.FindActionMap("Cuisine")?.Disable(); }
    }
}
