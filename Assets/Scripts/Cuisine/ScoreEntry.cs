using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Cuisine
{
    // Fin de partie sur la borne : si le score entre dans le top 10 d'Anatidae, on fait saisir un nom
    // de 3 caractères au stick (HAUT/BAS = lettre, GAUCHE/DROITE = case, FROTTER = valider, POUVOIR = revenir),
    // on l'envoie à l'API, puis on montre le classement de la borne. Construit par code, par-dessus l'écran de fin.
    // Tant qu'il est ouvert (et pendant l'image où il se ferme), le jeu ne doit pas lire « Rejouer » : voir Blocking.
    public class ScoreEntry : MonoBehaviour
    {
        static ScoreEntry open;
        static int closedFrame = -10;

        // vrai tant que l'écran est ouvert, et encore une image après (le même appui ne relance pas la partie)
        public static bool Blocking => open != null || Time.frameCount <= closedFrame + 1;

        // à appeler quand l'écran de fin est visible ; ne fait rien si le score n'est pas un record de la borne
        public static void AskIfRecord(TMP_FontAsset font, InputActionAsset controls, int score)
        {
            if (open != null || !Anatidae.IsHighscore(score)) return;
            var go = new GameObject("Saisie du record (Anatidae)");
            open = go.AddComponent<ScoreEntry>();
            open.Build(font, controls, score);
        }

        enum Step { Name, Sending, Board }
        Step step;
        int score, slot;
        readonly int[] letters = new int[3];
        InputAction move, jump, crouch, scrub, power, submit;
        float repeatAt; int repeatDir;
        int lastX;
        TMP_FontAsset font;
        TextMeshProUGUI title, scoreText, help, message, boardText;
        readonly List<TextMeshProUGUI> slots = new List<TextMeshProUGUI>();
        readonly List<Image> marks = new List<Image>();
        RectTransform namePanel;

        static readonly Color Gold = CuisineArt.Hex("#f2c94c"), Red = CuisineArt.Hex("#e3202c"), Osd = CuisineArt.Hex("#f4f1e8"), Muted = CuisineArt.Hex("#cfcab8");

        void Build(TMP_FontAsset f, InputActionAsset controls, int pts)
        {
            font = f; score = pts;
            var map = controls.FindActionMap("Cuisine", true);
            move = map.FindAction("Move", true); jump = map.FindAction("Jump", true); crouch = map.FindAction("Crouch", true);
            scrub = map.FindAction("Scrub", true); power = map.FindAction("Power", true); submit = map.FindAction("Submit", true);
            map.Enable();

            // nom proposé : le dernier saisi pendant la session, sinon « AAA »
            var prev = Anatidae.PlayerName;
            for (int i = 0; i < 3; i++)
            {
                int k = prev != null && i < prev.Length ? Anatidae.NameChars.IndexOf(char.ToUpperInvariant(prev[i])) : 0;
                letters[i] = Mathf.Max(0, k);
            }

            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            var root = (RectTransform)transform;

            var bg = Rect("Fond", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            bg.color = new Color(.01f, .015f, .03f, .96f); bg.raycastTarget = false;

            title = Text("Titre", root, new Vector2(0, 360), new Vector2(1800, 110), 92, Gold, "RECORD DE LA BORNE !");
            TitleFont.Use(title);
            scoreText = Text("Score", root, new Vector2(0, 250), new Vector2(1000, 90), 80, Osd, score.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")));

            namePanel = Rect("Nom", root, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 30), new Vector2(600, 220));
            Text("Consigne", namePanel, new Vector2(0, 120), new Vector2(1200, 50), 40, Muted, "ÉCRIS TON NOM");
            for (int i = 0; i < 3; i++)
            {
                var x = (i - 1) * 170f;
                slots.Add(Text("Lettre" + i, namePanel, new Vector2(x, 0), new Vector2(150, 170), 150, Osd, ""));
                var m = Rect("Curseur" + i, namePanel, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(x, -95), new Vector2(120, 10)).gameObject.AddComponent<Image>();
                m.raycastTarget = false; marks.Add(m);
            }
            help = Text("Aide", root, new Vector2(0, -190), new Vector2(1800, 50), 34, Muted,
                "STICK HAUT / BAS : LETTRE   ·   GAUCHE / DROITE : CASE   ·   FROTTER : VALIDER   ·   POUVOIR : RETOUR");
            message = Text("Message", root, new Vector2(0, -260), new Vector2(1600, 50), 38, Red, "");
            boardText = Text("Classement", root, new Vector2(0, -60), new Vector2(900, 560), 40, Osd, "");
            boardText.alignment = TextAlignmentOptions.Top;
            boardText.gameObject.SetActive(false);
            Refresh();
        }

        void Update()
        {
            switch (step)
            {
                case Step.Name: NameInput(); break;
                case Step.Board:
                    message.alpha = Mathf.FloorToInt(Time.unscaledTime / .6f) % 2 == 0 ? 1 : 0;
                    if (scrub.WasPressedThisFrame() || submit.WasPressedThisFrame() || power.WasPressedThisFrame()) Close();
                    break;
            }
        }

        void NameInput()
        {
            // lettre : un appui change d'un cran, le maintien fait défiler
            int dir = jump.IsPressed() ? 1 : crouch.IsPressed() ? -1 : 0;
            if (dir != 0 && (dir != repeatDir || Time.unscaledTime >= repeatAt))
            {
                repeatAt = Time.unscaledTime + (dir != repeatDir ? .4f : .09f);
                int n = Anatidae.NameChars.Length;
                letters[slot] = (letters[slot] + dir + n) % n;
                message.text = "";
                Refresh();
            }
            repeatDir = dir;

            // case : un coup de stick à gauche ou à droite (seuil franc, au-delà de la zone morte)
            float mx = move.ReadValue<float>();
            int x = mx > .5f ? 1 : mx < -.5f ? -1 : 0;
            if (x != 0 && x != lastX) { slot = Mathf.Clamp(slot + x, 0, 2); Refresh(); }
            lastX = x;

            if (power.WasPressedThisFrame() && slot > 0) { slot--; Refresh(); }
            if (scrub.WasPressedThisFrame() || submit.WasPressedThisFrame())
            {
                if (slot < 2) { slot++; Refresh(); }
                else Send();
            }
        }

        void Send()
        {
            step = Step.Sending;
            message.color = Muted; message.text = "ENVOI…";
            var name = "";
            foreach (var l in letters) name += Anatidae.NameChars[l];
            Anatidae.Submit(name, score, (ok, err) =>
            {
                if (this == null) return;
                if (!ok && err != null && err.StartsWith("NOM"))
                {
                    // nom filtré par la borne : on recommence la saisie
                    step = Step.Name; slot = 0; message.color = Red; message.text = err; Refresh();
                    return;
                }
                ShowBoard(name, ok ? null : err);
            });
        }

        void ShowBoard(string name, string err)
        {
            step = Step.Board;
            namePanel.gameObject.SetActive(false);
            help.gameObject.SetActive(false);
            scoreText.gameObject.SetActive(false);
            title.text = "CLASSEMENT DE LA BORNE";
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var sb = new System.Text.StringBuilder();
            var list = Anatidae.Highscores;
            for (int i = 0; i < Mathf.Min(Anatidae.TopCount, list.Count); i++)
            {
                bool me = list[i].name == name;
                string line = $"{i + 1,2}.  {list[i].name,-4}  {list[i].score.ToString("N0", fr),10}";
                sb.AppendLine(me ? $"<color=#f2c94c>{line}</color>" : line);
            }
            boardText.text = sb.ToString();
            boardText.gameObject.SetActive(true);
            message.color = err != null ? Red : Gold;
            message.text = err ?? "APPUIE SUR UN BOUTON";
            message.rectTransform.anchoredPosition = new Vector2(0, -400);
        }

        void Close()
        {
            open = null; closedFrame = Time.frameCount;
            Destroy(gameObject);
        }

        void OnDestroy() { if (open == this) { open = null; closedFrame = Time.frameCount; } }

        void Refresh()
        {
            for (int i = 0; i < 3; i++)
            {
                slots[i].text = Anatidae.NameChars[letters[i]].ToString();
                slots[i].color = i == slot ? Gold : Osd;
                marks[i].color = i == slot ? Gold : new Color(1, 1, 1, .25f);
            }
        }

        // ---------------- construction ----------------
        static RectTransform Rect(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = amin; r.anchorMax = amax; r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        TextMeshProUGUI Text(string name, Transform parent, Vector2 pos, Vector2 size, float fs, Color c, string text)
        {
            var r = Rect(name, parent, new Vector2(.5f, .5f), new Vector2(.5f, .5f), pos, size);
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.fontSize = fs; t.color = c; t.alignment = TextAlignmentOptions.Center; t.text = text;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; t.characterSpacing = 4;
            return t;
        }
    }
}
