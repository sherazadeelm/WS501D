using UnityEngine;
using UnityEngine.InputSystem;

namespace Cuisine
{
    // Horloge du jeu. Normalement l'horloge audio (le rythme colle à ce qu'on entend).
    // Sans son (le navigateur garde l'audio bloqué tant qu'on n'a pas cliqué ou tapé au clavier : une manette
    // ne suffit pas), le jeu tourne quand même, sur le temps réel.
    public static class AudioClock
    {
        public static bool Silent;
        public static double Dsp => Silent ? Time.realtimeSinceStartupAsDouble : AudioSettings.dspTime;
    }

    // L'écran « Appuie sur une touche » : on démarre dès que le son est libre ; sinon, au premier appui
    // (clavier ou manette), on attend un court instant que le son se libère, puis on part sans le son.
    public class StartGate
    {
        float pendingAt = -1;

        // needPress (première pièce) : on attend toujours un appui, même quand le son est déjà libre
        // (sinon la partie démarrerait toute seule, sans écran d'attente ni démo).
        // Un appui fait pendant que le son n'était pas prêt compte toujours quand le son arrive :
        // dans le navigateur, c'est justement cet appui qui libère le son, quelques images plus tard.
        public bool Ready(bool audioOk, bool anyInput, bool needPress)
        {
            if (anyInput && pendingAt < 0) pendingAt = Time.unscaledTime + .4f;
            bool pressed = anyInput || pendingAt >= 0;
            if (audioOk && (!needPress || pressed)) { AudioClock.Silent = false; return true; }
            if (audioOk) return false;
            if (AudioClock.Silent && (!needPress || anyInput)) return true;
            if (pendingAt >= 0 && Time.unscaledTime >= pendingAt) { AudioClock.Silent = true; return true; }
            return false;
        }

        // un bouton, une touche ou le stick, sur n'importe quelle action du jeu
        public static bool AnyPressed(InputActionMap map)
        {
            foreach (var a in map.actions)
            {
                if (a.name == "DebugFps" || a.name == "Quit") continue;
                if (a.type == InputActionType.Value) { if (Mathf.Abs(a.ReadValue<float>()) > .5f) return true; }
                else if (a.WasPressedThisFrame()) return true;
            }
            return false;
        }
    }

    // Sur certains joysticks d'arcade, le navigateur renvoie l'axe vertical à l'envers (haut = bas).
    // Pendant l'écran de départ de la première pièce, le premier coup de stick vertical franc
    // (on demande « vers le HAUT ») donne le bon sens ; il est retenu sur la machine.
    public static class StickFix
    {
        const string Key = "hsi-stick-inverse";
        static bool calibrated;

        public static void Apply(InputActionAsset asset)
        {
            bool inv = PlayerPrefs.GetInt(Key, 0) == 1;
            var map = asset.FindActionMap("Cuisine", true);
            Set(map.FindAction("Jump", true), inv ? "<Joystick>/stick/down" : null);
            Set(map.FindAction("Crouch", true), inv ? "<Joystick>/stick/up" : null);
        }

        static void Set(InputAction act, string over)
        {
            for (int i = 0; i < act.bindings.Count; i++)
            {
                var p = act.bindings[i].path;
                if (p != "<Joystick>/stick/up" && p != "<Joystick>/stick/down") continue;
                if (over == null) act.RemoveBindingOverride(i); else act.ApplyBindingOverride(i, over);
            }
        }

        public static void Calibrate(InputActionAsset asset)
        {
            if (calibrated) return;
            var j = Joystick.current;
            if (j == null || j.stick == null) return;
            float y = j.stick.ReadValue().y;
            if (Mathf.Abs(y) < .7f) return;
            calibrated = true;
            bool inv = y < 0;
            if ((PlayerPrefs.GetInt(Key, 0) == 1) != inv) { PlayerPrefs.SetInt(Key, inv ? 1 : 0); PlayerPrefs.Save(); }
            Apply(asset);
            Debug.Log("[Manette] sens du stick : " + (inv ? "inversé" : "normal"));
        }
    }
}
