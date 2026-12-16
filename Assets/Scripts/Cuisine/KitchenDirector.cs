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
        public int radioBeat = 20;

        [HideInInspector] public KMode kMode;
        double passT0, scareUntil, rattleUntil, signUntil;
        string scareKind = "";
        float doorBaseX;
        readonly HashSet<string> fired = new HashSet<string>();

        bool Once(string k) => fired.Add(k);
        int nextWatchBeat = -1;

        void Start()
        {
            doorBaseX = endDoor.position.x;
            if (game.randomRuns) radioBeat += Random.Range(-8, 12);
            killer.gameObject.SetActive(false);
        }

        public override void OnBeat(int n)
        {
            if (n == radioBeat && Once("radio"))
            {
                game.radio.Set(true);
                game.hud.Banner("", "La radio s'est allumée toute seule… éteins-la vite !", 2.8f);
            }
            var reg = game.stains.Where(s => !s.final).ToList();
            float f = reg.Count == 0 ? 1 : reg.Count(s => s.done) / (float)reg.Count;
            int st = f >= 1 ? 3 : f >= .5f ? 2 : f >= .2f ? 1 : 0;
            if (st > stage)
            {
                stage = st;
                if (st == 1) { game.hud.Banner("", "… des pas dans la pièce d'à côté. Écoute bien …", 3f); kMode = KMode.Pass; passT0 = Now; game.sfx.Play("step"); }
                if (st == 2) { game.hud.Banner("IL TE REGARDE", "Ne bouge plus tant qu'il est à la fenêtre · frotte seulement quand il tape à la vitre", 2.6f, "#ff4040", true); kMode = KMode.Window; Scare("window"); StartWatch(5, 0); }
                if (st == 3)
                {
                    game.hud.Banner("TOUT EST PROPRE… OU PRESQUE", "Une dernière flaque, tout au fond, devant la porte. Il est juste derrière. Nettoie-la… et cours.", 3.8f, "#ff4040", true);
                    kMode = KMode.Door; rattleUntil = Now + 1.5; game.sfx.Play("door"); game.hud.Flash(.25f, "#ff0010");
                    var fin = game.stains.FirstOrDefault(s => s.final);
                    if (fin) fin.SetRingColor(CuisineArt.Hex("#ff3030", .6f));
                }
            }
            bool rnd = game.randomRuns;
            if (stage == 1 && kMode == KMode.None && (rnd ? Random.value < .1f : n % 12 == 6) && !WatchActive(Now)) { kMode = KMode.Pass; passT0 = Now; }
            // il vient régulièrement à la fenêtre : un avertissement, puis il regarde quelques temps.
            // Parties aléatoires : il revient à des moments imprévisibles, plus souvent quand la pièce est presque propre,
            // et l'avertissement est parfois très court.
            if (stage >= 1 && nextWatchBeat < 0) nextWatchBeat = n + Paced(Random.Range(6, 14));
            bool due = rnd ? n >= nextWatchBeat : n % 16 == 10;
            if (stage >= 1 && stage < 3 && due && game.alertUntil == 0 && !(watchUntil > 0 && Now < watchUntil + Spb * 4))
            {
                kMode = KMode.None;
                if (rnd) { StartWatch(Random.Range(3, 7) + stage, Random.value < .35f ? 1 : 2); nextWatchBeat = n + Paced(Random.Range(12, 23) - stage * 2); }
                else StartWatch(4 + stage, 2);
                game.hud.Banner("", "… IL S'APPROCHE DE LA FENÊTRE", 1.8f, "#ff6a3c", true);
            }
            if (stage == 3 && n % 8 == 0) { rattleUntil = Now + .7; game.sfx.Play("door"); }
            if (stage == 1 && n % 4 == 0) { game.sfx.Play("step", .6f); if (Random.value < .5f) signUntil = Now + Spb * 2; if (Random.value < .3f) rattleUntil = Now + .8; }
            if (stage >= 2) { if (n % 4 == 2) game.sfx.Play("breath"); if (n % 2 == 0 && !game.steps.Active) game.sfx.Play("step", .7f); if (Random.value < .25f) signUntil = Now + Spb * 1.5; }
            if (game.alertUntil > 0) game.sfx.Play("step");
            // il passe dans la pièce d'à côté : des pas qui approchent puis s'éloignent
            if (kMode == KMode.Pass)
            {
                float p = Mathf.Clamp01((float)((Now - passT0) / (8 * Spb)));
                game.sfx.Play("step", .3f + .6f * Mathf.Sin(Mathf.PI * p));
            }
        }

        // à la fenêtre, il tape contre la vitre : plus la pièce est propre, plus son rythme est piégeux
        protected override string StepPattern()
        {
            var pool = stage >= 2 || Night.Level > 0 ? new[] { "boite", "rapides", "traine" } : new[] { "lourds", "traine" };
            return pool[Random.Range(0, pool.Length)];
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
            game.hud.Banner(WatchActive(Now) ? "" : "IL T'A VU", why, 1.8f, "#ff4040", true);   // pendant la surveillance, déjà au centre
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
                killer.position = new Vector3(windowX, -.5f, t < scareUntil && scareKind == "window" ? 4.1f : 4.9f);
                killer.rotation = Quaternion.identity;
            }
            else if (m == KMode.Door || m == KMode.None) killer.gameObject.SetActive(false);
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
