using UnityEngine;

namespace Cuisine
{
    // Base commune de la mise en scène d'une pièce (salle de bain, cuisine) : CuisineGame applique les règles
    // (rythme, eau, bruit, score) et délègue à la pièce tout ce qui concerne le tueur, les portes et la lumière.
    // Elle gère aussi la « surveillance » : quand le tueur regarde, il ne faut ni bouger ni frotter.
    public abstract class RoomDirector : MonoBehaviour
    {
        public CuisineGame game;

        // tirages qui changent la partie (moments de peur, motifs de ses pas) : nuit du jour, les mêmes pour tous.
        // Les scintillements purement visuels restent sur UnityEngine.Random.
        System.Random rnd;
        System.Random Rnd => rnd ??= new System.Random(DailyNight.Seed(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "/tueur"));
        protected int RandInt(int min, int maxExclusive) => Rnd.Next(min, maxExclusive);
        protected float Rand01() => (float)Rnd.NextDouble();
        [Tooltip("La seule lumière temps réel de la scène")]
        public Light soapLight;
        public Transform killer;
        public Transform killerHead;

        // position de repos de la tête (relevée au premier usage : elle dépend de la silhouette construite)
        Vector3 headBase; bool headBaseSet;
        protected Vector3 HeadBase
        {
            get { if (!headBaseSet && killerHead) { headBase = killerHead.localPosition; headBaseSet = true; } return headBase; }
        }

        // chaque nuit, ses visites arrivent plus tôt et plus souvent (×1 la 1re nuit, jusqu'à ×0,6)
        protected static float NightPace => Night.Shrink(.08f, .6f);
        protected static int Paced(int beat) => Mathf.Max(4, Mathf.RoundToInt(beat * NightPace));

        [HideInInspector] public int stage;

        // surveillance : avertissement (watchWarn → watchFrom), puis il regarde (watchFrom → watchUntil)
        [HideInInspector] public double watchWarn = -1, watchFrom = -1, watchUntil = -1;
        [HideInInspector] public bool watchCaught;
        bool watchEndSaid = true;

        protected double Now => game.clock.Now;
        protected double Spb => game.Spb;

        // la grande flaque finale reste bloquée tant que la pièce n'est pas propre
        public virtual bool FinalLocked => stage < 3;

        public virtual void OnBeat(int n) { }
        // le tueur enfonce la porte / surgit devant le savon (fin de la pièce)
        public virtual void BustDoor(float soapX) { }
        public virtual void Lunge(float soapX) { }
        // toutes les taches sont propres
        public virtual void OnRoomCleared() { }
        // la limite de temps de la pièce est atteinte
        public virtual void OnTimeUp() { }
        // le tueur a vu le savon bouger ou frotter pendant la surveillance
        protected virtual void OnCaught(string why) { }

        public virtual void SoapLight(float li, float x, float y)
        {
            soapLight.intensity = li * 2.4f;
            soapLight.transform.position = new Vector3(x, 3.4f + y, -.8f);
        }

        // ---------------- surveillance ----------------
        public void StartWatch(double beats, double warnBeats)
        {
            double t = Now;
            watchWarn = t; watchFrom = t + warnBeats * Spb; watchUntil = watchFrom + beats * Spb;
            watchCaught = false; watchEndSaid = false;
            game.sfx.Play("breath");
            // ses bruits tombent en rythme pendant qu'il regarde : on peut frotter dessus (KillerSteps)
            if (game.steps) game.steps.Begin(StepPattern(), watchFrom, watchUntil, StepSound, StepLabel);
        }

        // rythme, son et nom de ses bruits pendant la surveillance (voir KillerSteps.Patterns)
        protected virtual string StepPattern() => "lourds";
        protected virtual string StepSound => "step";
        protected virtual string StepLabel => "SES PAS";

        // un petit délai de grâce au début : on a le temps de lâcher la direction
        public bool Watching(double t) => watchUntil > 0 && t >= watchFrom + .15 && t < watchUntil;
        public bool WatchWarning(double t) => watchUntil > 0 && t >= watchWarn && t < watchFrom;
        public bool WatchActive(double t) => watchUntil > 0 && t >= watchWarn && t < watchUntil;

        public void Caught(string why)
        {
            if (watchCaught) return;
            watchCaught = true;
            game.sfx.Play("sting"); game.hud.Flash(.45f, "#ff0010");
            game.shake = Mathf.Max(game.shake, .45f); game.fovKick = -8;
            game.ComboBreak();
            OnCaught(why);
        }

        protected virtual void LateUpdate()
        {
            if (!watchEndSaid && watchUntil > 0 && Now >= watchUntil)
            {
                watchEndSaid = true;
                if (!watchCaught && game.phase == CuisineGame.Phase.Play) game.hud.Tip("… IL EST PARTI", "#bfe3ff", 1.6f);
            }
        }
    }
}
