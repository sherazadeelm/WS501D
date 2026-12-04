using UnityEngine;

namespace Cuisine.EditorTools
{
    // Décor de la salle de bain d'après la map des créas, vu comme dans le prototype web :
    // caméra plus haute, plus proche et penchée vers le bas, mur du fond à 3,5 m derrière le savon (on voit le sol).
    //  - SDB_Mur_Fond.png : la map sans les meubles où l'on monte (carrelage reconstitué derrière), posée au fond ;
    //  - SDB_Obj_*.png : ces meubles détourés, posés devant, au niveau du savon (on passe devant au sol, on peut monter dessus) ;
    //  - SDB_Sol_*.png : le sol en perspective et le plafond, derrière tout.
    // Positions des meubles : 100 px de la map = 1 m (x = px ÷ 100 ; hauteur = (461 − y en px) ÷ 100).
    // Quand la map finale arrive : refaire SDB_Mur_Fond et les SDB_Obj_* aux mêmes proportions, ou recaler les nombres ci-dessous.
    public static class BathroomDecor2D
    {
        public const string ArtDir = "Assets/Art/SalleDeBain/Decor";
        // mur du fond : 26,5 m de large pour couvrir la pièce vue de chaque bout (2048 × 461 px)
        public const float WallX1 = -2.6f, WallX2 = 23.9f, WallZ = 3.5f;

        public class Refs { public Transform door; public SidePlatform doorWall; }

        public static Refs Build(Transform root, Material spriteMaterial)
        {
            KitchenDecor2D.Begin(ArtDir, spriteMaterial);
            var r = new Refs();
            Color H(string h) => CuisineArt.Hex(h);

            // ---- 1. sol en perspective et plafond (z = 3,6), en 3 bandes
            var sol = KitchenDecor2D.Group(root, "1_Sol et plafond peints (z 3,6)");
            for (int i = 0; i < 3; i++)
            {
                float x1 = -3 + i * 9.4f;
                KitchenDecor2D.Layer(sol, $"SDB_Sol_{i + 1:00}", $"Sol et plafond {i + 1}/3", x1, x1 + 9.4f, -4.8f, 6.8f, 3.6f, H("#2a1818")).sortingOrder = -30;
            }

            // ---- 2. le mur du fond : la map des créas sans les meubles
            var mur = KitchenDecor2D.Group(root, "2_Mur du fond, map des creas (z 3,5)");
            float wallH = (WallX2 - WallX1) * 461f / 2048f;
            KitchenDecor2D.Layer(mur, "SDB_Mur_Fond", "Mur du fond (map des créas, sans les meubles)", WallX1, WallX2, 0, wallH, WallZ, H("#5a2a2a")).sortingOrder = -20;

            // ---- 3. meubles détourés, au niveau du savon (z = 0,1) : on passe devant au sol, on monte sur le dessus
            var jeu = KitchenDecor2D.Group(root, "3_Meubles (z 0,1) et plateformes");
            KitchenDecor2D.Layer(jeu, "SDB_Obj_BarreServiettes", "Barre à serviettes", 4.10f, 6.30f, .32f, 1.44f, .1f, Color.clear);
            KitchenDecor2D.Platform(jeu, "Collider_BarreServiettes", 4.12f, 6.27f, 1.26f, 1.34f);
            KitchenDecor2D.Layer(jeu, "SDB_Obj_Etagere", "Étagère à bocaux", 3.77f, 5.49f, 1.87f, 2.97f, .1f, Color.clear);
            KitchenDecor2D.Platform(jeu, "Collider_Etagere", 3.79f, 5.46f, 2.21f, 2.29f);
            KitchenDecor2D.Layer(jeu, "SDB_Obj_Armoire", "Armoire", 6.35f, 8.69f, 0, 3.85f, .1f, Color.clear);
            KitchenDecor2D.Platform(jeu, "Collider_Armoire", 6.37f, 8.66f, 3.26f, 3.34f);
            KitchenDecor2D.Layer(jeu, "SDB_Obj_Clim", "Clim", 17.79f, 19.07f, .79f, 1.87f, .1f, Color.clear);
            KitchenDecor2D.Platform(jeu, "Collider_Clim", 17.81f, 19.04f, 1.77f, 1.85f);

            // baignoire : seul le rebord porte ; au sol, on passe devant
            KitchenDecor2D.Layer(jeu, "SDB_Baignoire", "Baignoire (on passe devant)", 12, 17.2f, 0, .95f, .1f, H("#d9dcd6"));
            KitchenDecor2D.Platform(jeu, "Collider_Baignoire", 12, 17.2f, .87f, .95f);

            // porte de la cuisine, à droite, et les bords noirs
            r.door = KitchenDecor2D.Layer(jeu, "SDB_Porte", "Porte de la cuisine (s'ouvre à la fin)", 20.5f, 21.3f, 0, 3, .1f, H("#3b2a1c")).transform;
            r.doorWall = KitchenDecor2D.Platform(jeu, "Collider_Porte", 20.75f, 23, 0, 20);
            KitchenDecor2D.Layer(jeu, "SDB_BordDroit", "Bord droit (noir)", 21.3f, 29, -3, 9, .15f, H("#060707"));
            KitchenDecor2D.Layer(jeu, "SDB_BordGauche", "Bord gauche (noir)", -6, 0, -3, 9, .1f, H("#060707"));
            KitchenDecor2D.Platform(jeu, "Collider_BordGauche", -4, 0, 0, 20);

            KitchenDecor2D.WriteReadme("de la salle de bain");
            return r;
        }
    }
}
