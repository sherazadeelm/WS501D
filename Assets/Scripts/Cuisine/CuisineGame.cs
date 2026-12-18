using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // Règles d'une pièce de la maison (salle de bain ou cuisine) : frotter en rythme, eau et mousse, bruit, combo,
    // Grand Bain, fin de la pièce. La mise en scène propre à chaque pièce est dans un RoomDirector.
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
        public RoomDirector director;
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
        [Tooltip("Eau consommée par la bulle de silence (sur 100)")]
        public float bubbleCost = 45;
        [Tooltip("Saleté prise par le savon à chaque note bien frottée (une tache nettoyée = 1, savon au plus sale = 20)")]
        public float dirtPerHit = .3f;

        [Header("Pièce")]
        public string roomTitle = "SALON";
        public string roomColor = "#f1eeea";
        [Tooltip("Phrase affichée au début de la pièce")]
        public string roomIntro = "Il est tout près. Pas de bruit.";
        public string musicLabel = "MUSIQUE 2";
        [Header("Musique")]
        [Tooltip("Vide : la musique générée par le code. Sinon ce fichier, joué en boucle : le rythme se cale dessus. "
               + "Couper le fichier sur un nombre entier de mesures pour que la boucle reste en rythme.")]
        public AudioClip musicTrack;
        [Tooltip("Tempo du fichier de musique (BPM)")]
        public float musicTrackBpm = 100f;
        [Tooltip("Instant du premier temps de la première mesure dans le fichier, en secondes")]
        public float musicTrackFirstBeat = 0f;
        [Tooltip("Scène chargée quand on sort de la pièce (vide = fin de partie dans cette pièce)")]
        public string nextScene = "";
        [Tooltip("Quand le tueur te trouve, on enchaîne sur cette scène (la poursuite), si elle est dans la build")]
        public string chaseScene = "Proto_Poursuite";
        [Tooltip("Ordre des motifs le long de la pièce : bathroom ou kitchen (voir StainPatterns)")]
        public string patternSet = "kitchen";
        [Tooltip("Frotter en suivant le motif de chaque tache (décompte, gouttes, partition)")]
        public bool usePatterns = true;
        // la cassette en bas de l'écran (construite au lancement) : les résultats des frappes s'y dessinent
        [System.NonSerialized] public PatternHud partition;
        [Tooltip("Le bruit au maximum fait venir le tueur (décoché : le bruit plafonne, comme dans la salle de bain)")]
        public bool noiseCanKill = true;
        [Range(50, 100)] public float noiseCap = 100;
        [Tooltip("Quand le bruit ne tue pas (salle de bain) : au maximum, il fait quand même perdre ce nombre de temps sur le chrono (0 = rien). Seulement après la première tache.")]
        public int noiseStealsBeats = 8;

        [Header("Apprentissage")]
        [Tooltip("Salle de bain, 1re nuit : rien ne se passe tant que la première tache n'est pas propre (le motif boucle jusqu'à la réussite, le chrono et le tueur attendent)")]
        public bool calmFirstStain = true;

        [Header("Complications")]
        [Tooltip("Grand Bain disponible (sur le bouton pouvoir, quand la jauge est pleine)")]
        public bool allowGrandBain = true;
        [Tooltip("Les taches qu'on laisse trop longtemps s'étalent")]
        public bool spreadStains = true;
        [Tooltip("Une tache sur N est en sang séché (0 = aucune)")]
        public int driedEvery = 3;
        [Tooltip("Eau que chaque flaque peut donner avant d'être à sec")]
        public float puddleCapacity = 70;

        [Header("Difficulté qui monte")]
        [Tooltip("Parties aléatoires : motifs tirés au hasard, taches décalées, sang séché au hasard, tueur à des moments variables")]
        public bool randomRuns = true;
        [Tooltip("Décalage maximum des taches posées au sol, de chaque côté (en mètres)")]
        public float stainJitter = .6f;
        [Tooltip("La fenêtre pour frotter se resserre de tant de millisecondes après chaque tache")]
        public float windowShrinkMs = 7f;
        [Tooltip("Fenêtre minimum (ms)")]
        public float minWindowMs = 115f;
        [Tooltip("Combo à partir duquel les motifs gagnent une note, puis deux")]
        public int hardCombo1 = 12, hardCombo2 = 24;

        public System.Random rng;
        bool pendingSpeedUp;
        double builtSpb;   // tempo pour lequel la musique générée a été fabriquée

        // début calme : tant qu'il dure, « le temps de l'histoire » (moments de peur, chrono) ne commence pas
        bool calmRoom;
        int calmBeats;
        // les bruits de la maison attendent que le joueur ait un peu nettoyé
        public bool Settled => cleaned >= 2;
        public bool Calm => calmRoom && cleaned == 0 && (phase == Phase.Play || phase == Phase.Wait);
        // numéro du temps pour la mise en scène et le chrono : compté à partir de la fin du début calme
        public int StoryBeat(int n) => n - calmBeats;

        // score gardé d'une pièce à l'autre
        public static int CarryScore;

        // état
        [HideInInspector] public Phase phase;
        [HideInInspector] public int score, combo, maxCombo, onBeat, cleaned;
        [HideInInspector] public float noise, ulti, water, shake, fovKick, lightBoost, bump;
        [HideInInspector] public float dirt;
        [HideInInspector] public double bubbleUntil, alertUntil, dryHintUntil, transUntil;
        bool introCut, noiseScared;
        [HideInInspector] public bool onWater;
        [HideInInspector] public List<Stain> stains;
        [HideInInspector] public List<WaterPuddle> waters;
        [HideInInspector] public List<FragileProp> props;
        [HideInInspector] public RadioProp radio;
        [HideInInspector] public string endReason;
        [HideInInspector] public EchoRunner echo;
        [HideInInspector] public KillerSteps steps;
        readonly HashSet<string> fired = new HashSet<string>();
        public bool Once(string k) => fired.Add(k);
        // règles déjà expliquées pendant la partie (d'une pièce à l'autre) : chaque nouveauté n'est présentée qu'une fois
        static readonly HashSet<string> learned = new HashSet<string>();
        public static bool Learn(string k) => learned.Add(k);

        InputAction scrub, power, submit;
        // horodatages (horloge de l'Input System) des appuis sur « frotter » depuis la dernière image
        readonly Queue<double> scrubPresses = new Queue<double>();
        readonly Queue<double> scrubReleases = new Queue<double>();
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
        // la mélodie joue toujours (sinon, combo cassé, il ne restait que la grosse caisse) ; le combo ajoute la basse puis la batterie
        public int Layers => clock.Now < ultiMusicUntil ? 3 : 1 + (combo >= 4 ? 1 : 0) + (combo >= 10 ? 1 : 0);
        double ultiMusicUntil;
        public bool FinalLocked => director.FinalLocked;

        // nuit suivante : tout devient plus dur (voir Night)
        void ApplyNight()
        {
            int L = Night.Level;
            if (L <= 0) return;
            clock.bpm *= 1 + Night.Grow(.07f, .45f);                       // tempo de départ plus rapide
            clock.windowMs = Mathf.Max(85, clock.windowMs - 10 * L);        // fenêtre pour frotter plus serrée
            minWindowMs = Mathf.Max(85, minWindowMs - 6 * L);
            limitBeats = Mathf.RoundToInt(limitBeats * Night.Shrink(.07f, .65f));   // moins de temps
            if (driedEvery > 0) driedEvery = Mathf.Max(2, driedEvery - L);   // plus de sang séché
            hardCombo1 = Mathf.Max(4, hardCombo1 - 3 * L);                   // motifs plus longs plus tôt
            hardCombo2 = Mathf.Max(hardCombo1 + 4, hardCombo2 - 4 * L);
            puddleCapacity *= Night.Shrink(.1f, .5f);                         // flaques qui s'épuisent vite
            stainJitter = Mathf.Min(1.2f, stainJitter + .15f * L);
            noiseSpeed *= 1 + Night.Grow(.12f, .6f);
        }

        void Start()
        {
            ApplyNight();
            var map = controls.FindActionMap("Cuisine", true);
            gameMap = map;
            StickFix.Apply(controls);
            scrub = map.FindAction("Scrub", true);
            // l'asset des contrôles survit aux changements de scène : on se désabonne dans OnDestroy
            scrub.performed += OnScrubPerformed;
            scrub.canceled += OnScrubCanceled;
            power = map.FindAction("Power", true);
            submit = map.FindAction("Submit", true);
            map.Enable();

            // nuit du jour : la même partie pour tout le monde aujourd'hui (voir DailyNight)
            rng = new System.Random(randomRuns ? DailyNight.Seed(SceneManager.GetActiveScene().name) : 1998);
            var found = FindObjectsByType<Stain>(FindObjectsSortMode.None);
            // parties aléatoires : les taches posées au sol se décalent un peu
            if (randomRuns && stainJitter > 0)
                foreach (var st in found)
                    if (!st.final && st.Y < .2f && !st.OnFront)
                    {
                        var p = st.transform.position;
                        st.transform.position = new Vector3(p.x + (float)(rng.NextDouble() * 2 - 1) * stainJitter, p.y, p.z);
                    }
            stains = found.OrderBy(s => s.X).ToList();
            waters = FindObjectsByType<WaterPuddle>(FindObjectsSortMode.None).ToList();
            props = FindObjectsByType<FragileProp>(FindObjectsSortMode.None).ToList();
            radio = FindFirstObjectByType<RadioProp>();
            best = PlayerPrefs.GetInt("cuisine-best", 0);
            score = CarryScore; CarryScore = 0;

            // motifs : dans l'ordre de la pièce, de gauche à droite ; la grande flaque a le sien
            int regular = stains.Count(x => !x.final);
            var order = randomRuns ? StainPatterns.RandomOrder(patternSet, regular, rng)
                : patternSet == "bathroom" ? StainPatterns.Bathroom : StainPatterns.Kitchen;
            // sang séché : une tache sur N, jamais la première ; au hasard si les parties sont aléatoires
            var driedIdx = new HashSet<int>();
            if (driedEvery > 0)
            {
                if (randomRuns)
                {
                    var cand = Enumerable.Range(1, Mathf.Max(0, regular - 1)).OrderBy(_ => rng.Next()).ToList();
                    foreach (var i in cand.Take(regular / driedEvery)) driedIdx.Add(i);
                }
                else for (int i = 0; i < regular; i++) if (i % driedEvery == 1) driedIdx.Add(i);
            }
            int k = 0;
            foreach (var st in stains)
            {
                if (st.final) { if (string.IsNullOrEmpty(st.pattern)) st.pattern = "finale"; continue; }
                if (string.IsNullOrEmpty(st.pattern)) st.pattern = order[k % order.Length];
                if (driedIdx.Contains(k)) st.MarkDried();
                k++;
            }
            foreach (var w in waters) w.SetCapacity(puddleCapacity);
            // (pas de « ?? » avec les composants Unity : un composant absent n'est pas un vrai null dans l'éditeur)
            if (!TryGetComponent(out echo)) echo = gameObject.AddComponent<EchoRunner>();
            echo.game = this;
            if (!TryGetComponent(out steps)) steps = gameObject.AddComponent<KillerSteps>();
            steps.game = this;
            if (!hud.TryGetComponent(out partition)) partition = hud.gameObject.AddComponent<PatternHud>();
            partition.Init(this);
            gameObject.AddComponent<Doodles>().Init(this);   // ronds autour des taches

            soap.Init(controls);
            water = startWater;
            dirt = startDirt;
            DirtUpdate();

            if (musicTrack) clock.bpm = musicTrackBpm;   // une vraie musique : son tempo à elle
            else { sfx.BuildMusic(Spb); builtSpb = Spb; }
            // bruits qui font peur, de temps en temps
            var fr = gameObject.AddComponent<Frissons>();
            fr.sfx = sfx; fr.active = () => phase == Phase.Play && Settled && !director.WatchActive(clock.Now);   // pendant la surveillance, on n'entend que lui
            Frissons.House(gameObject, sfx, () => phase == Phase.Play && Settled && !director.WatchActive(clock.Now));
            calmRoom = calmFirstStain && patternSet == "bathroom" && Night.Level == 0;
            // Le navigateur bloque l'audio jusqu'à la première touche : dspTime reste figé.
            // On attend qu'il avance pour démarrer le rythme (immédiat dans l'éditeur).
            phase = Phase.Wait;
            waitDsp = AudioSettings.dspTime;
            firstRoom = SceneManager.GetActiveScene().buildIndex == 0;
            if (firstRoom && Night.Level == 0) learned.Clear();
            hud.Banner(roomTitle, Pad.Scrub + "     " + Pad.Up, 3600f, "#ffffff");   // le titre, et les commandes en pictos
            // écran d'attente de la première pièce : la démo se lance si personne n'appuie (pas au retour de la démo)
            // retour de la démo : l'appui qui l'a arrêtée compte comme le départ (lu une seule fois, ici)
            startFromDemo = DemoMode.StartNow; DemoMode.StartNow = false;
            if (firstRoom && Night.Level == 0 && !startFromDemo)
            {
                demo = gameObject.AddComponent<DemoMode>();
                demo.Init(this, gameMap);
            }
            // menu principal, histoire, comment jouer (au retour de la démo, l'appui a déjà compté : on commence à l'histoire)
            if (firstRoom && Night.Level == 0)
            {
                menu = gameObject.AddComponent<MenuFlow>();
                menu.Init(this, gameMap, startFromDemo);
            }
        }

        bool startFromDemo;

        DemoMode demo;
        MenuFlow menu;

        double waitDsp;
        bool scoreAsked;
        InputActionMap gameMap;
        readonly StartGate gate = new StartGate();
        bool firstRoom;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int BrowserAudioRunning();
        bool AudioUnlocked() => BrowserAudioRunning() == 1;
