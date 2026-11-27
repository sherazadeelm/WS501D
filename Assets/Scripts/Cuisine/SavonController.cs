using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cuisine
{
    // Le savon en vue de côté : marcher, courir, sauter, se baisser, glisser.
    // Physique maison reprise du proto (intervalles en X, gravité 22 m/s²), pas de Rigidbody.
    public class SavonController : MonoBehaviour
    {
        [Header("Mouvement (valeurs du proto)")]
        public float walkSpeed = 3.4f;
        public float runSpeed = 6.2f;
        public float crouchSpeed = 1.6f;
        public float runDelay = .5f;
        public float jumpSpeed = 7.6f;
        public float gravity = 22f;
        public float slideSpeed = 8f;
        public float slideDuration = .5f;
        public float xMin = .2f, xMax = 57f;

        [Header("Visuel")]
        public Transform body;
        public Renderer bodyRenderer;
        public Renderer shine;
        public Transform[] spots;
        public Transform[] cracks;
        public Renderer beatRing;
        public Renderer bubble;
        public Light soapLight;
        [Tooltip("Ombre ronde sous le savon : le sol est peint, elle le pose dessus")]
        public Transform shadowBlob;

        // état lu par le jeu
        public float X, Y, Vx, Vy;
        public float V => Mathf.Abs(Vx);
        public int Face = 1;
        public bool Grounded = true, Crouch, Hidden;
        public float Size = 1;
        public double SlideUntil, WetUntil;
        public float Gulp;
        public float GroundY;

        InputAction move, jump, crouch;
        float holdUp, curSlideSpeed;
        List<SidePlatform> plats;
        List<SideCeiling> ceils;
        List<HideZone> hides;
        Material bodyMat, shineMat, ringMat;
        Color baseColor = CuisineArt.Hex("#f29ab4");
        float baseRough = .35f, dryK;
        static readonly Color DryC = CuisineArt.Hex("#a89488");

        public void Init(InputActionAsset controls)
        {
            var map = controls.FindActionMap("Cuisine", true);
            move = map.FindAction("Move", true);
            jump = map.FindAction("Jump", true);
            crouch = map.FindAction("Crouch", true);
            plats = FindObjectsByType<SidePlatform>(FindObjectsSortMode.None).ToList();
            ceils = FindObjectsByType<SideCeiling>(FindObjectsSortMode.None).ToList();
            hides = FindObjectsByType<HideZone>(FindObjectsSortMode.None).ToList();
            plats.ForEach(p => p.Sync()); ceils.ForEach(c => c.Sync()); hides.ForEach(h => h.Sync());
            bodyMat = bodyRenderer.material;
            shineMat = shine.material;
            ringMat = beatRing.material;
            X = transform.position.x; Y = 0;
            bubble.gameObject.SetActive(false);
        }

        public bool Sliding(double t) => t < SlideUntil;

        // une image de jeu : entrées puis physique
        public void Tick(float dt, double t, CuisineGame g)
        {
            bool sliding = Sliding(t);
            float ax = move.ReadValue<float>();
            int dirIn = ax > .5f ? 1 : ax < -.5f ? -1 : 0;

            if (jump.WasPressedThisFrame()) Jump(t, g);
            if (crouch.WasPressedThisFrame() && V > 3.5f) Slide(t, g);
            sliding = Sliding(t);

            if (dirIn != 0 && !sliding) Face = dirIn;
            Crouch = crouch.IsPressed() && !sliding;
            float target = 0;
            if (sliding) target = Face * curSlideSpeed;
            else if (dirIn != 0) { holdUp += dt; target = dirIn * (Crouch ? crouchSpeed : holdUp > runDelay ? runSpeed : walkSpeed); }
            else holdUp = 0;
            Vx += (target - Vx) * Mathf.Min(1, dt * (sliding ? 2.5f : 9f));
            SidePhysics(dt, sliding);
            Hidden = Crouch && Y < .1f && hides.Any(h => X > h.x1 && X < h.x2);
        }

        void Jump(double t, CuisineGame g)
        {
            if (!Grounded || t < SlideUntil) return;
            Vy = jumpSpeed; Grounded = false;
            g.sfx.Play("jump");
        }

        void Slide(double t, CuisineGame g)
        {
            if (t < SlideUntil) return;
            if (Size <= .61f) { g.hud.Pop("TROP USÉ POUR GLISSER", "#c9b08f"); return; }
            bool wet = t < WetUntil;
            float dur = slideDuration, sp = slideSpeed;
            if (wet) { dur *= 1.4f; sp *= 1.25f; }
            Size = Mathf.Max(.6f, Size - .04f);
            g.water = Mathf.Max(0, g.water - 10);
            WetUntil = 0;
            g.hud.Pop((wet ? "GLISSADE MOUILLÉE" : "GLISSADE") + " · - VOLUME · - EAU", "#bfe6ff");
            SlideUntil = t + dur; curSlideSpeed = sp; Vx = Face * sp;
            g.sfx.Play("slide");
        }

        void SidePhysics(float dt, bool sliding)
        {
            float R = .62f * Size, H0 = .72f * Size;
            bool under = ceils.Any(c => X + R * .5f > c.x1 && X - R * .5f < c.x2 && Y < c.bottom && Y + H0 > c.bottom);
            if (under && !sliding) Crouch = true;
            float h = (sliding ? .36f : Crouch ? .42f : .72f) * Size;
            float nx = X + Vx * dt;
            void Block(float x1, float x2)
            {
                if (X + R <= x1 + .02f && nx + R > x1) { nx = x1 - R; Vx = 0; }
                else if (X - R >= x2 - .02f && nx - R < x2) { nx = x2 + R; Vx = 0; }
            }
            foreach (var p in plats) if (p.on && Y < p.top - .06f && Y + h > p.y0) Block(p.x1, p.x2);
            foreach (var c in ceils) if (Y + h > c.bottom && Y < c.bottom) Block(c.x1, c.x2);
            X = Mathf.Clamp(nx, xMin, xMax);
            Vy -= gravity * dt;
            float ny = Y + Vy * dt, ground = 0;
            foreach (var p in plats) if (p.on && X + R * .45f > p.x1 && X - R * .45f < p.x2 && Y >= p.top - .08f) ground = Mathf.Max(ground, p.top);
            if (Vy > 0) foreach (var c in ceils) if (X + R * .5f > c.x1 && X - R * .5f < c.x2 && Y + h <= c.bottom + .02f && ny + h > c.bottom) { ny = c.bottom - h; Vy = 0; }
            GroundY = ground;
            if (ny <= ground) { ny = ground; Vy = 0; Grounded = true; } else Grounded = false;
            Y = ny;
        }

        // couleur selon la saleté : rose → beige → vert moisi ; taches de moisi au-delà de 35 %
        public void SetDirt(float p)
        {
            var mid = CuisineArt.Hex("#c4a08c"); var end = CuisineArt.Hex("#7d8758");
            baseColor = p < .5f ? Color.Lerp(CuisineArt.Hex("#f29ab4"), mid, p / .5f) : Color.Lerp(mid, end, (p - .5f) / .5f);
            baseRough = .35f + p * .5f;
            if (bodyMat != null) bodyMat.SetColor("_EmissionColor", p > .5f ? CuisineArt.Hex("#080c03") : CuisineArt.Hex("#2a0812"));
            int n = Mathf.FloorToInt(Mathf.Max(0, p - .35f) / .65f * spots.Length);
            for (int i = 0; i < spots.Length; i++) spots[i].gameObject.SetActive(i < n);
        }

        // rendu : petit rebond sur le temps, écrasement quand on se baisse ou glisse, gonfle quand il est mouillé
        public void Visual(double t, float dt, float phase01, CuisineGame g)
        {
            bool sl = Sliding(t), cr = Crouch && !sl;
            float bob = .05f * Mathf.Max(0, 1 - phase01 * 3);
            transform.position = new Vector3(X, Y + bob, 0);
            float wv = g.water / 100f, dryNow = g.water < 8 ? 1 : 0;
            dryK += (dryNow - dryK) * Mathf.Min(1, dt * 4);
            Gulp = Mathf.Max(0, Gulp - dt * 2.2f);
            float swell = .84f + .16f * Mathf.Min(1, wv * 1.5f), g2 = Mathf.Sin(Gulp * Mathf.PI) * .22f;
            float sx = (sl ? 1.2f : cr ? 1.1f : 1) * Size * swell * (1 + g2 * .5f);
            float sy = (sl ? .5f : cr ? .58f : 1) * Size * swell * (1 + g2);
            float sz = Size * swell;
            transform.localScale = new Vector3(sx, sy, sz);
            transform.rotation = Quaternion.Euler(0, Face > 0 ? 0 : 180, -Vx * 1.2f * Face);

            bodyMat.SetColor("_BaseColor", Color.Lerp(baseColor, DryC, dryK * .75f));
            bodyMat.SetFloat("_Smoothness", 1 - Mathf.Min(1, baseRough + dryK * .5f - wv * .15f));
            var sc = shineMat.GetColor("_BaseColor");
            sc.a = Mathf.Max(0, .12f + .38f * Mathf.Min(1, wv * 1.6f) - .12f * dryK + Gulp * .4f);
            shineMat.SetColor("_BaseColor", sc);
            foreach (var c in cracks) c.gameObject.SetActive(dryK > .5f);

            // anneau du rythme : il rétrécit jusqu'au temps
            beatRing.transform.position = new Vector3(X, Y + .05f, 0);
            float rk = (1 + (1 - phase01)) * 2f;
            beatRing.transform.localScale = new Vector3(rk, rk, 1);
            beatRing.transform.rotation = Quaternion.Euler(90, 0, 0);
            var rc = ringMat.GetColor("_BaseColor"); rc.a = .25f + .6f * phase01; ringMat.SetColor("_BaseColor", rc);

            if (shadowBlob)
            {
                float k = Mathf.Clamp01(1 - (Y - GroundY) / 3f);
                shadowBlob.position = new Vector3(X, GroundY + .012f, 0);
                shadowBlob.localScale = new Vector3(1.5f * k * Size, 1.1f * k * Size, 1);
            }

            // l'anneau, la bulle et la lumière ne sont pas enfants du savon : ils ne s'écrasent pas avec lui
            bubble.gameObject.SetActive(t < g.bubbleUntil);
            bubble.transform.position = new Vector3(X, .4f + Y, 0);
        }
    }
}
