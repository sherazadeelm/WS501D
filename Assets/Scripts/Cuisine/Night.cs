using UnityEngine;

namespace Cuisine
{
    // Partie sans fin : salle de bain → cuisine → poursuite → … et on recommence la nuit suivante, plus dur.
    // La partie ne s'arrête que quand il t'attrape dans la poursuite. Le score passe d'une nuit à l'autre.
    // Chaque nuit : tempo plus rapide, fenêtre pour frotter plus serrée, moins de temps, plus de sang séché,
    // flaques qui se vident plus vite, tueur plus présent dans les pièces et plus rapide dans la poursuite.
    public static class Night
    {
        // Mode sans fin (nuit suivante après la poursuite) : coupé pour l'instant, une partie = une nuit.
        public const bool Endless = false;

        // 0 = première nuit
        public static int Level;
        public const string BestKey = "cuisine-best-nuit";

        public static int Number => Level + 1;
        public static string Label => Number == 1 ? "1RE NUIT" : Number + "E NUIT";

        // une valeur qui grandit de « perNight » à chaque nuit, plafonnée à « cap »
        public static float Grow(float perNight, float cap) => Mathf.Min(cap, perNight * Level);
        // facteur qui rapetisse à chaque nuit (ex. temps disponible), sans descendre sous « min »
        public static float Shrink(float perNight, float min) => Mathf.Max(min, 1 - perNight * Level);

        public static void Reset() => Level = 0;

        public static void Next()
        {
            Level++;
            if (Number > PlayerPrefs.GetInt(BestKey, 1)) { PlayerPrefs.SetInt(BestKey, Number); PlayerPrefs.Save(); }
        }

        // la date du magnétoscope avance d'un jour par nuit (« NOV. 26 1998 » → « NOV. 27 1998 »…)
        public static string Date(string baseDate)
        {
            if (Level == 0 || baseDate.Length < 7 || !int.TryParse(baseDate.Substring(5, 2), out int day)) return baseDate;
            day += Level;
            string month = "NOV.";
            if (day > 30) { day -= 30; month = "DÉC."; }
            if (day > 31) { day = (day - 1) % 31 + 1; }
            return month + " " + day.ToString("00") + baseDate.Substring(7);
        }
    }
}
