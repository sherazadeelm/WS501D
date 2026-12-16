using TMPro;
using UnityEngine;

namespace Cuisine
{
    // La typo du titre du jeu (machine à écrire abîmée, comme « HE'S STILL INSIDE » sur la miniature)
    // pour les gros titres : SALLE DE BAIN, NE BOUGE PLUS, IL T'A TROUVÉ… Police Special Elite (licence libre OFL),
    // chargée depuis Resources et convertie au lancement.
    public static class TitleFont
    {
        static TMP_FontAsset asset;
        static bool tried;

        public static TMP_FontAsset Get()
        {
            if (asset || tried) return asset;
            tried = true;
            var f = Resources.Load<Font>("Fonts/SpecialElite");
            if (f) asset = TMP_FontAsset.CreateFontAsset(f);
            if (!asset) Debug.LogWarning("[Typo] Special Elite introuvable : les titres gardent la typo VHS");
            return asset;
        }

        public static void Use(TMP_Text t)
        {
            var a = Get();
            if (!a || !t) return;
            t.font = a; t.characterSpacing = 0;
        }

        public static void Use(VhsText v)
        {
            if (!v) return;
            Use(v.main); Use(v.red); Use(v.cyan);
        }
    }
}
