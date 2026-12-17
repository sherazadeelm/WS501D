using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // La mise en scène de la cuisine : radio, tueur derrière la fenêtre, porte du fond, ampoules qui clignotent.
    // La tension monte avec la propreté de la pièce (étapes 1 à 3, comme dans le proto).
    // À partir de l'étape 1, il vient régulièrement à la fenêtre : « NE BOUGE PLUS ».
    public class KitchenDirector : RoomDirector
    {
        public enum KMode { None, Pass, Window, Door, Burst }

        public Transform endDoor;
        public SidePlatform endDoorPlat;
        [Tooltip("Ampoule du salon (émissive) : orange, puis rouge quand il approche")]
        public Bulb salonBulb;
        public Bulb[] bulbs;
        [Tooltip("Position X du centre de la fenêtre")]
        public float windowX = 38.5f;
        [Tooltip("Salon : la photo du portrait de famille. Quand il regarde, elle disparaît et on le voit dans le cadre (vide = une vraie fenêtre)")]
        public GameObject portrait;
        [Tooltip("Salon : hauteur du centre du portrait")]
        public float windowTop = 3.96f;
        public int radioBeat = 20;

        [HideInInspector] public KMode kMode;
        double passT0, scareUntil, rattleUntil, signUntil;
        string scareKind = "";
        float doorBaseX;
        Vector3 baseScale = Vector3.one;
        readonly HashSet<string> fired = new HashSet<string>();

        bool Once(string k) => fired.Add(k);
        int nextWatchBeat = -1;

        void Start()
        {
            doorBaseX = endDoor.position.x;
            baseScale = killer.localScale;
            if (game.randomRuns) radioBeat += RandInt(-8, 12);
            killer.gameObject.SetActive(false);
        }

        public override void OnBeat(int n)
        {
            if (n == radioBeat && Once("radio"))
            {
                game.radio.Set(true);   // l'aide du haut montre la radio (et le stick pour sauter dessus)
            }
            var reg = game.stains.Where(s => !s.final).ToList();
            float f = reg.Count == 0 ? 1 : reg.Count(s => s.done) / (float)reg.Count;
            int st = f >= 1 ? 3 : f >= .5f ? 2 : f >= .2f ? 1 : 0;
            if (st > stage)
            {
                stage = st;
                if (st == 1) { kMode = KMode.Pass; passT0 = Now; game.sfx.Play("creakLong"); }
                if (st == 2) { kMode = KMode.Window; Scare("window"); StartWatch(5, 0); }
                if (st == 3)
                {
                    game.hud.Banner("LA GRANDE FLAQUE", "", 3f, "#ff4040", true);   // son anneau rouge montre où elle est
                    kMode = KMode.Door; rattleUntil = Now + 1.5; game.sfx.Play("door"); game.hud.Flash(.25f, "#ff0010");
                    var fin = game.stains.FirstOrDefault(s => s.final);
                    if (fin) fin.SetRingColor(CuisineArt.Hex("#ff3030", .6f));
                }
            }
            bool rnd = game.randomRuns;
            if (stage == 1 && kMode == KMode.None && (rnd ? Rand01() < .1f : n % 12 == 6) && !WatchActive(Now)) { kMode = KMode.Pass; passT0 = Now; }
            // il vient régulièrement à la fenêtre : un avertissement, puis il regarde quelques temps.
            // Parties aléatoires : il revient à des moments imprévisibles, plus souvent quand la pièce est presque propre,
            // et l'avertissement est parfois très court.
            if (stage >= 1 && nextWatchBeat < 0) nextWatchBeat = n + Paced(RandInt(6, 14));
            bool due = rnd ? n >= nextWatchBeat : n % 16 == 10;
            if (stage >= 1 && stage < 3 && due && game.alertUntil == 0 && !(watchUntil > 0 && Now < watchUntil + Spb * 4))
            {
                kMode = KMode.None;
                if (rnd) { StartWatch(RandInt(3, 7) + stage, Rand01() < .35f ? 1 : 2); nextWatchBeat = n + Paced(RandInt(12, 23) - stage * 2); }
                else StartWatch(4 + stage, 2);
            }
            if (stage == 3 && n % 16 == 0) { rattleUntil = Now + .7; game.sfx.Play("door"); }
            if (stage == 1 && n % 4 == 0) { if (Random.value < .5f) signUntil = Now + Spb * 2; if (Random.value < .3f) rattleUntil = Now + .8; }
            if (stage >= 2) { if (n % 4 == 2) game.sfx.Play("breath"); if (Random.value < .25f) signUntil = Now + Spb * 1.5; }
            if (game.alertUntil > 0) game.sfx.Play("step");
            // il passe dans la pièce d'à côté : des pas qui approchent puis s'éloignent
            if (kMode == KMode.Pass)
            {
                float p = Mathf.Clamp01((float)((Now - passT0) / (8 * Spb)));
                game.sfx.PlayPan("step", .3f + .6f * Mathf.Sin(Mathf.PI * p), Mathf.Lerp(-.8f, .8f, p));
            }
        }

        // à la fenêtre, il tape contre la vitre : plus la pièce est propre, plus son rythme est piégeux
        protected override string StepPattern()
        {
            var pool = stage >= 2 || Night.Level > 0 ? new[] { "boite", "rapides", "traine" } : new[] { "lourds", "traine" };
            return pool[RandInt(0, pool.Length)];
        }
        protected override string StepSound => "thud";
        protected override string StepLabel => "SES COUPS";

        void Scare(string kind)
        {
            scareKind = kind; scareUntil = Now + (kind == "window" ? .9 : .45);
            game.sfx.Play("sting", .6f); game.hud.Flash(.35f, "#ffffff");
            Screamer.Play(Screamer.Kind.Glitch, .5f);
            game.shake = Mathf.Max(game.shake, .4f); game.fovKick = -8;
        }

        // il t'a vu : la jauge de bruit est pleine, il arrive
        protected override void OnCaught(string why)
        {
            if (!WatchActive(Now)) game.hud.Banner("IL T'A VU", "", 1.8f, "#ff4040", true);   // pendant la surveillance, déjà au centre
            game.noise = 100;
            Screamer.Play(Screamer.Kind.Glitch, .4f);
        }

        // le tueur enfonce la porte du fond
        public override void BustDoor(float soapX)
        {
            endDoor.gameObject.SetActive(false);
            endDoorPlat.on = false;
            kMode = KMode.Burst;
            killer.gameObject.SetActive(true);
            killer.position = new Vector3(Mathf.Min(soapX + 5, doorBaseX), 0, 0);
            killer.rotation = Quaternion.Euler(0, 90, 0);
        }

        // il surgit juste devant le savon
        public override void Lunge(float soapX)
        {
            killer.gameObject.SetActive(true);
            if (kMode != KMode.Burst) killer.position = new Vector3(soapX + 3, 0, 0);
            killer.position = new Vector3(Mathf.Min(killer.position.x, soapX + 3.2f), 0, 0);
            killer.rotation = Quaternion.Euler(0, 90, 0);
            kMode = KMode.Burst;
        }

        void Update()
        {
            double t = Now;
            float ts = Time.time;
            // pendant la surveillance, il est à la fenêtre ; il repart ensuite
            if (watchUntil > 0 && kMode != KMode.Door && kMode != KMode.Burst)
            {
                if (t >= watchFrom - Spb * .5 && t < watchUntil) kMode = KMode.Window;
                else if (t >= watchUntil && kMode == KMode.Window) kMode = KMode.None;
            }
            // où se trouve le tueur
            if (portrait) killer.localScale = baseScale;
            var m = game.alertUntil > 0 ? KMode.Burst : kMode;
            if (m == KMode.Pass)
            {
                float p = (float)((t - passT0) / (8 * Spb));
                if (p > 1) { kMode = KMode.None; killer.gameObject.SetActive(false); }
                else killer.gameObject.SetActive(false);   // on ne le voit pas passer : seulement ses pas
            }
            else if (m == KMode.Window)
            {
                killer.gameObject.SetActive(true);
                float kz = t < scareUntil && scareKind == "window" ? 4.1f : 4.9f;
                if (portrait)
                {
                    killer.localScale = baseScale * 2f;   // en gros plan : son visage remplit le cadre
                    // derrière le mur, pile dans l'axe caméra → cadre : sa tête et ses épaules remplissent le portrait
                    kz -= .3f;
                    var c = Camera.main.transform.position;
                    float k = (kz - c.z) / (3.5f - c.z);
                    killer.position = new Vector3(c.x + (windowX - c.x) * k, c.y + (windowTop - c.y) * k - HeadBase.y * killer.localScale.y + .1f, kz);
                }
                else killer.position = new Vector3(windowX, -.5f, kz);
                killer.rotation = Quaternion.identity;
            }
            else if (m == KMode.Door || m == KMode.None) killer.gameObject.SetActive(false);
            if (portrait) portrait.SetActive(m != KMode.Window);
            if (killerHead) killerHead.localPosition = HeadBase + Vector3.up * (Mathf.Sin(ts * 2.5f) * .03f);

            // la porte du fond tremble
            if (endDoor.gameObject.activeSelf)
                endDoor.position = new Vector3(doorBaseX + (t < rattleUntil ? Mathf.Sin(ts * 45) * .05f : 0), endDoor.position.y, endDoor.position.z);

            // ampoules : elles clignotent quand il est proche ; la dernière faiblit
            bool flick = t < signUntil;
            for (int i = 0; i < bulbs.Length; i++)
            {
                float k = flick && Random.value < .3f ? .15f : 1;
                if (i == bulbs.Length - 1 && stage >= 2) k *= .7f;
                bulbs[i].SetLevel(k);
            }
            if (salonBulb)
            {
                var c = stage >= 2 ? CuisineArt.Hex("#ff3020") : CuisineArt.Hex("#ffa060");
                salonBulb.SetLevel((.7f + stage * .15f) * (flick && Random.value < .3f ? .2f : 1), c);
            }
            if (scareUntil > 0 && t > scareUntil) scareUntil = 0;
        }

        public override void SoapLight(float li, float x, float y)
        {
            if (Now < signUntil) li *= Random.value < .15f ? .1f : (.6f + Random.value * .4f);
            soapLight.intensity = li * 2.4f;
            soapLight.transform.position = new Vector3(x, 3.4f + y, -.8f);
        }
    }
}
