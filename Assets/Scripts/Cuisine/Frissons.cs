using UnityEngine;

namespace Cuisine
{
    // Bruits qui font peur, de temps en temps, pendant qu'on joue : chuchotements, grattements dans les murs,
    // coups, grognement, battements de cœur… parfois avec un petit glitch de l'image.
    public class Frissons : MonoBehaviour
    {
        public ProcSfx sfx;
        public System.Func<bool> active;
        public float firstDelay = 14, minGap = 8, maxGap = 15;
        [Range(0, 1)] public float glitchChance = .08f;
        public string[] pool = { "whisper", "scratch", "knock3", "groan", "thud", "creakLong", "boom", "heart" };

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
            sfx.Play(pool[i], Random.Range(.6f, 1f));
            if (Random.value < glitchChance) Screamer.Play(Screamer.Kind.Glitch, .3f, .5f);
        }
    }
}
