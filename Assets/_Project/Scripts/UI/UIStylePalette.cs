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
                ItemRarity.Legendary => new Color(1.0f, 0.78f, 0.22f, 1f),
                ItemRarity.Mythic => new Color(1.0f, 0.28f, 0.56f, 1f),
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
                ItemRarity.Legendary => "Legendario",
                ItemRarity.Mythic => "Mítico",
                _ => "Común"
            };
        }

        public static float GetRarityStatMultiplier(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => 1.10f,
                ItemRarity.Rare => 1.25f,
                ItemRarity.Epic => 1.45f,
                ItemRarity.Legendary => 1.70f,
                ItemRarity.Mythic => 2.00f,
                _ => 1.00f
            };
        }

        public static float GetRarityGlowIntensity(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => 0.15f,
                ItemRarity.Rare => 0.30f,
                ItemRarity.Epic => 0.50f,
                ItemRarity.Legendary => 0.75f,
                ItemRarity.Mythic => 1.00f,
                _ => 0.0f
            };
        }

        public static string GetRarityHex(ItemRarity rarity)
        {
            return ColorUtility.ToHtmlStringRGB(GetRarityColor(rarity));
        }

        public static string GetRaritySymbol(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => "+",
                ItemRarity.Rare => "R",
                ItemRarity.Epic => "*",
                ItemRarity.Legendary => "#",
                ItemRarity.Mythic => "M",
                _ => "•"
            };
        }

        public static string GetRarityShortTag(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => "[PC]",
                ItemRarity.Rare => "[R]",
                ItemRarity.Epic => "[E]",
                ItemRarity.Legendary => "[L]",
                ItemRarity.Mythic => "[M]",
                _ => "[C]"
            };
        }
    }
}
