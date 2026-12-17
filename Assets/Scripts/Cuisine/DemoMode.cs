using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // Mode démo de l'écran d'attente (première pièce, première nuit) : si personne n'appuie pendant quelques secondes,
    // le jeu se joue tout seul. Le savon va boire dans une flaque, puis frotte les taches pile sur les gouttes, et reste
    // immobile quand le tueur passe. Des légendes expliquent ce qu'il fait. Le moindre bouton relance la pièce :
    // la vraie partie démarre aussitôt. La démo ne compte pas comme quelqu'un qui joue : le retour au menu
    // après 60 s sans action (ArcadeExit) s'applique toujours.
    public class DemoMode : MonoBehaviour
    {
        // démo en cours (lu par CuisineGame pour frotter tout seul, par SavonController pour se déplacer tout seul)
        public static bool Active;
        // direction du savon pendant la démo (-1, 0, 1)
        public static float Move;
        // on vient de quitter la démo par un appui : la pièce rechargée démarre sans redemander de bouton
        public static bool StartNow;

        [Tooltip("Secondes sur l'écran d'attente avant que la démo commence")]
        public float delay = 15f;
        [Tooltip("Durée de la démo avant de revenir à l'écran titre")]
        public float length = 20f;

        CuisineGame game;
        InputActionMap map;
        // temps passé sur l'écran d'attente, compté image par image : au lancement, Time.unscaledTime fait un saut
        // de plusieurs secondes (chargement), ce qui lançait la démo presque tout de suite
        float waited, played;
        bool leaving;   // retour au titre en cours (fondu)
        TextMeshProUGUI cta, caption, board;
        UnityEngine.UI.Image boardBack;

        public void Init(CuisineGame g, InputActionMap m)
        {
            game = g; map = m;
            waited = 0;
            Active = false; Move = 0;
            var root = (RectTransform)g.hud.transform;
            cta = MakeText("DemoAppel", root, g.hud.font, 54, new Vector2(0, -60), new Vector2(1600, 70));
            caption = MakeText("DemoLegende", root, g.hud.font, 40, new Vector2(0, -135), new Vector2(1600, 60));
            TitleFont.Use(cta);
            cta.color = CuisineArt.Hex("#f1eeea");
            caption.color = CuisineArt.Hex("#f1eeea");
            cta.text = caption.text = "";
            // tableau des rangs de l'écran d'attente : meilleur rang du jour et record de la borne
            // un fond sombre derrière, pour le lire sur le décor (une seule image, sans transparence plein écran)
            var panel = new GameObject("RangsFond", typeof(RectTransform)).AddComponent<UnityEngine.UI.Image>();
            var pr = panel.rectTransform; pr.SetParent(root, false);
            pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(.5f, 1);
            pr.anchoredPosition = new Vector2(0, -620); pr.sizeDelta = new Vector2(900, 190);
            panel.color = new Color(0, 0, 0, .62f); panel.raycastTarget = false;
            boardBack = panel;
            board = MakeText("RangsAttente", root, g.hud.font, 44, new Vector2(0, -636), new Vector2(1600, 160));
            board.color = CuisineArt.Hex("#e8e2d6");
            board.lineSpacing = 12;
            board.text = "<color=#f1eeea>MEILLEURS RANGS · " + DailyNight.Label + "</color>\n" + RoomRank.Line(true)
                       + "\n<size=80%><color=#cfc6b8>RECORD DE LA BORNE   " + RoomRank.Line(false) + "</color></size>";
        }

        // l'écran d'attente demande-t-il de lancer la démo ?
        public bool ShouldStart => !Active && waited >= delay;

        // un appui ou un coup de stick sur l'écran d'attente : le compte repart de zéro
        public void Touched() => waited = 0;

        public void OnStarted() { Active = true; Debug.Log("[Démo] la démo commence"); }

        void Update()
        {
            if (game == null) return;
            // un appui pendant le fondu de retour au titre compte aussi : on arrive à l'histoire
            if (leaving) { if (StartGate.AnyPressed(map)) StartNow = true; return; }
            if (!Active)
            {
                cta.text = caption.text = "";
                board.enabled = boardBack.enabled = game.phase == CuisineGame.Phase.Wait;
                if (game.phase == CuisineGame.Phase.Wait) waited += Mathf.Min(Time.unscaledDeltaTime, .1f);
                return;
            }

            // n'importe quel bouton ou un coup de stick : on joue pour de vrai
            if (StartGate.AnyPressed(map)) { Exit(); return; }
            played += Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (played >= length && !SceneFader.Busy) { BackToTitle(); return; }

            board.enabled = boardBack.enabled = false;
            bool blink = Mathf.FloorToInt(Time.unscaledTime / .6f) % 2 == 0;
            cta.text = "DÉMO   " + Pad.Scrub;   // le bouton à presser pour jouer
            cta.alpha = blink ? 1 : .35f;
            Pilot();
        }

        // le savon se conduit tout seul : eau d'abord, puis la tache la plus proche au sol
        void Pilot()
        {
            var g = game; var s = g.soap; double t = g.clock.Now;
            Move = 0;
            if (g.phase != CuisineGame.Phase.Play) { caption.text = ""; return; }
            // un seul message à la fois : la légende se tait quand le jeu affiche le sien (NE BOUGE PLUS, un bandeau…)
            if (g.director.WatchActive(t) || g.hud.MessageShowing) { caption.text = ""; return; }

            float targetX; string text;
            var pud = g.NearestWater();
            bool thirsty = g.water < 40 || (g.onWater && g.water < 95);
            var stain = g.stains.Where(x => !x.done && !x.final && x.Y < .2f && !(x.final && g.FinalLocked))
                                .OrderBy(x => Mathf.Abs(x.X - s.X)).FirstOrDefault();
            if (thirsty && pud != null) { targetX = pud.X; text = "1 · IL BOIT"; }
            else if (stain != null) { targetX = stain.X; text = g.echo.Active ? "2 · IL FROTTE SUR LES GOUTTES" : "2 · UNE TACHE"; }
            else { caption.text = ""; return; }

            float dx = targetX - s.X;
            if (Mathf.Abs(dx) > .25f) Move = Mathf.Sign(dx) * .9f;   // marche (pas de course : elle fait du bruit)
            caption.text = text;
        }

        // personne n'a appuyé : on remontre l'écran titre, en boucle, jusqu'au retour au menu de la borne (60 s sans action)
        void BackToTitle()
        {
            leaving = true; Active = false; Move = 0;
            cta.text = caption.text = "";
            ArcadeExit.KeepIdle = true;   // recharger la pièce n'est pas une action de joueur
            Debug.Log("[Démo] retour au titre");
            game.sfx.StopMusic();
            CuisineGame.CarryScore = 0;
            SceneFader.Load(SceneManager.GetActiveScene().name);
        }

        void Exit()
        {
            Active = false; Move = 0; StartNow = true;
            AudioClock.Silent = false;   // l'appui a pu libérer le son : la vraie partie réessaie de le prendre
            Debug.Log("[Démo] un joueur appuie : la partie commence");
            game.sfx.StopMusic();
            CuisineGame.CarryScore = 0;
            SceneFader.Load(SceneManager.GetActiveScene().name);
        }

        void OnDestroy() { Active = false; Move = 0; }

        static TextMeshProUGUI MakeText(string name, RectTransform parent, TMP_FontAsset font, float size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 1);
            r.anchoredPosition = pos; r.sizeDelta = box;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font; t.fontSize = size; t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false;
            t.characterSpacing = 0;
            return t;
        }
    }
}
