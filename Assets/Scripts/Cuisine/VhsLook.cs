using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cuisine
{
    // Image de cassette VHS sur tout le jeu (pièces, poursuite) : lignes de balayage, bords et coins assombris,
    // et une bande de « tracking » qui remonte lentement. Sous l'interface, qui reste nette.
    // Rendu logiciel : une seule image transparente, dessinée dans la scène pixellisée (640 × 360, comme la vignette rouge),
    // et la bande de tracking, petite. Pas de post-traitement.
    // Créé tout seul dans chaque scène qui a une caméra principale.
    public class VhsLook : MonoBehaviour
    {
        const float LineDark = .09f;      // force des lignes de balayage
        const float EdgeDark = .30f;      // assombrissement des bords
        const float BandPeriod = 9f;      // la bande de tracking traverse l'écran en 9 s
        const int BandRows = 5;           // épaisseur de la bande, en pixels de la scène

        RawImage lines, band;
        Texture2D linesTex, bandTex;
        Color32[] bandPx;
        float nextNoise;
        int rows;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            Attach();
            SceneManager.sceneLoaded += (s, m) => Attach();
        }

        static void Attach()
        {
            var cam = Camera.main;
            if (!cam || cam.GetComponentInChildren<VhsLook>(true)) return;
            var go = new GameObject("Image VHS (scène)", typeof(Canvas));   // calque Default : vu par la caméra, à sa résolution
            go.transform.SetParent(cam.transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + .03f;   // devant tout le décor, derrière la vignette rouge
            canvas.sortingOrder = 999;
            go.AddComponent<VhsLook>();
        }

        void Awake()
        {
            rows = Mathf.Max(90, Screen.height / Mathf.Max(1, PixelLook.Factor));
            // lignes et bords dans une même texture : une ligne sombre toutes les 3 lignes de la scène,
            // bords gauche et droit, haut et bas, qui s'assombrissent comme un vieil écran
            const int W = 96;
            linesTex = new Texture2D(W, rows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Lignes VHS" };
            var px = new Color32[W * rows];
            for (int y = 0; y < rows; y++)
            {
                float v = (y + .5f) / rows, ey = Mathf.Clamp01(1 - Mathf.Min(v, 1 - v) / .12f);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, ex = Mathf.Clamp01(1 - Mathf.Min(u, 1 - u) / .10f);
                    float edge = Mathf.Max(ex * ex, ey * ey) + ex * ey * .5f;
                    float a = (y % 3 == 0 ? LineDark : 0) + EdgeDark * Mathf.Clamp01(edge);
                    px[y * W + x] = new Color32(0, 0, 0, (byte)(255 * Mathf.Clamp01(a)));
                }
            }
            linesTex.SetPixels32(px); linesTex.Apply(false, true);
            lines = Img("Lignes et bords", linesTex);

            bandTex = new Texture2D(64, BandRows, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Tracking VHS" };
            bandPx = new Color32[64 * BandRows];
            band = Img("Bande de tracking", bandTex);
            var r = band.rectTransform; r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 0); r.pivot = new Vector2(.5f, .5f);
        }

        RawImage Img(string name, Texture tex)
        {
            var r = new GameObject(name).AddComponent<RawImage>();
            r.transform.SetParent(transform, false);
            r.raycastTarget = false; r.texture = tex;
            var rt = r.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return r;
        }

        void Update()
        {
            // la bande remonte de bas en haut, un peu de travers de temps en temps
            var canvasRt = (RectTransform)transform;
            float h = canvasRt.rect.height, t = Time.unscaledTime;
            float p = (t % BandPeriod) / BandPeriod;
            var r = band.rectTransform;
            r.sizeDelta = new Vector2(0, h * BandRows / rows);
            r.anchoredPosition = new Vector2(Mathf.Sin(t * 13) * h * .004f, h * (p * 1.2f - .1f));
            if (t >= nextNoise)
            {
                nextNoise = t + .07f;
                for (int i = 0; i < bandPx.Length; i++)
                {
                    byte v = (byte)Random.Range(120, 256);
                    bandPx[i] = new Color32(v, v, v, (byte)(Random.value < .55f ? Random.Range(5, 30) : 0));
                }
                bandTex.SetPixels32(bandPx); bandTex.Apply(false);
                band.uvRect = new Rect(Random.value, 0, 1, 1);
            }
        }

        void OnDestroy()
        {
            if (linesTex) Destroy(linesTex);
            if (bandTex) Destroy(bandTex);
        }
    }
}
