using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // Contraintes de la borne : le bouton blanc (action Quit) ramène au menu, et après 60 s sans aucune action
    // le jeu y retourne tout seul. En WebGL, la page est redirigée vers l'adresse du menu (localhost:3000).
    // Dans l'éditeur, la scène est simplement relancée.
    public class ArcadeExit : MonoBehaviour
    {
        public InputActionAsset controls;
        public string menuUrl = "http://localhost:3000";
        [Tooltip("Secondes sans action avant le retour automatique au menu")]
        public float idleSeconds = 60f;

        InputAction quit, move;
        float lastInput;
        bool leaving;
        System.IDisposable anyButton;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ArcadeGoTo(string url);
#endif

        void Start()
        {
            var map = controls.FindActionMap("Cuisine", true);
            quit = map.FindAction("Quit", true);
            move = map.FindAction("Move", true);
            map.Enable();
            lastInput = Time.unscaledTime;
            // n'importe quel bouton (clavier, manette, stick d'arcade) remet le compteur à zéro ;
            // onAnyButtonPress ignore le bruit des axes analogiques
            anyButton = InputSystem.onAnyButtonPress.Call(_ => lastInput = Time.unscaledTime);
        }

        void OnDestroy() => anyButton?.Dispose();

        void Update()
        {
            if (leaving) return;
            if (Mathf.Abs(move.ReadValue<float>()) > .01f || TrailerFlags.Auto) lastInput = Time.unscaledTime;   // le pilote automatique (tournage) compte comme quelqu'un qui joue
            if (quit.WasPressedThisFrame()) GoToMenu("bouton blanc");
            else if (Time.unscaledTime - lastInput > idleSeconds) GoToMenu("inactivité");
        }

        public void GoToMenu(string reason)
        {
            leaving = true;
            Debug.Log($"[Borne] Retour au menu ({reason}) → {menuUrl}");
#if UNITY_WEBGL && !UNITY_EDITOR
            ArcadeGoTo(menuUrl);
#else
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
#endif
        }
    }
}
