using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Cuisine.EditorTools
{
    // Build WebGL pour la borne, sans boîte de dialogue : les scènes cochées dans les Build Settings
    // (salle de bain, cuisine, poursuite) sont construites dans WS501D/Builds/hes-still-inside.
    // Le dossier est complet pour Anatidae (index.html, Build/, info.json, thumbnail.png venus du gabarit
    // Assets/WebGLTemplates/Borne) : il suffit de le copier tel quel dans le dossier des jeux de la borne.
    // Son nom doit rester celui de Anatidae.GameName : c'est la clé des scores et réglages dans l'API.
    public static class BorneBuild
    {
        const string OutDir = "Builds/" + Anatidae.GameName;

        [MenuItem("Cuisine/Build WebGL pour la borne")]
        static void Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) { Debug.LogError("[Build borne] Aucune scène cochée dans les Build Settings."); return; }
            var full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutDir));
            Directory.CreateDirectory(full);
            Debug.Log("[Build borne] Scènes : " + string.Join(", ", scenes) + " → " + full);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = full,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var s = report.summary;
            // fichiers demandés par Anatidae à côté de index.html (Unity ne recopie pas toujours les images du gabarit)
            if (s.result == BuildResult.Succeeded)
                foreach (var f in new[] { "info.json", "thumbnail.png", "chargement.png" })
                {
                    var src = Path.Combine(Application.dataPath, "WebGLTemplates", "Borne", f);
                    if (File.Exists(src)) File.Copy(src, Path.Combine(full, f), true);
                    else Debug.LogWarning("[Build borne] " + f + " manque dans Assets/WebGLTemplates/Borne : la borne en a besoin.");
                }
            if (s.result == BuildResult.Succeeded)
                Debug.Log($"[Build borne] Terminé en {s.totalTime.TotalMinutes:0.0} min ({s.totalSize / 1048576f:0.0} Mo) → {full}");
            else
                Debug.LogError($"[Build borne] Échec : {s.result}, {s.totalErrors} erreur(s). Voir la console.");
        }
    }
}
