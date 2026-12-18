using UnityEngine;

namespace Cuisine
{
    // Musique du menu (Resources/Audio/MusiqueMenu) : en boucle sur le titre, l'histoire et « comment jouer »,
    // puis en fondu quand la partie ou la démo commence, pour laisser la place au rythme.
    // Si le navigateur bloque le son, elle démarre toute seule au premier appui.
    public class MenuMusic : MonoBehaviour
    {
        const float Volume = .8f, FadeInTime = 1.5f, FadeOutTime = 1.2f;
        AudioSource src;
        ProcSfx sfx;
        float level;
        bool leaving;
        public float Duck = 1;   // baissée pendant que la voix de l'histoire parle

        public static MenuMusic Create(ProcSfx sfx)
        {
            var clip = Resources.Load<AudioClip>("Audio/MusiqueMenu");
            if (!clip) return null;
            var m = new GameObject("Musique du menu").AddComponent<MenuMusic>();
            m.sfx = sfx;
            m.src = m.gameObject.AddComponent<AudioSource>();
            m.src.playOnAwake = false; m.src.clip = clip; m.src.loop = true; m.src.volume = 0;
            m.src.Play();
            return m;
        }

        public void FadeOut() => leaving = true;

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            level = Mathf.MoveTowards(level, leaving ? 0 : 1, dt / (leaving ? FadeOutTime : FadeInTime));
            src.volume = level * Volume * Duck * (sfx ? sfx.masterVolume * sfx.musicVolume : 1);
            if (leaving && level <= 0) Destroy(gameObject);
        }

        // rend la mémoire du morceau pendant la partie
        void OnDestroy()
        {
            if (src && src.clip) { src.Stop(); src.clip.UnloadAudioData(); }
        }
    }
}
