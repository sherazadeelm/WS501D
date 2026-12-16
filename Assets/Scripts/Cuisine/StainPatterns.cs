using System.Collections.Generic;

namespace Cuisine
{
    // Motifs rythmiques des taches, repris du proto web : chaque tache se frotte en suivant son motif d'une mesure.
    // o = position de la note dans la mesure, en temps (0 à 3,5) ; h = durée d'un appui long, en temps (0 = coup simple).
    public struct PatternNote
    {
        public float o, h;
        public PatternNote(float o, float h = 0) { this.o = o; this.h = h; }
    }

    public class StainPattern
    {
        public string id, name;
        public PatternNote[] notes;
        public bool HasHold { get { foreach (var n in notes) if (n.h > 0) return true; return false; } }
    }

    public static class StainPatterns
    {
        static PatternNote N(float o, float h = 0) => new PatternNote(o, h);

        public static readonly Dictionary<string, StainPattern> All = new Dictionary<string, StainPattern>();

        static void Def(string id, string name, params PatternNote[] notes) => All[id] = new StainPattern { id = id, name = name, notes = notes };

        static StainPatterns()
        {
            // salle de bain : du plus simple au plus varié
            Def("petite", "4 GOUTTES", N(0), N(1), N(2), N(3));
            Def("eclab", "ÉCLABOUSSURES", N(0), N(.5f), N(1), N(2), N(3));
            Def("trainee", "TRAÎNÉE", N(0, 2), N(3));
            Def("sync", "CONTRETEMPS", N(0), N(1.5f), N(2), N(3));
            Def("grosse", "GROSSE FLAQUE", N(0), N(.5f), N(1), N(2, 1), N(3.5f));
            // cuisine : plus rapide, plus de contretemps et d'appuis longs
            Def("double", "DOUBLE", N(0), N(.5f), N(2), N(2.5f));
            Def("galop", "GALOP", N(0), N(.5f), N(1), N(2), N(2.5f), N(3));
            Def("contre", "À CONTRETEMPS", N(.5f), N(1.5f), N(2.5f), N(3.5f));
            Def("trainee2", "LONGUE TRAÎNÉE", N(0, 1), N(1.5f), N(2, 1.5f));
            Def("silence", "SILENCE", N(0), N(1), N(3.5f));
            Def("finale", "LA GRANDE FLAQUE", N(0), N(.5f), N(1), N(1.5f), N(2, 1), N(3.5f));
            // motifs en plus, pour varier les parties
            Def("cascade", "CASCADE", N(0), N(.5f), N(1), N(1.5f), N(2), N(3));
            Def("boiteux", "BOITEUX", N(.5f), N(1), N(2.5f), N(3));
            Def("goutte", "GOUTTE À GOUTTE", N(0, 1), N(2), N(2.5f), N(3, .5f));
            // appel et réponse : un motif court et chantable, qu'on retient en une écoute
            Def("echo", "ÉCHO", N(0), N(1), N(1.5f), N(3));
        }

        // ordre des motifs le long de chaque pièce (de gauche à droite)
        public static readonly string[] Bathroom = { "petite", "eclab", "trainee", "sync", "eclab", "grosse" };
        public static readonly string[] Kitchen = { "petite", "double", "sync", "galop", "trainee2", "contre", "double", "silence", "galop" };

        // parties aléatoires : trois paliers de difficulté par pièce ; on tire dans le palier qui correspond
        // à la place de la tache (les premières faciles, les dernières dures), sans répéter deux fois de suite
        static readonly string[][] BathroomTiers =
        {
            new[] { "petite", "eclab", "trainee", "double" },
            new[] { "sync", "eclab", "silence", "boiteux", "goutte" },
            new[] { "grosse", "galop", "cascade", "trainee2" },
        };
        static readonly string[][] KitchenTiers =
        {
            new[] { "double", "sync", "silence", "eclab", "boiteux" },
            new[] { "galop", "trainee2", "goutte", "cascade" },
            new[] { "contre", "grosse", "galop", "cascade", "boiteux" },
        };

        // salle de bain : les premières taches sont des leçons, toujours dans le même ordre (une règle nouvelle par tache) :
        // frapper sur les temps, puis des notes entre les temps, puis une note tenue. Le tirage au hasard vient après.
        public static readonly string[] BathroomLessons = { "petite", "eclab", "trainee" };

        public static string[] RandomOrder(string set, int count, System.Random rng)
        {
            var tiers = set == "bathroom" ? BathroomTiers : KitchenTiers;
            var lessons = set == "bathroom" ? BathroomLessons : new string[0];
            var res = new string[count]; string prev = null;
            for (int k = 0; k < count; k++)
            {
                if (k < lessons.Length) { res[k] = prev = lessons[k]; continue; }
                int tier = count <= 1 ? 0 : System.Math.Min(2, k * 3 / count);
                var pool = tiers[tier]; string id;
                int guard = 0;
                do id = pool[rng.Next(pool.Length)]; while (id == prev && guard++ < 10);
                res[k] = prev = id;
            }
            return res;
        }

        // le motif se complique quand le combo monte : on ajoute « level » notes sur les demi-temps libres
        // (jamais au milieu d'une note tenue)
        public static StainPattern Harden(StainPattern p, int level, System.Random rng)
        {
            if (level <= 0) return p;
            var notes = new List<PatternNote>(p.notes);
            var free = new List<float>();
            for (float o = 0; o < 4; o += .5f)
            {
                bool used = false;
                foreach (var n in notes)
                    if (System.Math.Abs(n.o - o) < .01f || (n.h > 0 && o > n.o && o < n.o + n.h + .01f)) { used = true; break; }
                if (!used) free.Add(o);
            }
            for (int i = 0; i < level && free.Count > 0; i++)
            {
                int j = rng.Next(free.Count);
                notes.Add(new PatternNote(free[j])); free.RemoveAt(j);
            }
            notes.Sort((a, b) => a.o.CompareTo(b.o));
            return new StainPattern { id = p.id + "+" + level, name = p.name + (level >= 2 ? " ++" : " +"), notes = notes.ToArray() };
        }

        public static StainPattern Get(string id) => id != null && All.TryGetValue(id, out var p) ? p : All["petite"];
    }
}
