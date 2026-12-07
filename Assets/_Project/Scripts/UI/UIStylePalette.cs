using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.UI
{
    public static class UIStylePalette
    {
        public static readonly Color EmptySlotBorder = new(0.28f, 0.34f, 0.46f, 0.95f);
        public static readonly Color SelectedSlotBorder = new(1.0f, 0.86f, 0.30f, 1.0f);
        public static readonly Color SilhouetteTint = new(0.62f, 0.72f, 0.88f, 0.78f);

        public static Color GetRarityColor(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => new Color(0.26f, 0.86f, 0.44f, 1f),
                ItemRarity.Rare => new Color(0.28f, 0.66f, 1.0f, 1f),
                ItemRarity.Epic => new Color(0.74f, 0.38f, 1.0f, 1f),
                ItemRarity.Master => new Color(1.0f, 0.83f, 0.28f, 1f),
                _ => new Color(0.55f, 0.63f, 0.76f, 1f)
            };
        }

        public static string GetRarityName(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => "Poco Común",
                ItemRarity.Rare => "Raro",
                ItemRarity.Epic => "Épico",
                ItemRarity.Master => "Maestro",
                _ => "Común"
            };
        }

        public static string GetRarityHex(ItemRarity rarity)
        {
            return ColorUtility.ToHtmlStringRGB(GetRarityColor(rarity));
        }
    }
}
