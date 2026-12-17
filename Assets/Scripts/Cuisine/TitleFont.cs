using TMPro;
using UnityEngine;

namespace Cuisine
{
    // La typo de tout le jeu, proche du titre de l'image du manoir : Gupter Bold (licence libre OFL),
    // chargée depuis Resources et convertie au lancement.
    public static class TitleFont
    {
        static TMP_FontAsset asset;
        static bool tried;

        public static TMP_FontAsset Get()
        {
            if (asset || tried) return asset;
            tried = true;
            var f = Resources.Load<Font>("Fonts/Gupter-Bold");
            if (f) asset = TMP_FontAsset.CreateFontAsset(f);
            if (!asset) Debug.LogWarning("[Typo] Gupter introuvable : on garde la typo VHS");
            return asset;
        }

        // la typo du jeu ; « old » (l'ancienne) ne sert plus que pour un caractère qui manquerait
        public static TMP_FontAsset Or(TMP_FontAsset old)
        {
            var a = Get();
            if (!a) return old;
            a.fallbackFontAssetTable ??= new System.Collections.Generic.List<TMP_FontAsset>();
            if (old && old != a && !a.fallbackFontAssetTable.Contains(old)) a.fallbackFontAssetTable.Add(old);
            return a;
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
