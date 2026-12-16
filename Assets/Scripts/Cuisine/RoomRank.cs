using UnityEngine;

namespace Cuisine
{
    // RANG DE FIN DE PIÈCE : S, A, B ou C selon la précision des frappes dans la pièce
    // (PARFAIT = 1, BIEN = 0,6, raté ou coup à côté = 0). Gardé sur la borne : le meilleur de la nuit du jour
    // et le meilleur de tous les temps, montrés sur l'écran d'attente.
    public static class RoomRank
    {
        // pièces montrées sur l'écran d'attente, dans l'ordre de la partie (titres des pièces)
        public static readonly string[] Rooms = { "SALLE DE BAIN", "CUISINE" };

        public const float S = .90f, A = .75f, B = .55f;
        public static string Of(float accuracy) => accuracy >= S ? "S" : accuracy >= A ? "A" : accuracy >= B ? "B" : "C";
        public static string Color(string rank) => rank == "S" ? "#f2c94c" : rank == "A" ? "#7cc8ff" : rank == "B" ? "#cfcab8" : rank == "C" ? "#c46a5a" : "#6a6460";

        static int Value(string r) => string.IsNullOrEmpty(r) ? -1 : "CBAS".IndexOf(r);
        static string DayKey(string room) => "rang-" + room + "-nuit" + DailyNight.Number;
        static string AllKey(string room) => "rang-" + room;

        public static string BestToday(string room) => PlayerPrefs.GetString(DayKey(room), "");
        public static string Best(string room) => PlayerPrefs.GetString(AllKey(room), "");

        // enregistre le rang ; renvoie vrai si c'est un nouveau meilleur rang du jour
        public static bool Save(string room, string rank)
        {
            bool today = Value(rank) > Value(BestToday(room));
            if (today) PlayerPrefs.SetString(DayKey(room), rank);
            if (Value(rank) > Value(Best(room))) PlayerPrefs.SetString(AllKey(room), rank);
            PlayerPrefs.Save();
            return today;
        }

        // « SALLE DE BAIN A · CUISINE — » (lettres en couleur, texte riche TextMeshPro)
        public static string Line(bool today)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var room in Rooms)
            {
                string r = today ? BestToday(room) : Best(room);
                if (sb.Length > 0) sb.Append("   ");
                sb.Append(room).Append(" <color=").Append(Color(r)).Append(">").Append(string.IsNullOrEmpty(r) ? "–" : r).Append("</color>");
            }
            return sb.ToString();
        }
    }
}
