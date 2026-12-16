using UnityEngine;

namespace Cuisine
{
    // Réglages partagés pour tourner la bande-annonce (sans effet dans le jeu normal).
    public static class TrailerFlags
    {
        // pilote automatique : frotte pile sur les notes ; dans la poursuite, esquive aussi tout seul
        public static bool Auto;
        // image propre : toute l'interface (textes, scores, combos, barres) est cachée
        public static bool NoHud;
    }

#if UNITY_EDITOR
    // Tournage de la bande-annonce, dans l'éditeur seulement (rien de tout ça n'est dans la build) :
    //   F9  : démarre / arrête l'enregistrement de l'écran de jeu (30 images par seconde, en temps réel)
    //   F10 : active / coupe le pilote automatique (frappes parfaites ; esquives automatiques dans la poursuite)
    //   F8 ou H (F11 est souvent pris par macOS) : cache / montre toute l'interface (image de jeu propre, sans textes)
    // Les images vont dans le dossier « Trailer » à la racine du projet (hors Assets, ignoré par git), une prise par dossier.
    public class TrailerCapture : MonoBehaviour
    {
        static TrailerCapture inst;
        const double Fps = 30;

        bool rec;
        string dir;
        int slot;
        double start;
        RenderTexture rt;
        int busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst) return;
            var go = new GameObject("Tournage bande-annonce (F9 / F10)");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<TrailerCapture>();
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.f9Key.wasPressedThisFrame) { if (rec) StopRec(); else StartRec(); }
            // essayer les screamers dans l'éditeur : F6 visage, F7 yeux, F5 glitch seul
            if (kb.f6Key.wasPressedThisFrame) Screamer.Play(Screamer.Kind.Face, .9f);
            if (kb.f7Key.wasPressedThisFrame) Screamer.Play(Screamer.Kind.Eyes, .75f);
            if (kb.f5Key.wasPressedThisFrame) Screamer.Play(Screamer.Kind.Glitch, .45f);
            if (kb.f10Key.wasPressedThisFrame) { TrailerFlags.Auto = !TrailerFlags.Auto; Debug.Log("[Bande-annonce] pilote automatique : " + (TrailerFlags.Auto ? "OUI" : "non")); }
            if (kb.f11Key.wasPressedThisFrame || kb.f8Key.wasPressedThisFrame || kb.hKey.wasPressedThisFrame)
            {
                TrailerFlags.NoHud = !TrailerFlags.NoHud; hudSync = 0;
                Debug.Log("[Bande-annonce] interface cachée : " + (TrailerFlags.NoHud ? "OUI" : "non"));
                // on ne rallume que ce qu'on a éteint : forcer tous les canvas allumés affichait en permanence
                // celui des screamers (éteint hors effet), soit un écran gris avec un carré blanc
                if (!TrailerFlags.NoHud) { foreach (var c in hidden) if (c) c.enabled = true; hidden.Clear(); }
            }
            // les interfaces sont reconstruites à chaque scène : on recache régulièrement
            if (TrailerFlags.NoHud && (hudSync -= Time.unscaledDeltaTime) <= 0)
            {
                hudSync = .25f;
                foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if (c.isRootCanvas && c.enabled && !c.GetComponentInParent<Screamer>()) { c.enabled = false; hidden.Add(c); }
            }
        }

        float hudSync;
        readonly System.Collections.Generic.List<Canvas> hidden = new System.Collections.Generic.List<Canvas>();

        void StartRec()
        {
            dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Trailer/prise_" + System.DateTime.Now.ToString("HHmmss")));
            System.IO.Directory.CreateDirectory(dir);
            slot = 0; start = Time.realtimeSinceStartupAsDouble; rec = true;
            Debug.Log("[Bande-annonce] enregistrement → " + dir);
            StartCoroutine(Loop());
        }

        void StopRec()
        {
            rec = false;
            Debug.Log($"[Bande-annonce] arrêt : {slot} images ({slot / Fps:0.0} s) dans {dir}");
        }

        System.Collections.IEnumerator Loop()
        {
            var eof = new WaitForEndOfFrame();
            while (rec)
            {
                yield return eof;
                double now = Time.realtimeSinceStartupAsDouble - start;
                int due = (int)(now * Fps) + 1;           // nombre d'images qu'il devrait y avoir
                if (due <= slot) continue;
                int from = slot, count = due - slot; slot = due;
                if (busy > 8) continue;                   // trop d'images en attente : on saute (l'image précédente est gardée par ffmpeg)
                int w = Screen.width, h = Screen.height;
                if (!rt || rt.width != w || rt.height != h) { if (rt) rt.Release(); rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32); }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
                busy++;
                string d = dir;
                UnityEngine.Rendering.AsyncGPUReadback.Request(rt, 0, TextureFormat.RGB24, req =>
                {
                    if (req.hasError) { busy--; return; }
                    var data = req.GetData<byte>().ToArray();
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        var jpg = ImageConversion.EncodeArrayToJPG(data, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_UNorm, (uint)w, (uint)h, 0, 88);
                        for (int i = 0; i < count; i++) System.IO.File.WriteAllBytes(System.IO.Path.Combine(d, $"f{from + i:00000}.jpg"), jpg);
                        System.Threading.Interlocked.Decrement(ref busy);
                    });
                });
            }
        }
    }
#endif
}