#else
        bool AudioUnlocked() => AudioSettings.dspTime > waitDsp + .05;
#endif

        void Begin()
        {
            // réglages du back-office de la borne (extradata Anatidae) : 1 = normal
            clock.speed = Anatidae.Speed;
            clock.windowMs *= Anatidae.Tolerance; minWindowMs *= Anatidae.Tolerance;
            noiseSpeed *= Anatidae.Noise;
            if (musicTrack)
            {
                // le fichier part dans 0,15 s ; le premier temps tombe quand le fichier l'atteint (plus vite si la borne accélère)
                double first = musicTrackFirstBeat / clock.speed;
                clock.StartAt(.15 + first);
                sfx.PlayTrack(musicTrack, clock.T0 - first, clock.speed);
            }
            else
            {
                // réglage « vitesse » de la borne : les notes longues de la musique sont refaites au bon tempo
                if (System.Math.Abs(Spb - builtSpb) > 1e-4) { sfx.BuildMusic(Spb); builtSpb = Spb; }
                clock.StartAt(.15);
            }
            nextBeat = clock.T0;
            phase = Phase.Play;
            if (menu != null) menu.Close();
            foreach (var s in stains) s.lastHit = clock.T0;
            hud.Banner(Night.Level > 0 ? roomTitle + " · " + Night.Label : roomTitle, "", 2f, "#ffffff", true);
        }

        void Update()
        {
            float dt = Mathf.Min(.05f, Time.deltaTime);
            double t = clock.Now;
            if (phase != Phase.Play) { scrubPresses.Clear(); scrubReleases.Clear(); }

            if (phase == Phase.Wait)
            {
                if (menu != null && !menu.Done) menu.Tick();
                // sens du stick : seulement quand l'écran demande « vers le haut » (sur le titre, un coup vers le bas fausserait le réglage)
                if (firstRoom && (menu == null || menu.Current == MenuFlow.Screen.HowTo)) StickFix.Calibrate(controls);
                // avec le menu, la partie part quand « comment jouer » est passé ; la démo ne part que de l'écran titre
                bool ready = menu != null ? menu.Done : StartGate.AnyPressed(gameMap);
                bool pressed = ready || StartGate.AnyPressed(gameMap);
                if (pressed && demo != null) demo.Touched();   // quelqu'un est là : pas de démo
                if ((menu == null || ready) && gate.Ready(AudioUnlocked(), ready, firstRoom)) Begin();
                else if (demo != null && demo.ShouldStart && menu.Current == MenuFlow.Screen.Title)
                {
                    // personne ne joue : la démo démarre, sans le son si le navigateur le bloque encore
                    if (!AudioUnlocked()) AudioClock.Silent = true;
                    demo.OnStarted(); Begin();
                }
                // on peut déjà bouger et sauter pendant qu'on attend le son
                else { if (menu == null) soap.Tick(dt, t, this); soap.Visual(t, dt, 0, this); return; }
            }

            // musique : on programme les temps un peu en avance sur l'horloge audio,
            // sans rattraper des temps déjà passés (après un blocage de l'onglet, par exemple)
            if (phase == Phase.Play && !musicTrack)
                while (nextBeat < AudioClock.Dsp + .12)
                {
                    if (nextBeat < AudioClock.Dsp - .05) { nextBeat += Spb; beatIdx++; continue; }
                    sfx.ScheduleBeat(beatIdx, nextBeat, Spb, Layers);
                    nextBeat += Spb; beatIdx++;
                }

            if (phase == Phase.Over)
            {
                if (hud.EndVisible && !scoreAsked) { scoreAsked = true; ScoreEntry.AskIfRecord(hud.font, controls, score); }
                if (hud.EndVisible && !ScoreEntry.Blocking && submit.WasPressedThisFrame()) Restart();
                return;
            }

            var bd = clock.BeatDelta(t);
            float ph = clock.Phase01(t);
            if (phase == Phase.Play && bd.n != lastBeatSeen) { lastBeatSeen = bd.n; if (bd.n >= 0) OnBeat(bd.n); }

            if (DemoMode.Active && firstRoom) StickFix.Calibrate(controls);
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
                while (scrubReleases.Count > 0)
                {
                    double age = System.Math.Max(0, InputState.currentTime - scrubReleases.Dequeue());
                    if (age > .25) age = 0;
                    echo.Release(exactInputTiming ? t - age : t);
                }
                // pilote automatique (tournage de la bande-annonce) : frappe pile sur chaque note du motif
                if ((TrailerFlags.Auto || DemoMode.Active) && echo.Active)
                    foreach (var sl in echo.notes.ToArray())
                        if (!sl.judged && !sl.held && t >= echo.NoteTime(sl)) echo.Press(echo.NoteTime(sl));
                // … et pendant qu'il regarde, il frotte pile sur ses pas
                if ((TrailerFlags.Auto || DemoMode.Active) && steps.Active)
                    foreach (var st in steps.steps.ToArray())
                        if (!st.used && t >= steps.StepTime(st) && t < steps.StepTime(st) + .1) OnScrub(steps.StepTime(st));
                if (usePatterns) echo.Tick(t);
                if (power.WasPressedThisFrame()) OnPower(t);
                soap.Tick(dt, t, this);
                Rules(t, dt);
            }
            else if (phase == Phase.Trans && t >= transUntil) { if (!GoToChase()) EndGame(); }

            soap.Visual(t, dt, ph, this);
            float pulse = Mathf.Max(0, 1 - ph * 4);
            // les taches battent le rythme ; celle qu'on frotte suit les notes de son motif (les gouttes)
            var near = phase == Phase.Play ? NearStain() : null;
            foreach (var s in stains)
            {
                if (echo.Active && echo.stain == s) s.Pulse(echo.NotePulse(t), 1, echo.NextNoteApproach(t));
                else s.Pulse(pulse, s == near ? 1 : 0, s == near ? ph : -1);
            }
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
            // il regarde : le moindre mouvement le prévient (caché sous la table, on ne risque rien)
            if (director.Watching(t) && !soap.Hidden && (soap.V > .9f || Mathf.Abs(soap.Vy) > .5f)) director.Caught("TU AS BOUGÉ");
            bool running = soap.V > 5 && !sliding;
            if (running) AddNoise(5 * dt, t);
            float decay = (t < bubbleUntil ? 14 : 1.5f) * (soap.Hidden ? 3 : soap.Crouch ? 1.6f : 1);
            if (alertUntil > 0) decay = t < bubbleUntil || soap.Hidden ? 22 : soap.Crouch ? 13 : 0;
            noise = Mathf.Max(0, noise - decay * dt);

            // eau : les flaques remplissent le savon
            // boucle simple (pas de LINQ avec capture à chaque image : moins de ramasse-miettes sur la borne)
            WaterPuddle pud = null;
            foreach (var w in waters)
                if (!w.dry && Mathf.Abs(w.X - soap.X) < .85f && Mathf.Abs(w.Y - soap.Y) < .3f) { pud = w; break; }
            bool on = pud != null;
            if (on && !onWater && water < 95)
            {
                sfx.Play("glug"); soap.Gulp = 1;
                fx.Burst(SoapPos(.3f), 18, "#7cc8ff"); fx.Wave(SoapPos(0), 1.8f, .45f, CuisineArt.Hex("#7cc8ff"));
                lightBoost = 1; fullSaid = false;
            }
            if (on && water < 100)
            {
                water += pud.Take(Mathf.Min(45 * dt, 100 - water));
                if (pud.dry) hud.Tip("FLAQUE À SEC · ELLE SE REMPLIT GOUTTE À GOUTTE", "#8bb8d8");
                waterSfx -= dt; if (waterSfx <= 0) { sfx.PlayRandom("drip"); waterSfx = .18f; }
                if (water >= 100 && !fullSaid) { fullSaid = true; sfx.Play("full"); soap.Gulp = .7f; }
            }
            onWater = on;
            if (on) soap.WetUntil = t + 2.5;

            // trop de bruit : petit screamer quand la jauge passe les trois quarts (une fois, jusqu'à ce qu'elle redescende)
            if (phase == Phase.Play && !noiseScared && noise >= noiseCap * .75f) { noiseScared = true; Screamer.Play(Screamer.Kind.Scare, .5f); }
            else if (noise < noiseCap * .45f) noiseScared = false;
            if (noiseCanKill && noise >= 99 && alertUntil == 0 && !god)
            {
                alertUntil = t + Spb * 2; hud.Flash(.4f, "#ff0010"); sfx.Play("slam");
                director.BustDoor(soap.X); hud.Banner("IL T'A ENTENDU", "", 1.6f, "#ff4040", true);
            }
            // salle de bain : le bruit ne fait pas venir le tueur, mais il le rapproche (pas pendant le début calme)
            if (!noiseCanKill && noiseStealsBeats > 0 && !Calm && cleaned >= 1 && noise >= noiseCap - .5f && t >= noiseStealCd && phase == Phase.Play)
            {
                noiseStealCd = t + Spb * 8;
                int sn = StoryBeat(clock.BeatDelta(t).n);
                limitBeats = Mathf.Max(sn + 8, limitBeats - noiseStealsBeats);
                noise = noiseCap * .45f;
                sfx.Play("door"); sfx.Play("creak"); shake = Mathf.Max(shake, .2f); hud.Flash(.25f, "#ff0010");
                Screamer.Play(Screamer.Kind.Glitch, .3f, .6f);
                hud.Tip("- TEMPS · FROTTE EN RYTHME, PAS AU HASARD", "#ff6a3c");
            }
            if (alertUntil > 0 && t > alertUntil) { alertUntil = 0; StartTransition("IL ARRIVE", "heard"); return; }
            if (pendingTransAt > 0 && t >= pendingTransAt) { pendingTransAt = -1; StartTransition("IL T'A TROUVÉ", pendingReason); }
        }

        void OnBeat(int n)
        {
            if (pendingSpeedUp && !echo.Active && !director.WatchActive(clock.Now)) SpeedUp();
            // début calme : la maison attend que la première tache soit propre
            if (Calm) { calmBeats = n + 1; bump = n % 4 == 0 ? .06f : .03f; return; }
            int sn = StoryBeat(n);
            director.OnBeat(sn);
            if (radio && radio.on) { sfx.PlayVariant("radio", n); AddNoise(3.5f, clock.Now); }
            bump = n % 4 == 0 ? .06f : .03f;
            // les taches qu'on laisse trop longtemps s'étalent (jusqu'à 1,7 fois)
            if (spreadStains && n % 4 == 0)
            {
                double now = clock.Now;
                foreach (var st in stains)
                {
                    if (st.done || st.final || now - st.lastHit < Spb * 8 || st.hp >= st.max * 1.7f) continue;
                    st.hp = Mathf.Min(st.max * 1.7f, st.hp + .3f); st.Refresh();
                }
            }
            if (sn >= limitBeats && phase == Phase.Play && pendingTransAt < 0)
            {
                if (!string.IsNullOrEmpty(nextScene)) { if (Once("timeUp")) director.OnTimeUp(); }
                else StartTransition("IL T'A TROUVÉ", "time");
            }
        }

        // ---------------- actions ----------------
        void OnScrub(double t)
        {
            // il regarde : frotter fait du bruit (la bulle de silence le couvre, la cachette aussi)…
            // sauf pile sur un de ses bruits (ses pas, ses coups contre la vitre), qui couvre le frottement
            if (steps.Active && director.WatchActive(t))
            {
                if (steps.TryCover(t, out bool pf)) { Covered(pf, t); return; }
                if (director.Watching(t) && !soap.Hidden && t >= bubbleUntil) { partition.Judge(PatternHud.Result.Miss); director.Caught("TU AS FROTTÉ ENTRE " + steps.label); }
                return;
            }
            if (director.Watching(t) && !soap.Hidden && t >= bubbleUntil) { director.Caught("TU AS FROTTÉ"); return; }
            if (radio && radio.on && Mathf.Abs(soap.X - radio.X) < 1.6f && Mathf.Abs(soap.Y - 1.05f) < .35f)
            {
                radio.Set(false); sfx.Play("click");
                return;
            }
            if (t < slipUntil) return;   // il glisse : l'appui ne compte pas
            if (usePatterns && echo.Active) { echo.Press(t); return; }
            var s = NearStain();
            if (s == null) return;
            if (usePatterns)
            {
                // pas encore de motif : savon sec, ou le motif va commencer
                if (water < 8) { s.hp -= .15f; UpdateStain(s); sfx.Play("dry"); dryHintUntil = t + 4; fx.Burst(StainPos(s, .3f), 6, "#b89a80"); }
                return;
            }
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
                hud.Pop(j.perfect ? "MOUSSE ! PARFAIT" : "MOUSSE !", j.perfect ? "#f1eeea" : "#f1eeea");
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

        // frottement couvert par un bruit du tueur : il n'entend rien, la tache proche part un peu
        void Covered(bool perfect, double t)
        {
            sfx.Play(perfect ? "scrubPerfect" : "scrub", .3f);   // à peine audible sous son bruit
            var s = NearStain();
            partition.Judge(s != null && s.dried && !perfect ? PatternHud.Result.Dull : perfect ? PatternHud.Result.Perfect : PatternHud.Result.Good);
            if (s == null || water < 8) return;
            if (s.dried && !perfect) return;
            water = Mathf.Max(0, water - 4); AddDirt(dirtPerHit);
            s.hp -= s.max * (perfect ? .2f : .14f); s.lastHit = t;
            onBeat++; score += Mathf.RoundToInt((perfect ? 150 : 90) * Mult);
            CountHit(perfect);
            fx.Burst(StainPos(s, .2f), perfect ? 12 : 7, "#ffb0a0");
            lightBoost = .5f;
            ComboUp(perfect);
            UpdateStain(s);
        }

        void OnPower(double t)
        {
            // jauge pleine : le bouton pouvoir lance le Grand Bain (3 boutons maximum sur la borne)
            if (allowGrandBain && ulti >= 100) { Ulti(); return; }
            if (water < bubbleCost) { sfx.Play("empty"); dryHintUntil = t + 4; return; }   // la goutte au-dessus de la flaque la plus proche rebondit
            water -= bubbleCost; bubbleUntil = t + Spb * 8;
            sfx.Play("bubble");
        }

        void Knock(FragileProp pr, double t)
        {
            pr.Fall(soap.X);
            sfx.Play("crash"); fx.Burst(new Vector3(pr.X, pr.Y + .3f, 0), 10, "#cfd8e0"); shake = Mathf.Max(shake, .15f);
            AddNoise(35, t);
            Screamer.Play(Screamer.Kind.Scare, .5f);   // petit screamer : l'objet tombe, il a peut-être entendu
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
                if (w.dry) continue;
                float d = Mathf.Abs(w.X - soap.X) + Mathf.Abs(w.Y - soap.Y) * 2;
                if (d < bd) { bd = d; b = w; }
            }
            return b;
        }

        double noiseStealCd;

        // précision de la pièce, pour le rang de fin (voir RoomRank)
        int hitPerfect, hitGood, hitMiss;
        public void CountHit(bool perfect) { if (perfect) hitPerfect++; else hitGood++; }
        public void CountMiss() => hitMiss++;
        public float Accuracy { get { int n = hitPerfect + hitGood + hitMiss; return n == 0 ? 0 : (hitPerfect + .6f * hitGood) / n; } }

        // pièce propre : le rang, et le meilleur du jour sur la borne (pas pour la démo ni le pilote automatique)
        void ShowRank()
        {
            string r = RoomRank.Of(Accuracy);
            int pct = Mathf.RoundToInt(Accuracy * 100);
            bool auto = DemoMode.Active || TrailerFlags.Auto;
            bool best = !auto && RoomRank.Save(roomTitle, r);
            hud.Banner("RANG " + r, "", 3f, RoomRank.Color(r), true);
            Debug.Log($"[Rang] {roomTitle} : {r} ({pct} %, {hitPerfect} parfaits, {hitGood} bien, {hitMiss} ratés){(auto ? " · démo, non enregistré" : "")}");
        }

        // trois coups à côté d'affilée : le savon glisse, plus moyen de frotter pendant un instant (le spam ne paie pas)
        [HideInInspector] public double slipUntil;
        int errStreak;
        public void PressOk() => errStreak = 0;
        public void PressError(double t)
        {
            if (++errStreak < 3) return;
            errStreak = 0; slipUntil = t + .6;
            sfx.Play("slide"); shake = Mathf.Max(shake, .12f); soap.Gulp = .8f;
            if (Learn("slipTuto")) hud.Tip("TROIS COUPS À CÔTÉ : LE SAVON GLISSE", "#ff6a3c", 2.6f);
        }

        public void AddNoise(float v, double t)
        {
            if (t < bubbleUntil) return;
            noise = Mathf.Min(noiseCap, noise + v * noiseSpeed);
        }

        // une erreur casse le combo, et vide la jauge du Grand Bain si elle n'est pas encore pleine
        public void ComboBreak()
        {
            combo = 0;
            if (ulti < 100) ulti = 0;
        }

        public void ComboUp(bool perfect)
        {
            combo++; maxCombo = Mathf.Max(maxCombo, combo); AddUlti(perfect ? 3 : 1.5f);
            string name = combo == 4 ? "+ BASSE" : combo == 10 ? "+ BATTERIE" : null;
            if (name != null) { hud.BigText("COMBO ×" + combo, "#f1eeea"); sfx.Play("comboUp"); fovKick = 6; }
            else if (combo % 10 == 0) hud.BigText("COMBO ×" + combo, "#f1eeea");
        }

        void AddUlti(float v)
        {
            if (!allowGrandBain) return;
            float was = ulti;
            ulti = Mathf.Min(100, ulti + v);
            if (was < 100 && ulti >= 100 && phase == Phase.Play)
            {
                sfx.Play("full");   // la jauge clignote, « PRÊT » et le bouton s'affichent à côté
            }
        }

        // GRAND BAIN : une vague nettoie les taches proches (en partie seulement), vide l'eau du savon
        // et s'entend dans toute la maison. La grande flaque finale n'est jamais touchée.
        void Ulti()
        {
            ulti = 0; ultiMusicUntil = clock.Now + Spb * 8;
            sfx.Play("ulti"); hud.Flash(.95f, "#ffffff"); shake = .6f;
            hud.BigText("GRAND BAIN !", "#ffffff"); fovKick = 12; lightBoost = 4;
            fx.Wave(SoapPos(0), 4.5f, .8f, Color.white); fx.Wave(SoapPos(0), 3, .6f, CuisineArt.Hex("#bfe6ff"));
            double t = clock.Now;
            foreach (var s in stains.ToList())
                if (!s.done && !s.final && Mathf.Abs(s.X - soap.X) < 3.5f && Mathf.Abs(s.Y - soap.Y) < 1.6f) { s.hp -= s.max * .6f; s.lastHit = t; UpdateStain(s); }
            water = 0;
            noise = Mathf.Min(noiseCap, noise + 45);
            hud.Tip("ÇA A FAIT BEAUCOUP DE BRUIT…", "#ff6a3c");
            fx.Burst(SoapPos(.5f), 40, Color.white); // 160 dans le proto : réduit pour le rendu logiciel de la borne
        }

        public void UpdateStain(Stain s)
        {
            if (s.hp <= 0) { CleanStain(s); return; }
            s.Refresh();
        }

        public void CleanStain(Stain s)
        {
            if (s.done) return;
            s.Hide();
            cleaned++; int pts = Mathf.RoundToInt(250 * Mult); score += pts; AddUlti(10);
            sfx.Play("clean"); fx.Burst(StainPos(s, .3f), 40, CuisineArt.Hex("#dff4ff"));
            hud.Pop("+" + pts, "#ffffff"); fx.Wave(StainPos(s, 0), 3, .5f, CuisineArt.Hex("#bfe6ff"));
            fovKick = Mathf.Max(fovKick, 5); shake = Mathf.Max(shake, .14f); lightBoost = 2;
            dirt++; DirtUpdate();
            if (!s.final) pendingSpeedUp = true;
            if (calmRoom && cleaned == 1) EndCalm();
            if (stains.All(x => x.done)) { ShowRank(); director.OnRoomCleared(); }
            if (s.final)
            {
                sfx.Play("slam"); director.BustDoor(soap.X); hud.Flash(.4f, "#ff0010");
                pendingTransAt = clock.Now + .7; pendingReason = "clean";
            }
        }

        // fin du début calme : le chrono démarre, les taches recommencent à s'étaler à partir de maintenant
        void EndCalm()
        {
            double now = clock.Now;
            foreach (var st in stains) st.lastHit = now;
        }

        public void AddDirt(float a) { dirt += a; DirtUpdate(); }
        void DirtUpdate() => soap.SetDirt(Mathf.Min(1, dirt / 20f));
        public string SoapState { get { float p = Mathf.Min(1, dirt / 20f); return p < .3f ? "PROPRE" : p < .65f ? "SALE" : "MOISI"; } }

        // ---------------- fin ----------------
        void StartTransition(string reason, string kind)
        {
            if (phase != Phase.Play) return;
            phase = Phase.Trans; endReason = kind;
            sfx.StopMusic();
            director.Lunge(soap.X);
            // l'animation Blender (il te voit, il te court après), puis coupe franche sur la poursuite
            introCut = Screamer.HasIntro && !string.IsNullOrEmpty(chaseScene) && Application.CanStreamedLevelBeLoaded(chaseScene);
            if (introCut)
            {
                // Le film de transition reste à l'écran par-dessus le chargement de la poursuite (Screamer survit au changement de scène).
                // Le chargement bloque le jeu un instant au tout début du film, quand le monstre attend immobile au fond du couloir :
                // le film reprend ensuite là où il en était, et la poursuite démarre dès sa dernière image, sans blocage.
                Screamer.Play(Screamer.Kind.Intro);
                CarryScore = score; ChaseGame.FromSalon = true;
                transUntil = double.MaxValue;
                SceneManager.LoadSceneAsync(chaseScene);
                return;
            }
            transUntil = clock.Now + 2.6;
            Screamer.Play(Screamer.Kind.Face, 1f); shake = .35f;
            hud.Banner(reason, "COURS !", 2.5f, "#e3202c", true);
        }

        void EndGame()
        {
            phase = Phase.Over;
            sfx.Play("caught");
            if (score > best) { best = score; PlayerPrefs.SetInt("cuisine-best", best); PlayerPrefs.Save(); }
            best = Mathf.Max(best, Anatidae.BestOnCabinet);
            string title, sub, col;
            if (endReason == "clean") { title = "SALON NETTOYÉ"; sub = "… mais il t'a trouvé. La poursuite arrive bientôt."; col = "#f1eeea"; }
            else if (endReason == "heard") { title = "IL T'A ENTENDU"; sub = "Trop de bruit dans le salon."; col = "#e3202c"; }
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

        // on rejoue depuis le début de la maison (première scène de la build : la salle de bain)
        public void Restart()
        {
            CarryScore = 0; Night.Reset(); learned.Clear();
            if (SceneManager.sceneCountInBuildSettings > 0) SceneFader.Load(Anatidae.StartScene);
            else SceneFader.Load(SceneManager.GetActiveScene().name);
        }

        // après chaque tache, la fenêtre pour frotter se resserre un peu. Le tempo, lui, ne bouge plus :
        // une accélération en cours de pièce décalait la musique (notes longues faites pour l'ancien tempo)
        // et une vraie musique ne peut pas accélérer sans changer de hauteur.
        void SpeedUp()
        {
            pendingSpeedUp = false;
            clock.windowMs = Mathf.Max(minWindowMs, clock.windowMs - windowShrinkMs);
        }

        // fin de la cuisine (il t'a trouvé ou entendu) : on enchaîne sur la poursuite, en gardant le score
        bool GoToChase()
        {
            if (string.IsNullOrEmpty(chaseScene) || !Application.CanStreamedLevelBeLoaded(chaseScene)) return false;
            phase = Phase.Over;
            CarryScore = score;
            SceneFader.Load(chaseScene);
            return true;
        }

        // on passe à la pièce suivante en gardant le score
        public void GoToNextRoom()
        {
            if (string.IsNullOrEmpty(nextScene) || phase == Phase.Over) return;
            phase = Phase.Over;
            CarryScore = score;
            sfx.StopMusic();
            SceneFader.Load(nextScene);
        }

        Vector3 SoapPos(float dy) => new Vector3(soap.X, soap.Y + dy, 0);
        static Vector3 StainPos(Stain s, float dy) => new Vector3(s.X, s.ViewY + dy, s.ViewZ);

        void OnScrubPerformed(InputAction.CallbackContext ctx) => scrubPresses.Enqueue(ctx.time);
        void OnScrubCanceled(InputAction.CallbackContext ctx) => scrubReleases.Enqueue(ctx.time);

        void OnDisable() { controls?.FindActionMap("Cuisine")?.Disable(); }

        void OnDestroy()
        {
            if (scrub == null) return;
            scrub.performed -= OnScrubPerformed;
            scrub.canceled -= OnScrubCanceled;
        }
    }
}
