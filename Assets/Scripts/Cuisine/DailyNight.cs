using System;
using UnityEngine;

namespace Cuisine
{
    // NUIT DU JOUR : une graine tirée de la date décide de la partie (place des taches, motifs, sang séché,
    // moments où le tueur se montre, obstacles de la poursuite). Tout le monde joue la même maison le même jour :
    // les scores du jour se comparent. On peut forcer une nuit pour tester : ?nuit=123 dans l'adresse de la page.
    public static class DailyNight
    {
        static readonly DateTime Origin = new DateTime(2026, 1, 1);
        static int forced = -1;

        public static int Number
        {
            get
            {
                if (forced > 0) return forced;
                return Math.Max(1, (int)(DateTime.Now.Date - Origin).TotalDays + 1);
            }
        }

        public static string Label => "NUIT #" + Number.ToString("000");

        // graine stable (même valeur sur toutes les machines) pour la nuit du jour et un usage donné
        public static int Seed(string salt)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in Number + "/" + salt) { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string url = Application.absoluteURL ?? "";
            int i = url.IndexOf("nuit=", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return;
            int j = i + 5, k = j;
            while (k < url.Length && char.IsDigit(url[k])) k++;
            if (k > j && int.TryParse(url.Substring(j, k - j), out int n) && n > 0) forced = n;
        }

        // pour les essais dans l'éditeur
        public static void Force(int n) => forced = n;
    }
}
