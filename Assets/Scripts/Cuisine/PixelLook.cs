using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Cuisine
{
    // Décors pixellisés : la scène est rendue en basse résolution (1/Factor de l'écran : 640×360 au facteur 3)
    // puis agrandie sans lissage (filtre « Point » d'URP). L'interface (canvas Screen Space Overlay) reste nette en 1080p.
    // En rendu logiciel, c'est aussi plus rapide : 9 fois moins de pixels à calculer qu'en 1080p au facteur 3.
    // Réglage permanent : Render Scale et Upscaling Filter des assets Assets/Settings/*_RPAsset (posés par KitchenBuilder).
    // Sur la borne, l'adresse peut changer le facteur pour comparer : index.html?pixel=1 (net), 2, 3, 4.
    public static class PixelLook
    {
        public const int DefaultFactor = 3;

        // facteur en cours (1 = pas de pixellisation)
        public static int Factor { get; private set; } = 1;
        // la caméra de côté se cale sur la grille des pixels (les décors ne « grouillent » pas quand elle glisse)
        public static bool SnapCamera = true;

        static UniversalRenderPipelineAsset Asset => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var a = Asset;
            if (a == null) return;
            int f = ReadUrl();
            // dans l'éditeur, on ne touche pas à l'asset (la modification resterait enregistrée après le mode Play)
            if (f > 0 && !Application.isEditor) Apply(a, f);
            Factor = Mathf.Max(1, Mathf.RoundToInt(1f / a.renderScale));
            Debug.Log($"[Pixel] facteur {Factor} (render scale {a.renderScale:0.###}, filtre {a.upscalingFilter})");
        }

        public static void Apply(UniversalRenderPipelineAsset a, int factor)
        {
            factor = Mathf.Clamp(factor, 1, 6);
            a.renderScale = 1f / factor;
            a.upscalingFilter = factor > 1 ? UpscalingFilterSelection.Point : UpscalingFilterSelection.Linear;
            Factor = factor;
        }

        static int ReadUrl()
        {
            string url = Application.absoluteURL;
            int q = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?');
            if (q < 0) return 0;
            foreach (var part in url.Substring(q + 1).Split('&', '#'))
            {
                var kv = part.Split('=');
                if (kv.Length == 2 && kv[0] == "pixel" && int.TryParse(kv[1], out int f)) return f;
            }
            return 0;
        }

        // taille d'un pixel de rendu, en mètres, à « distance » de la caméra (caméra en perspective)
        public static float WorldPixel(Camera cam, float distance)
        {
            if (Factor <= 1 || cam == null) return 0;
            float h = Mathf.Max(1, cam.pixelHeight / (float)Factor);
            return 2 * distance * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / h;
        }

        public static float Snap(float v, float unit) => unit > 0 ? Mathf.Round(v / unit) * unit : v;
    }
}
