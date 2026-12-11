using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cuisine
{
    // Passage d'une scène à l'autre (salle de bain → cuisine → poursuite → rejouer) :
    // l'image part au noir avec un grésillement de cassette, la scène suivante se charge, puis le noir se lève.
    // Un seul objet, gardé d'une scène à l'autre.
    public class SceneFader : MonoBehaviour
    {
        static SceneFader inst;
        Image black;
        bool busy;

        public static bool Busy => inst != null && inst.busy;

        static SceneFader Get()
        {
            if (inst) return inst;
            var go = new GameObject("Fondu entre les scènes");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<SceneFader>();
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
            var img = new GameObject("Noir").AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            var r = img.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            img.color = new Color(0, 0, 0, 0); img.raycastTarget = false;
            inst.black = img;
            return inst;
        }

        public static void Load(string scene) => Get().Go(() => SceneManager.LoadScene(scene));
        public static void Load(int index) => Get().Go(() => SceneManager.LoadScene(index));

        void Go(System.Action load)
        {
            if (busy) return;
            StartCoroutine(Run(load));
        }

        IEnumerator Run(System.Action load)
        {
            busy = true;
            // vers le noir (0,6 s), avec des sauts de luminosité comme une bande qui décroche
            for (float t = 0; t < .6f; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Clamp01(t / .6f);
                if (Random.value < .15f) a = Mathf.Min(1, a + .35f);
                black.color = new Color(0, 0, 0, a);
                yield return null;
            }
            black.color = Color.black;
            yield return null;
            load();
            yield return null; yield return null;          // laisse la nouvelle scène se construire
            yield return new WaitForSecondsRealtime(.15f);
            // le noir se lève (0,7 s)
            for (float t = 0; t < .7f; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0, 0, 0, 1 - Mathf.Clamp01(t / .7f));
                yield return null;
            }
            black.color = new Color(0, 0, 0, 0);
            busy = false;
        }
    }
}
