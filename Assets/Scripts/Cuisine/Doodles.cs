using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Repères dessinés « au feutre » par-dessus le décor, créés au lancement de la pièce (rien à régler dans la scène) :
    //  - une flèche courbe pour chaque saut possible, du point d'appel jusqu'au meuble où l'on atterrit ;
    //    celles qui partent de là où est le savon sont vives, les autres pâles ;
    //  - un rond gribouillé autour de chaque tache à frotter, qui se resserre sur le temps.
    // Le trait « bout » : il est redessiné 6 fois par seconde avec un tremblé différent (3 dessins qui alternent).
    // Des LineRenderer en matériau non éclairé : peu coûteux, sans lumière ni post-traitement.
    // Maquette : Screenshots/apercus/maquette_v3_gouttes.html
    public class Doodles : MonoBehaviour
    {
        // trait crème un peu transparent (pas blanc pur), et une ombre sombre décalée en bas à droite
        static readonly Color Ink = new Color(.9f, .85f, .76f, .68f), Shadow = new Color(0, 0, 0, .4f);
        const float ArrowWidth = .016f, RingWidth = .018f, ShadowOffset = .012f, Wobble = .022f;
        const float Fps = 6f;
        const int Frames = 3;

        class Mark
        {
            public LineRenderer ink, shadow;
            public Vector3[][] frames;            // les 3 tremblés du dessin
            public Transform root;
            public float phase;
        }

        class Jump
        {
            public Mark mark;
            public Vector2 from, to;
            public float fromTop, x1, x2;          // la surface d'appel (sol : x1 = −∞)
        }

        class Ring { public Mark mark; public Stain stain; }

        CuisineGame game;
        Material mat;
        Transform holder;   // à l'origine du monde : les dessins sont placés en coordonnées de la pièce
        readonly List<Jump> jumps = new List<Jump>();
        readonly List<Ring> rings = new List<Ring>();
        MaterialPropertyBlock mpb;
        int shownFrame = -1;

        public void Init(CuisineGame g)
        {
            game = g;
            mpb = new MaterialPropertyBlock();
            holder = new GameObject("Repères au feutre").transform;
            // matériau : celui du cercle des taches (non éclairé, transparent, présent dans toutes les pièces), sans sa texture
            var src = g.stains.FirstOrDefault(s => s && s.ring)?.ring.sharedMaterial;
            mat = src ? new Material(src) : CuisineArt.Unlit(Color.white).Transparent();
            mat.SetTexture("_BaseMap", Texture2D.whiteTexture); mat.mainTexture = Texture2D.whiteTexture;
            mat.SetColor("_BaseColor", Color.white);

            // les anciennes flèches « ^ » au-dessus des meubles sont remplacées par les flèches de saut
            foreach (var h in FindObjectsByType<ClimbHint>(FindObjectsSortMode.None)) h.gameObject.SetActive(false);

            BuildJumps();
            foreach (var s in g.stains) if (s) rings.Add(new Ring { stain = s, mark = NewMark("Rond " + s.name, RingWidth) });
        }

        // ---------------- les sauts, déduits des meubles ----------------
        void BuildJumps()
        {
            var soap = game.soap;
            float hMax = soap.jumpSpeed * soap.jumpSpeed / (2 * soap.gravity) + .05f;   // hauteur du saut
            var plats = FindObjectsByType<SidePlatform>(FindObjectsSortMode.None)
                .Where(p => p.on).Select(p => { p.Sync(); return p; })
                .Where(p => p.top - p.y0 <= 1 && p.top <= 6 && p.x2 - p.x1 < 12)       // les murs ne sont pas des meubles
                .OrderBy(p => p.x1).ToList();

            foreach (var b in plats)
            {
                // depuis le sol : on prend son élan à gauche du meuble
                if (b.top <= hMax) Add(new Vector2(b.x1 - .7f, 0), new Vector2(b.x1 + .5f, b.top), 0, float.NegativeInfinity, float.PositiveInfinity);
                // depuis un meuble plus bas, tout proche
                foreach (var a in plats)
                {
                    float dh = b.top - a.top;
                    if (a == b || dh < .25f || dh > hMax) continue;
                    float gap = Mathf.Max(b.x1 - a.x2, a.x1 - b.x2);
                    if (gap > 1.2f) continue;
                    float fx, tx;
                    if (gap >= 0)
                    {
                        // côte à côte : on part du bout du meuble bas qui fait face au meuble haut
                        bool right = b.x1 >= a.x2;
                        fx = right ? a.x2 - .35f : a.x1 + .35f;
                        tx = right ? b.x1 + .5f : b.x2 - .5f;
                    }
                    else
                    {
                        // l'un au-dessus de l'autre : on part de la partie du meuble bas qui n'est pas dessous (la plus grande)
                        float leftPart = Mathf.Max(0, Mathf.Min(a.x2, b.x1) - a.x1), rightPart = Mathf.Max(0, a.x2 - Mathf.Max(a.x1, b.x2));
                        if (leftPart < .3f && rightPart < .3f) continue;
                        bool fromRight = rightPart > leftPart;
                        fx = fromRight ? a.x2 - Mathf.Min(.4f, rightPart / 2) : a.x1 + Mathf.Min(.4f, leftPart / 2);
                        tx = fromRight ? b.x2 - .5f : b.x1 + .5f;
                    }
                    Add(new Vector2(fx, a.top), new Vector2(tx, b.top), a.top, a.x1, a.x2);
                }
            }
        }

        void Add(Vector2 from, Vector2 to, float fromTop, float x1, float x2)
        {
            var j = new Jump { from = from, to = to, fromTop = fromTop, x1 = x1, x2 = x2, mark = NewMark("Flèche de saut", ArrowWidth) };
            j.mark.phase = jumps.Count * 1.7f;
            // la courbe monte puis retombe sur le meuble ; la pointe suit la courbe
            Vector2 a = from + Vector2.up * .15f, b = to + Vector2.up * .2f;
            Vector2 c = new Vector2(a.x + (b.x - a.x) * .25f, Mathf.Max(a.y, b.y) + .45f);
            Vector2 Q(float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b;
            var pts = new List<Vector2>();
            for (int i = 0; i <= 14; i++) pts.Add(Q(i / 14f));
            Vector2 dir = (Q(1) - Q(.9f)).normalized, side = new Vector2(-dir.y, dir.x);
            const float L = .17f;
            Vector2 h1 = b - dir * L * .9f + side * L * .55f, h2 = b - dir * L * .9f - side * L * .55f;
            j.mark.frames = Scribble(pts, new[] { h1, b, h2 }, jumps.Count * 101);
            jumps.Add(j);
        }

        // ---------------- un dessin ----------------
        Mark NewMark(string name, float width)
        {
            var root = new GameObject(name).transform;
            root.SetParent(holder, false);
            var m = new Mark { root = root };
            m.shadow = Line("Ombre", root, width + .004f, Shadow);
            m.shadow.transform.localPosition = new Vector3(ShadowOffset, -ShadowOffset, .01f);
            m.ink = Line("Trait", root, width, Ink);
            return m;
        }

        LineRenderer Line(string name, Transform parent, float width, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = mat;
            lr.widthMultiplier = width;
            lr.numCapVertices = 2; lr.numCornerVertices = 1;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.sortingOrder = 50;   // par-dessus les couches peintes transparentes du décor (porte de l'armoire…)
            mpb.SetColor("_BaseColor", c); lr.SetPropertyBlock(mpb);
            return lr;
        }

        // le tracé, passé deux fois un peu de travers (comme un feutre qui repasse), puis la pointe ; 3 tremblés
        static Vector3[][] Scribble(List<Vector2> stroke, Vector2[] tip, int seed)
        {
            var frames = new Vector3[Frames][];
            for (int f = 0; f < Frames; f++)
            {
                var r = new System.Random(seed + f * 7);
                float J() => ((float)r.NextDouble() - .5f) * 2 * Wobble;
                var pts = new List<Vector3>();
                foreach (var p in stroke) pts.Add(new Vector3(p.x + J(), p.y + J(), 0));
                for (int i = stroke.Count - 1; i >= 0; i--) pts.Add(new Vector3(stroke[i].x + J() * .7f, stroke[i].y + J() * .7f + .008f, 0));
                if (tip != null)
                {
                    // on remonte le tracé jusqu'à la pointe, puis les deux branches
                    for (int i = 0; i < stroke.Count; i++) pts.Add(new Vector3(stroke[i].x + J() * .3f, stroke[i].y + J() * .3f, 0));
                    foreach (var p in tip) pts.Add(new Vector3(p.x + J() * .6f, p.y + J() * .6f, 0));
                }
                frames[f] = pts.ToArray();
            }
            return frames;
        }

        // rond autour d'une tache, dans son plan (debout sur un mur ou un meuble, ou couché par terre) : un peu plus d'un tour
        static Vector3[][] RingFrames(int seed)
        {
            var stroke = new List<Vector2>();
            for (int i = 0; i <= 22; i++)
            {
                float an = -1.2f + i / 22f * Mathf.PI * 2.15f;
                stroke.Add(new Vector2(Mathf.Cos(an) * .5f, Mathf.Sin(an) * .5f));
            }
            var frames = new Vector3[Frames][];
            for (int f = 0; f < Frames; f++)
            {
                var r = new System.Random(seed + f * 5);
                frames[f] = stroke.Select(p => new Vector3(p.x + ((float)r.NextDouble() - .5f) * .05f, p.y + ((float)r.NextDouble() - .5f) * .05f, 0)).ToArray();
            }
            return frames;
        }

        // ---------------- chaque image ----------------
        void LateUpdate()
        {
            if (game == null || game.soap == null) return;
            var soap = game.soap;
            int frame = Mathf.FloorToInt(Time.time * Fps) % Frames;
            bool redraw = frame != shownFrame;
            shownFrame = frame;
            bool watched = game.director && game.director.WatchActive(game.clock.Now);
            bool play = game.phase == CuisineGame.Phase.Play || game.phase == CuisineGame.Phase.Wait;
            double beat = game.clock.T0 > 0 ? (game.clock.Now - game.clock.T0) / game.Spb : Time.time;
            float pulse = Mathf.Exp(-(float)(((beat % 1) + 1) % 1) * 5);

            foreach (var j in jumps)
            {
                var m = j.mark;
                m.root.gameObject.SetActive(play);
                if (!play) continue;
                if (redraw) Set(m, m.frames[frame]);
                // elle flotte un peu ; vive si elle part de là où est le savon (pendant qu'il regarde, tout s'efface presque)
                float fy = Mathf.Sin(Time.time * 2.2f + m.phase) * .025f, fx = Mathf.Cos(Time.time * 1.6f + m.phase) * .012f;
                m.root.localPosition = new Vector3(fx, fy, -.25f);
                bool here = Mathf.Abs(soap.Y - j.fromTop) < .3f && soap.X > j.x1 - .3f && soap.X < j.x2 + .3f && Mathf.Abs(soap.X - j.from.x) < 3.5f;
                Alpha(m, watched ? .1f : here ? 1 : .28f);
            }

            foreach (var r in rings)
            {
                var s = r.stain; var m = r.mark;
                // pas de rond quand la tache est propre, ni pendant qu'on la frotte (le cercle doré de la tache prend le relais)
                bool on = play && s && !s.done && !(game.echo.Active && game.echo.stain == s && !game.echo.Armed);
                m.root.gameObject.SetActive(on);
                if (!on) continue;
                if (m.frames == null) m.frames = RingFrames(rings.IndexOf(r) * 13);
                if (redraw) Set(m, m.frames[frame]);
                // dans le plan du cercle de la tache, un peu plus grand que lui ; il se resserre sur chaque temps
                var ring = s.ring.transform;
                m.root.position = ring.position + (s.OnFront ? Vector3.back * .15f : Vector3.up * .02f);
                m.root.rotation = ring.rotation;
                m.root.localScale = ring.lossyScale * (1.12f + .06f * pulse);
                Alpha(m, watched ? .15f : 1);
            }
        }

        void Set(Mark m, Vector3[] pts)
        {
            m.ink.positionCount = pts.Length; m.ink.SetPositions(pts);
            m.shadow.positionCount = pts.Length; m.shadow.SetPositions(pts);
        }

        void Alpha(Mark m, float a)
        {
            mpb.SetColor("_BaseColor", new Color(Ink.r, Ink.g, Ink.b, Ink.a * a)); m.ink.SetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", new Color(0, 0, 0, Shadow.a * a)); m.shadow.SetPropertyBlock(mpb);
        }
    }
}
