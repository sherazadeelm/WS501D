using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Cuisine
{
    // Liaison avec l'API de la borne Anatidae (le serveur du menu, sur localhost:3000) :
    // - les meilleurs scores de la borne (top 10, nom de 3 caractères) ;
    // - les réglages « extradata » du jeu, écrits par le back-office (difficulté).
    // Hors de la borne (éditeur, serveur absent), les requêtes échouent sans gêner le jeu : on garde les valeurs par défaut.
    //
    // Clés extradata lues (valeurs en texte) :
    //   vitesse   : tempo de départ, ×0.8 à ×1.3 (1 = normal)
    //   tolerance : largeur de la fenêtre pour frotter en rythme, ×0.6 à ×1.6 (1 = normal ; plus grand = plus facile)
    //   bruit     : sensibilité au bruit dans la maison, ×0.3 à ×2 (1 = normal ; plus petit = plus facile)
    //   phase     : pièce de départ : salle-de-bain (défaut), cuisine ou poursuite (ou 0, 1, 2)
    public static class Anatidae
    {
        public const string GameName = "hes-still-inside";   // = nom du dossier du jeu dans public/ sur la borne
        public const string Server = "http://localhost:3000";
        public const int TopCount = 10;
        public const string NameChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_";   // ce que le serveur accepte (^[a-zA-Z0-9♥_]{3,}$)

        [Serializable] public struct Entry { public string name; public int score; }
        [Serializable] struct ScoreList { public List<Entry> highscores; }
        [Serializable] struct ScorePost { public string name; public int score; }
        [Serializable] struct PostResult { public bool success; public string error; }
        [Serializable] struct KV { public string key, value; }
        [Serializable] struct KVList { public List<KV> extradata; }

        public static List<Entry> Highscores { get; private set; } = new List<Entry>();
        public static bool ScoresReady { get; private set; }
        public static bool SettingsReady { get; private set; }
        public static string PlayerName;   // dernier nom saisi, proposé à la partie suivante

        static readonly Dictionary<string, string> extra = new Dictionary<string, string>();
        static Runner runner;
        class Runner : MonoBehaviour { }

        static Runner R
        {
            get
            {
                if (!runner)
                {
                    var go = new GameObject("Anatidae (API borne)");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    runner = go.AddComponent<Runner>();
                }
                return runner;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            ScoresReady = SettingsReady = false; extra.Clear(); PlayerName = null; bootJumped = false;
            R.StartCoroutine(FetchSettings());
            R.StartCoroutine(FetchScores());
        }

        // ---------------- réglages (extradata) ----------------
        public static float Speed => Num("vitesse", 1, .8f, 1.3f);
        public static float Tolerance => Num("tolerance", 1, .6f, 1.6f);
        public static float Noise => Num("bruit", 1, .3f, 2f);

        // scène de départ d'une partie (index dans les Build Settings)
        public static int StartScene
        {
            get
            {
                extra.TryGetValue("phase", out var v);
                v = (v ?? "").Trim().ToLowerInvariant();
                int i = v.StartsWith("cuis") || v == "1" ? 1 : v.StartsWith("pour") || v == "2" ? 2 : 0;
                return Mathf.Clamp(i, 0, Mathf.Max(0, SceneManager.sceneCountInBuildSettings - 1));
            }
        }

        static float Num(string key, float def, float min, float max)
        {
            if (!extra.TryGetValue(key, out var v) || string.IsNullOrWhiteSpace(v)) return def;
            if (!float.TryParse(v.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return def;
            return Mathf.Clamp(f, min, max);
        }

        static bool bootJumped;

        static IEnumerator FetchSettings()
        {
            using (var req = UnityWebRequest.Get($"{Server}/api/extradata?game={GameName}"))
            {
                req.timeout = 5;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Debug.Log($"[Anatidae] Réglages indisponibles ({req.error}) : valeurs par défaut."); yield break; }
                try
                {
                    // le serveur renvoie { extradata: {} } quand rien n'est enregistré
                    var text = req.downloadHandler.text;
                    if (text.Contains("["))
                    {
                        var list = JsonUtility.FromJson<KVList>(text).extradata;
                        if (list != null) foreach (var kv in list) if (!string.IsNullOrEmpty(kv.key)) extra[kv.key.Trim().ToLowerInvariant()] = kv.value;
                    }
                    SettingsReady = true;
                    Debug.Log($"[Anatidae] Réglages : vitesse ×{Speed:0.##}, tolérance ×{Tolerance:0.##}, bruit ×{Noise:0.##}, départ scène {StartScene}");
                }
                catch (Exception e) { Debug.LogWarning("[Anatidae] Réglages illisibles : " + e.Message); }
            }
            // pièce de départ réglée ailleurs que dans la salle de bain : on y va dès le lancement
            int s = StartScene;
            if (s != 0 && !bootJumped && SceneManager.GetActiveScene().buildIndex == 0 && Time.unscaledTime < 8)
            {
                bootJumped = true;
                SceneFader.Load(s);
            }
        }

        // ---------------- meilleurs scores ----------------
        public static int BestOnCabinet => ScoresReady && Highscores.Count > 0 ? Highscores[0].score : 0;

        // le score entre-t-il dans le top 10 de la borne ? (faux si la borne n'a pas répondu)
        public static bool IsHighscore(int score)
        {
            if (!ScoresReady || score <= 0) return false;
            return Highscores.Count < TopCount || score > Highscores[TopCount - 1].score;
        }

        public static void RefreshScores() => R.StartCoroutine(FetchScores());

        static IEnumerator FetchScores()
        {
            using (var req = UnityWebRequest.Get($"{Server}/api/?game={GameName}"))
            {
                req.timeout = 5;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Debug.Log($"[Anatidae] Scores indisponibles ({req.error})."); yield break; }
                try
                {
                    var list = JsonUtility.FromJson<ScoreList>(req.downloadHandler.text).highscores ?? new List<Entry>();
                    list.Sort((a, b) => b.score.CompareTo(a.score));
                    Highscores = list;
                    ScoresReady = true;
                }
                catch (Exception e) { Debug.LogWarning("[Anatidae] Scores illisibles : " + e.Message); }
            }
        }

        // envoie un score ; done(ok, message d'erreur à afficher)
        public static void Submit(string name, int score, Action<bool, string> done) => R.StartCoroutine(SubmitCo(name, score, done));

        static IEnumerator SubmitCo(string name, int score, Action<bool, string> done)
        {
            var body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new ScorePost { name = name, score = score }));
            using (var req = new UnityWebRequest($"{Server}/api/?game={GameName}", UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(body) { contentType = "application/json" };
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 5;
                yield return req.SendWebRequest();
                string err = null;
                if (req.result == UnityWebRequest.Result.ConnectionError) err = "BORNE INJOIGNABLE";
                else
                {
                    PostResult r = default;
                    try { r = JsonUtility.FromJson<PostResult>(req.downloadHandler.text); } catch { }
                    if (!string.IsNullOrEmpty(r.error)) err = r.error.Contains("not allowed") ? "NOM REFUSÉ, CHOISIS-EN UN AUTRE" : "ENVOI REFUSÉ";
                    else if (req.result != UnityWebRequest.Result.Success) err = "ENVOI REFUSÉ";
                    // success:false = ce nom a déjà un meilleur score : rien à corriger
                }
                if (err == null) PlayerName = name;
                yield return FetchScores();
                done?.Invoke(err == null, err);
            }
        }
    }
}
