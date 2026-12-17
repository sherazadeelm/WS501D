using UnityEngine;

namespace Cuisine
{
    // Le tueur est une grande image peinte (d'après le dessin de Thaïs) posée sur un plan qui se tourne toujours
    // vers la caméra. Ce script lui donne de la vie : il se balance quand il marche, oscille à l'arrêt,
    // et de temps en temps il « saute » d'une image comme une vieille pellicule abîmée.
    public class KillerRig : MonoBehaviour
    {
        [Tooltip("Le plan qui porte l'image peinte (enfant du tueur)")]
        public Transform sprite;
        public Renderer spriteRenderer;
        [Tooltip("Les deux points lumineux des yeux (additif)")]
        public Renderer eyeGlow;
        public Color eyeColor = new Color(1f, .3f, .38f);
        [Range(0, 2)] public float eyeIntensity = 1;
        [Tooltip("Teinte de l'image : plus sombre = il se fond dans le noir")]
        public Color tint = new Color(.95f, .93f, .92f);
        [Tooltip("Images du cycle de marche dans la planche (côte à côte)")]
        public int frames = 4;
        [Tooltip("Longueur d'un cycle complet (deux pas), en mètres")]
        public float stride = 2.6f;
        [Tooltip("Petits sursauts d'image (0 = jamais)")]
        public float jitter = 1;

        [Tooltip("Course : la planche contient tout le mouvement (le corps ne rebondit plus par le code) et sa dernière image, en plus, sert à l'arrêt")]
        public bool runSheet;

        Vector3 last, baseLocal;
        Quaternion baseRot;
        float phase, amt, glitchUntil, nextGlitch;
        Vector3 glitchOff;
        MaterialPropertyBlock mpb;

        void Awake()
        {
            if (sprite) baseLocal = sprite.localPosition;
            mpb = new MaterialPropertyBlock();
        }

        void OnEnable() { last = transform.position; nextGlitch = Time.time + Random.Range(1f, 3f); }

        void LateUpdate()
        {
            if (!sprite) return;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            Vector3 d = transform.position - last; d.y = 0; last = transform.position;
            float dist = d.magnitude, sp = dist / dt;
            if (sp > 40) { sp = 0; dist = 0; }                // il vient d'apparaître ailleurs
            amt = Mathf.MoveTowards(amt, Mathf.Clamp01(sp / 1.2f), dt * 4);
            phase += dist / stride * Mathf.PI * 2;
            float s = Mathf.Sin(phase), tt = Time.time;

            // de temps en temps, l'image saute (décalage et penchée d'un coup, quelques images)
            if (jitter > 0 && tt > nextGlitch)
            {
                glitchUntil = tt + Random.Range(.04f, .12f);
                glitchOff = new Vector3(Random.Range(-.12f, .12f), Random.Range(-.05f, .05f), 0) * jitter;
                nextGlitch = tt + Random.Range(.6f, 3.5f) / jitter;
            }
            bool glitch = tt < glitchUntil;

            // marche image par image (comme une animation en volume) : jambe gauche levée, passage, jambe droite levée…
            // le corps monte sur la jambe d'appui et penche à peine ; à l'arrêt, il reste presque immobile
            int fr = amt > .15f ? Mathf.FloorToInt(Mathf.Repeat(phase / (Mathf.PI * 2), 1) * frames) % frames : 0;
            if (runSheet && amt <= .15f) fr = frames;      // debout, il attend
            float side = runSheet ? 0 : fr == 1 ? 1 : fr == 3 ? -1 : 0;
            float sway = side * 1.6f * amt + Mathf.Sin(tt * .45f) * .8f * (1 - amt);
            float bob = (side != 0 ? .07f : 0) * amt + Mathf.Sin(tt * .9f) * .012f;
            sprite.localPosition = baseLocal + new Vector3(0, bob, 0);
            if (glitch) sprite.position += sprite.right * glitchOff.x + Vector3.up * glitchOff.y;

            // face à la caméra (autour de l'axe vertical seulement)
            var cam = Camera.main;
            if (cam)
            {
                Vector3 to = sprite.position - cam.transform.position; to.y = 0;
                if (to.sqrMagnitude > 1e-4f)
                    sprite.rotation = Quaternion.LookRotation(to.normalized, Vector3.up) * Quaternion.Euler(0, 0, sway + (glitch ? glitchOff.x * 30 : 0));
            }

            if (spriteRenderer)
            {
                spriteRenderer.GetPropertyBlock(mpb);
                float fl = glitch ? .65f : 1;
                mpb.SetColor("_BaseColor", new Color(tint.r * fl, tint.g * fl, tint.b * fl, 1));
                float fw = 1f / Mathf.Max(1, runSheet ? frames + 1 : frames);
                mpb.SetVector("_BaseMap_ST", new Vector4(fw, 1, fr * fw, 0));
                spriteRenderer.SetPropertyBlock(mpb);
            }
            if (eyeGlow)
            {
                // les yeux respirent doucement, vacillent parfois, s'allument fort quand l'image saute
                float e = eyeIntensity * (.75f + .25f * Mathf.Sin(tt * 2.1f)) * (Random.value < .03f ? .3f : 1) * (glitch ? 1.8f : 1);
                eyeGlow.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", new Color(eyeColor.r * e, eyeColor.g * e, eyeColor.b * e, 1));
                eyeGlow.SetPropertyBlock(mpb);
            }
        }
    }
}
