using UnityEngine;

namespace Cuisine
{
    // Bruits qui font peur, de temps en temps, pendant qu'on joue : canalisations, chuchotements, grattements dans les murs,
    // coups, grognement, battements de cœur… parfois avec un petit glitch de l'image.
    public class Frissons : MonoBehaviour
    {
        public ProcSfx sfx;
        public System.Func<bool> active;
        public float firstDelay = 14, minGap = 8, maxGap = 15;
        [Range(0, 1)] public float glitchChance = .08f;
        public string[] pool = { "whisper", "scratch", "knock3", "groan", "thud", "pipes", "boom", "heart" };

        public float spread;

        // portes qui grincent et bruits de pas, l'un puis l'autre, de temps en temps : dans les niveaux seulement, une fois que le joueur a commencé à nettoyer
        public static void House(GameObject on, ProcSfx sfx, System.Func<bool> active, bool steps = true)
        {
            var f = on.AddComponent<Frissons>();
            f.sfx = sfx; f.active = active;
            f.pool = steps ? new[] { "creakLong", "farSteps" } : new[] { "creakLong" };
            f.firstDelay = steps ? 5 : 15; f.minGap = 13; f.maxGap = 22; f.glitchChance = 0; f.spread = .7f;
        }

        float next = -1;
        int last = -1;

        void Update()
        {
            if (sfx == null || active == null || !active()) return;
            if (next < 0) next = Time.time + firstDelay;
            if (Time.time < next) return;
            next = Time.time + Random.Range(minGap, maxGap);
            int i;
            do i = Random.Range(0, pool.Length); while (i == last && pool.Length > 1);
            last = i;
            // quelque part dans la maison : d'un côté ou de l'autre
            if (spread > 0) sfx.PlayPan(pool[i], Random.Range(.7f, 1f), Random.Range(-spread, spread));
            else sfx.Play(pool[i], Random.Range(.6f, 1f));
            if (Random.value < glitchChance) Screamer.Play(Screamer.Kind.Glitch, .3f, .5f);
        }
    }
}
