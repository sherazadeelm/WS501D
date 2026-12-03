using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cuisine
{
    // Outils de mesure pour la borne (rendu sans carte graphique) :
    // - F1 (action DebugFps) affiche ou cache le compteur d'images/s, en haut au centre ;
    // - l'adresse de la page peut couper des éléments coûteux pour mesurer leur poids :
    //   index.html?coupe=calques,halo,vhs,vignette (ou coupe=tout), ?fps=1 pour afficher le compteur dès le départ,
    //   et ?dieu=1 pour que le tueur n'entende jamais (la partie ne s'arrête pas pendant une mesure).
    // Se crée tout seul au lancement : rien à placer dans la scène.
    public class PerfDebug : MonoBehaviour
    {
        public static bool CutLayers, CutHalo, CutVhs, CutVignette, God;

        InputAction toggle;
        TextMeshProUGUI label;
        GameObject panel;
        int frames;
        float windowStart, worstMs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            ReadUrl(out bool showFps);
            var go = new GameObject("PerfDebug");
            DontDestroyOnLoad(go);
            var p = go.AddComponent<PerfDebug>();
            p.startVisible = showFps;
            SceneManager.sceneLoaded += (_, __) => ApplyCuts();
            ApplyCuts();
        }

        bool startVisible;

        static void ReadUrl(out bool showFps)
        {
            showFps = false;
            string url = Application.absoluteURL;
            int q = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?');
            if (q < 0) return;
            foreach (var part in url.Substring(q + 1).Split('&', '#'))
            {
                var kv = part.Split('=');
                if (kv.Length != 2) continue;
                if (kv[0] == "fps") showFps = kv[1] == "1";
                if (kv[0] == "dieu") God = kv[1] == "1";
                if (kv[0] != "coupe") continue;
                foreach (var c in Uri.UnescapeDataString(kv[1]).Split(','))
                {
                    bool all = c == "tout";
                    if (all || c == "calques") CutLayers = true;
                    if (all || c == "halo") CutHalo = true;
                    if (all || c == "vhs") CutVhs = true;
                    if (all || c == "vignette") CutVignette = true;
                }
            }
            Debug.Log($"[Perf] coupes : calques={CutLayers} halo={CutHalo} vhs={CutVhs} vignette={CutVignette}");
        }

        static void ApplyCuts()
        {
            if (God) { var g = FindFirstObjectByType<CuisineGame>(); if (g) g.god = true; }
            if (CutLayers)
                foreach (var l in FindObjectsByType<PaintedLayer>(FindObjectsSortMode.None))
                    l.GetComponent<SpriteRenderer>().enabled = false;
            if (CutHalo)
                foreach (var b in FindObjectsByType<Bulb>(FindObjectsSortMode.None))
                    b.halo.enabled = false;
            if (CutVhs)
                foreach (var v in FindObjectsByType<VhsText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    v.red.gameObject.SetActive(false);
                    v.cyan.gameObject.SetActive(false);
                }
        }

        void Start()
        {
            var game = FindFirstObjectByType<CuisineGame>();
            var hud = FindFirstObjectByType<CuisineHud>();
            if (game) { toggle = game.controls.FindActionMap("Cuisine", true).FindAction("DebugFps", true); toggle.Enable(); }

            var canvasGo = new GameObject("CompteurFps", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            panel = new GameObject("Texte", typeof(RectTransform));
            var r = (RectTransform)panel.transform;
            r.SetParent(canvasGo.transform, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1);
            r.anchoredPosition = new Vector2(0, -20);
            r.sizeDelta = new Vector2(700, 50);
            label = panel.AddComponent<TextMeshProUGUI>();
            if (hud && hud.font) label.font = hud.font;
            label.fontSize = 36;
            label.alignment = TextAlignmentOptions.Top;
            label.color = new Color(.5f, 1f, .5f);
            label.raycastTarget = false;
            panel.SetActive(startVisible);
            windowStart = Time.unscaledTime;
        }

        void OnDestroy() => toggle?.Disable();

        void Update()
        {
            if (toggle != null && toggle.WasPressedThisFrame()) panel.SetActive(!panel.activeSelf);
            if (!panel.activeSelf) return;

            frames++;
            worstMs = Mathf.Max(worstMs, Time.unscaledDeltaTime * 1000f);
            float el = Time.unscaledTime - windowStart;
            if (el < .5f) return;
            label.SetText("{0:1} IMG/S  ·  PIRE {1:0} MS", frames / el, worstMs);
            frames = 0; worstMs = 0; windowStart = Time.unscaledTime;
        }
    }
}
