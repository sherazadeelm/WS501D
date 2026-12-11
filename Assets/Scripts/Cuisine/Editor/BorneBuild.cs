using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Cuisine.EditorTools
{
    // Build WebGL pour la borne, sans boîte de dialogue : les scènes cochées dans les Build Settings
    // (salle de bain, cuisine, poursuite) sont construites dans WS501D/Builds/hes-still-inside-build.
    // Les fichiers du dossier Build/ s'appellent hes-still-inside-build.* : ce sont ceux qu'attend
    // l'index.html du jeu sur la borne (public/hes-still-inside/Build/).
    public static class BorneBuild
    {
        const string OutDir = "Builds/hes-still-inside-build";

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
            if (s.result == BuildResult.Succeeded)
                Debug.Log($"[Build borne] Terminé en {s.totalTime.TotalMinutes:0.0} min ({s.totalSize / 1048576f:0.0} Mo) → {full}");
            else
                Debug.LogError($"[Build borne] Échec : {s.result}, {s.totalErrors} erreur(s). Voir la console.");
        }
    }
}
