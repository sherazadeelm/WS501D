using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // La mise en scène de la salle de bain (première pièce, reprise du proto web) : on entend le tueur, on l'entrevoit,
    // puis il surgit. Coups à la porte, pas au-dessus, passage dans le couloir (« NE BOUGE PLUS »), lumière coupée,
    // apparition devant le savon, visage dans le miroir. Quand tout est propre (ou le temps écoulé), la porte s'ouvre
    // sur la cuisine. Le bruit ne fait pas venir le tueur ici : il plafonne (réglé dans CuisineGame).
    public class BathroomDirector : RoomDirector
    {
        enum KMode { None, Pass, Front }

        [Header("Porte de la cuisine")]
        public Transform door;
        public SidePlatform doorPlat;
        [Tooltip("Position X à atteindre, porte ouverte, pour passer dans la cuisine")]
        public float exitX = 39.2f;

        [Header("Ampoules et apparitions")]
        public Bulb[] bulbs;
        [Tooltip("Ampoule du couloir, vue par l'ouverture du mur")]
        public Bulb corridorBulb;
        [Tooltip("Le visage qui apparaît dans le miroir")]
        public Renderer mirrorFace;
        public float mirrorX = 26f;
        [Tooltip("Le screamer des yeux, devant le miroir (coupé pour le moment)")]
        public bool mirrorScare = false;
        [Tooltip("Le couloir derrière l'ouverture du mur : il y passe de x1 à x2")]
        public float corridorX1 = 7f, corridorX2 = 14f, corridorZ = 5.6f, corridorY = -.2f;

        [Header("Quand il te voit")]
        [Tooltip("Temps de musique retirés au chrono de la pièce")]
        public int stolenBeats = 16;

        [Header("Moments de peur (en temps de musique)")]
        public int knockBeat = 20, stepsBeat = 34, passBeat = 42, darkBeat = 50, frontBeat = 53, mirrorBeat = 64;

        KMode kMode;
        double passT0, darkUntil, frontUntil, mirrorUntil, rattleUntil;
        bool doorOpen;
        float doorBaseX;
        readonly HashSet<string> fired = new HashSet<string>();
        bool Once(string k) => fired.Add(k);

        public override bool FinalLocked => false;

        void Start()
        {
            if (door) doorBaseX = door.position.x;
            if (killer) killer.gameObject.SetActive(false);
            if (mirrorFace) mirrorFace.enabled = false;
            // parties aléatoires : les moments de peur changent à chaque partie (toujours dans le même ordre),
            // il traverse le couloir dans un sens ou dans l'autre, et il repasse une deuxième fois plus tard
            if (game.randomRuns)
            {
                knockBeat = Mathf.Max(16, knockBeat + RandInt(-3, 4));   // un début calme : on apprend à frotter d'abord
                stepsBeat = knockBeat + RandInt(10, 17);
                passBeat = stepsBeat + RandInt(6, 11);
                darkBeat = passBeat + RandInt(6, 13);
                frontBeat = darkBeat + RandInt(2, 5);
                mirrorBeat = frontBeat + RandInt(6, 19);
                pass2Beat = mirrorBeat + RandInt(10, 25);
                if (Rand01() < .5f) { float a = corridorX1; corridorX1 = corridorX2; corridorX2 = a; }
            }
            else pass2Beat = -100;
            if (Night.Level > 0)
            {
                knockBeat = Paced(knockBeat); stepsBeat = Paced(stepsBeat); passBeat = Paced(passBeat);
                darkBeat = Paced(darkBeat); frontBeat = Paced(frontBeat); mirrorBeat = Paced(mirrorBeat);
                pass2Beat = pass2Beat < 0 ? Paced(passBeat + 40) : Paced(pass2Beat);   // il repasse toujours, à partir de la 2e nuit
            }
        }

        int pass2Beat = -100, held;

        public override void OnBeat(int n)
        {
            var g = game; double t = Now;
            // tant que deux taches ne sont pas propres, le tueur ne se manifeste pas : son histoire attend
            if (!g.Settled) held = Mathf.Max(held, n - (knockBeat - 6));
            n -= held;
            if (n >= knockBeat && n <= knockBeat + 2)
            {
                rattleUntil = t + .35;
                if (n == knockBeat) g.sfx.Play("knock3");
            }
            if (n >= stepsBeat && n < stepsBeat + 6)
            {
                // on l'entend au-dessus, qui va d'un bout à l'autre de la pièce
                g.sfx.PlayPan("step", .6f, Mathf.Lerp(-.8f, .8f, (n - stepsBeat) / 5f));
            }
            if (n == passBeat - 2 && !doorOpen && Once("warn"))   // pièce déjà propre : on ne bloque plus le joueur qui part
            {
                StartWatch(7, 2);
                g.sfx.Play("creakLong", .9f);   // il entre dans le couloir
            }
            if (n == passBeat && fired.Contains("warn") && Once("pass")) { kMode = KMode.Pass; passT0 = t; g.sfx.Play("step"); }
            // deuxième passage, avec un avertissement plus court
            if (n == pass2Beat - 1 && pass2Beat + held < game.limitBeats - 10 && !doorOpen && Once("warn2"))
            {
                StartWatch(7, 1);
            }
            if (n == pass2Beat && Once("pass2") && fired.Contains("warn2")) { kMode = KMode.Pass; passT0 = t; g.sfx.Play("step"); }
            if (n == darkBeat && Once("dark")) { darkUntil = t + 3 * Spb; g.sfx.Play("click"); }
            if (n == frontBeat && Once("front"))
            {
                // il surgit dans le noir, juste devant le savon
                kMode = KMode.Front; frontUntil = t + .5;
                killer.gameObject.SetActive(true);
                killer.position = new Vector3(Mathf.Min(g.soap.X + 2.2f, exitX - 1), 0, 0);
                killer.rotation = Quaternion.Euler(0, 90, 0);
                Scare(Screamer.Kind.Face);
            }
            if (n == knockBeat + 6) g.sfx.Play("creakLong", .8f);   // après les coups, la porte grince
            if (n == stepsBeat + 8) g.sfx.Play("scratch", .8f);
            if (n > passBeat && n % 8 == 4) g.sfx.Play("breath", .7f);
            // il passe dans le couloir : on ne le voit pas, on entend ses pas (de plus en plus fort, puis ils s'éloignent)
            // (pendant la surveillance, ses pas sont joués en rythme par KillerSteps)
            if (kMode == KMode.Pass && !g.steps.Active)
            {
                float p = Mathf.Clamp01((float)((t - passT0) / (8 * Spb)));
                g.sfx.PlayPan("step", .35f + .65f * Mathf.Sin(Mathf.PI * p), Mathf.Lerp(-.8f, .8f, p));
            }
        }

        // premier passage : des pas lourds, réguliers ; ensuite (ou les nuits suivantes) il boite
        protected override string StepPattern() => fired.Contains("pass") || Night.Level > 0 ? "boite" : "lourds";

        void Scare(Screamer.Kind kind)
        {
            var g = game;
            Screamer.Play(kind, kind == Screamer.Kind.Face ? .9f : .75f);
            g.shake = Mathf.Max(g.shake, .4f); g.fovKick = -8;
        }

        // il t'a vu : il tape contre la porte, il se rapproche. Le chrono de la pièce perd du temps.
        protected override void OnCaught(string why)
        {
            var g = game; double t = Now;
            int n = g.StoryBeat(g.clock.BeatDelta(t).n);
            g.limitBeats = Mathf.Max(n + 8, g.limitBeats - stolenBeats);
            rattleUntil = t + 1.2; g.sfx.Play("slam"); g.sfx.Play("door");
            Screamer.Play(Screamer.Kind.Glitch, .45f);
            if (!WatchActive(t)) g.hud.Banner("IL T'A VU !", "", 2.6f, "#ff4040", true);   // pendant la surveillance, « IL T'A VU » est déjà au centre ; la jauge TEMPS baisse
        }

        public override void OnRoomCleared() => OpenDoor("LA PORTE S'OUVRE");

        public override void OnTimeUp()
        {
            game.sfx.Play("slam"); game.hud.Flash(.3f, "#ff0010");
            Screamer.Play(Screamer.Kind.Glitch, .4f, .7f);
            OpenDoor("LA PORTE S'OUVRE TOUTE SEULE");
        }

        void OpenDoor(string title)
        {
            if (doorOpen) return;
            doorOpen = true;
            if (door) door.gameObject.SetActive(false);
            if (doorPlat) doorPlat.on = false;
            game.sfx.Play("doorOpen");
            game.hud.Banner(title, "", 3f, "#f1eeea");
        }

        void Update()
        {
            if (game == null) return;
            double t = Now;
            float ts = Time.time;

            // où se trouve le tueur
            if (kMode == KMode.Pass)
            {
                float p = (float)((t - passT0) / (8 * Spb));
                if (p > 1) { kMode = KMode.None; killer.gameObject.SetActive(false); }
                else killer.gameObject.SetActive(false);   // on ne le voit pas passer : seulement ses pas
            }
            else if (kMode == KMode.Front && t > frontUntil) { kMode = KMode.None; killer.gameObject.SetActive(false); }
            if (killerHead) killerHead.localPosition = HeadBase + Vector3.up * (Mathf.Sin(ts * 2.5f) * .03f);

            // le visage dans le miroir, quand le savon passe devant
            if (mirrorScare && mirrorUntil == 0 && game.StoryBeat(game.clock.BeatDelta(t).n) >= mirrorBeat && Mathf.Abs(game.soap.X - mirrorX) < 7 && game.phase == CuisineGame.Phase.Play && Once("mirror"))
            {
                mirrorUntil = t + 1.1; Scare(Screamer.Kind.Eyes);
            }
            if (mirrorFace) mirrorFace.enabled = t < mirrorUntil && Random.value > .08f;

            // la porte tremble quand on frappe
            if (door && door.gameObject.activeSelf)
                door.position = new Vector3(doorBaseX + (t < rattleUntil ? Mathf.Sin(ts * 45) * .05f : 0), door.position.y, door.position.z);

            // ampoules : coupées dans le noir, elles clignotent quand il passe
            bool dark = t < darkUntil, passing = kMode == KMode.Pass;
            foreach (var b in bulbs) b.SetLevel(dark ? .05f : passing && Random.value < .25f ? .3f : 1);
            if (corridorBulb) corridorBulb.SetLevel(dark ? 0 : passing ? .4f + .6f * Random.value : .6f);

            // porte ouverte : on passe dans la cuisine
            if (doorOpen && game.phase == CuisineGame.Phase.Play && game.soap.X > exitX - .3f) game.GoToNextRoom();
        }

        public override void SoapLight(float li, float x, float y)
        {
            if (Now < darkUntil) li *= Random.value < .2f ? .05f : .25f;
            base.SoapLight(li, x, y);
        }
    }
}
