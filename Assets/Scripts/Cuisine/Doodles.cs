using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Cuisine
{
    // Repères dessinés « au feutre » par-dessus le décor, créés au lancement de la pièce (rien à régler dans la scène) :
    // un rond gribouillé autour de la tache à portée du savon, qui se resserre sur le temps.
    // Le trait « bout » : il est redessiné 6 fois par seconde avec un tremblé différent (3 dessins qui alternent).
    // Des LineRenderer en matériau non éclairé : peu coûteux, sans lumière ni post-traitement.
    // Maquette : Screenshots/apercus/maquette_v3_gouttes.html
    public class Doodles : MonoBehaviour
    {
        // trait crème un peu transparent (pas blanc pur), et une ombre sombre décalée en bas à droite
        static readonly Color Ink = new Color(.9f, .85f, .76f, .68f), Shadow = new Color(0, 0, 0, .4f);
        const float RingWidth = .018f, ShadowOffset = .012f;
        const float Fps = 6f;
        const int Frames = 3;

        class Mark
        {
            public LineRenderer ink, shadow;
            public Vector3[][] frames;            // les 3 tremblés du dessin
            public Transform root;
        }

        class Ring { public Mark mark; public Stain stain; }

        CuisineGame game;
        Material mat;
        Transform holder;   // à l'origine du monde : les dessins sont placés en coordonnées de la pièce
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

            // pas de flèches au-dessus des meubles
            foreach (var h in FindObjectsByType<ClimbHint>(FindObjectsSortMode.None)) h.gameObject.SetActive(false);

            foreach (var s in g.stains) if (s) rings.Add(new Ring { stain = s, mark = NewMark("Rond " + s.name, RingWidth) });
        }

        // cachés derrière le menu principal
        public void Show(bool on) { if (holder) holder.gameObject.SetActive(on); }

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
            int frame = Mathf.FloorToInt(Time.time * Fps) % Frames;
            bool redraw = frame != shownFrame;
            shownFrame = frame;
            bool watched = game.director && game.director.WatchActive(game.clock.Now);
            bool play = game.phase == CuisineGame.Phase.Play || game.phase == CuisineGame.Phase.Wait;
            double beat = game.clock.T0 > 0 ? (game.clock.Now - game.clock.T0) / game.Spb : Time.time;
            float pulse = Mathf.Exp(-(float)(((beat % 1) + 1) % 1) * 5);

            var near = play ? game.NearStain() : null;   // seulement autour de la tache qu'on peut frotter d'ici
            foreach (var r in rings)
            {
                var s = r.stain; var m = r.mark;
                bool on = play && s && !s.done && s == near;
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
