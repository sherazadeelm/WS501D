using UnityEngine;

namespace Cuisine
{
    // Les commandes telles qu'elles sont sur la borne, à mettre dans les textes : des pictogrammes en pixel art
    // (Assets/Resources/Ui/BoutonsBorne, construits par Cuisine > Construire les pictogrammes de la borne).
    // Le bloc de 6 boutons de la borne (3 4 5 en haut, 0 1 2 en bas) avec le bouton à presser allumé, et le stick.
    // Dans l'éditeur seulement, la touche du clavier est rappelée en petit à côté (pour les tests).
    public static class Pad
    {
        // numéros des boutons sur la borne (doc Anatidae) ; dans les Input Actions, « Button N » = bouton N−1 de la borne
        public const int ScrubButton = 0, PowerButton = 1, LookButton = 2;

        static string Key(string k) => Application.isEditor ? " <size=62%><color=#b3a99d>" + k + "</color></size>" : "";
        // un peu plus grand que les lettres, et posé sur la ligne
        static string Sprite(string name) => "<size=150%><voffset=.12em><sprite name=\"" + name + "\"></voffset></size>";

        public static string Button(int i) => Sprite("b" + i);

        public static string Scrub => Button(ScrubButton) + Key("ESPACE");
        public static string Power => Button(PowerButton) + Key("E");
        public static string Look => Button(LookButton) + Key("C");

        public static string Up => Sprite("st_up") + Key("HAUT");
        public static string Down => Sprite("st_down") + Key("BAS");
        public static string LeftRight => Sprite("st_lr") + Key("FLÈCHES");
        public static string Stick => Sprite("stick");

        public static string Box(bool on) => "<sprite name=\"" + (on ? "box_on" : "box_off") + "\">";
        public static string Play => "<sprite name=\"play\">";
    }
}
