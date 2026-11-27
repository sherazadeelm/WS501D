using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // La mise en scène de la cuisine : radio, tueur derrière la fenêtre, porte du fond, ampoules qui clignotent.
    // La tension monte avec la propreté de la pièce (étapes 1 à 3, comme dans le proto).
    public class KitchenDirector : MonoBehaviour
    {
        public enum KMode { None, Pass, Window, Door, Burst }

        public CuisineGame game;
        public Transform killer;
        public Transform killerHead;
        public Transform endDoor;
        public SidePlatform endDoorPlat;
        [Tooltip("Ampoule du salon (émissive) : orange, puis rouge quand il approche")]
        public Bulb salonBulb;
        [Tooltip("La seule lumière temps réel de la scène")]
        public Light soapLight;
        public Bulb[] bulbs;
        [Tooltip("Position X du centre de la fenêtre")]
        public float windowX = 38.5f;
        public int radioBeat = 20;

        [HideInInspector] public int stage;
        [HideInInspector] public KMode kMode;
        double passT0, scareUntil, rattleUntil, signUntil;
        string scareKind = "";
        float doorBaseX;
        readonly HashSet<string> fired = new HashSet<string>();

        bool Once(string k) => fired.Add(k);
        double Now => game.clock.Now;
        double Spb => game.Spb;

        void Start()
        {
            doorBaseX = endDoor.position.x;
            killer.gameObject.SetActive(false);
        }

        public void OnBeat(int n)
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
                if (st == 1) { game.hud.Banner("", "… quelque chose bouge dans la pièce d'à côté. Regarde par la fenêtre …", 3f); kMode = KMode.Pass; passT0 = Now; game.sfx.Play("step"); }
                if (st == 2) { game.hud.Banner("IL TE REGARDE", "Il est derrière la fenêtre", 2.6f, "#ff4040"); kMode = KMode.Window; Scare("window"); }
                if (st == 3)
                {
                    game.hud.Banner("TOUT EST PROPRE… OU PRESQUE", "Une dernière flaque, tout au fond, devant la porte. Il est juste derrière. Nettoie-la… et cours.", 3.8f, "#ff4040");
                    kMode = KMode.Door; rattleUntil = Now + 1.5; game.sfx.Play("door"); game.hud.Flash(.25f, "#ff0010");
                    var fin = game.stains.FirstOrDefault(s => s.final);
                    if (fin) fin.SetRingColor(CuisineArt.Hex("#ff3030", .6f));
                }
            }
            if (stage == 1 && kMode == KMode.None && n % 12 == 6) { kMode = KMode.Pass; passT0 = Now; }
            if (stage == 3 && n % 8 == 0) { rattleUntil = Now + .7; game.sfx.Play("door"); }
            if (stage == 1 && n % 4 == 0) { game.sfx.Play("step", .6f); if (Random.value < .5f) signUntil = Now + Spb * 2; if (Random.value < .3f) rattleUntil = Now + .8; }
            if (stage >= 2) { if (n % 4 == 2) game.sfx.Play("breath"); if (n % 2 == 0) game.sfx.Play("step", .7f); if (Random.value < .25f) signUntil = Now + Spb * 1.5; }
            if (game.alertUntil > 0) game.sfx.Play("step");
        }

        void Scare(string kind)
        {
            scareKind = kind; scareUntil = Now + (kind == "window" ? .9 : .45);
            game.sfx.Play("sting"); game.hud.Flash(.35f, "#ffffff");
            game.shake = Mathf.Max(game.shake, .4f); game.fovKick = -8;
        }

        // le tueur enfonce la porte du fond
        public void BustDoor(float soapX)
        {
            endDoor.gameObject.SetActive(false);
            endDoorPlat.on = false;
            kMode = KMode.Burst;
            killer.gameObject.SetActive(true);
            killer.position = new Vector3(Mathf.Min(soapX + 5, doorBaseX), 0, 0);
            killer.rotation = Quaternion.Euler(0, 90, 0);
        }

        // il surgit juste devant le savon
        public void Lunge(float soapX)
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
            // où se trouve le tueur
            var m = game.alertUntil > 0 ? KMode.Burst : kMode;
            if (m == KMode.Pass)
            {
                float p = (float)((t - passT0) / (8 * Spb));
                if (p > 1) { kMode = KMode.None; killer.gameObject.SetActive(false); }
                else { killer.gameObject.SetActive(true); killer.position = new Vector3(windowX - 4 + 8 * p, -.4f, 6.4f); killer.rotation = Quaternion.Euler(0, -90, 0); }
            }
            else if (m == KMode.Window)
            {
                killer.gameObject.SetActive(true);
                killer.position = new Vector3(windowX, -.5f, t < scareUntil && scareKind == "window" ? 4.1f : 4.9f);
                killer.rotation = Quaternion.identity;
            }
            else if (m == KMode.Door || m == KMode.None) killer.gameObject.SetActive(false);
            if (killerHead) killerHead.localPosition = new Vector3(0, 3.5f + Mathf.Sin(ts * 2.5f) * .03f, -.12f);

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

        public void SoapLight(float li, float x, float y)
        {
            if (Now < signUntil) li *= Random.value < .15f ? .1f : (.6f + Random.value * .4f);
            soapLight.intensity = li * 2.4f;
            soapLight.transform.position = new Vector3(x, 3.4f + y, -.8f);
        }
    }
}
