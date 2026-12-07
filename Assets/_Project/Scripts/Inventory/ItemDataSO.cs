using PixelFrontier.Combat;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    public enum ItemCategory
    {
        Material,
        Weapon,
        Shield,
        Armor,
        Helmet,
        Ring,
        Tool,
        Consumable,
        Trap,
        Egg,
        Book,
        Scroll,
        Key,
        Card
    }

    public enum ItemRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Master
    }

    [CreateAssetMenu(menuName = "PixelFrontier/ItemData")]
    public class ItemDataSO : ScriptableObject
    {
        public string itemId;
        public string displayName;
        [TextArea] public string description;
        public Sprite icon;
        public ItemCategory category;
        public ItemRarity rarity;
        public int maxStack = 99;
        public int sellPrice;

        [Header("Equipment Bonuses")]
        public int bonusHP;
        public int bonusDEF;
        public int bonusATK;
        public int bonusMP;
        public float attackSpeed = 1.0f;
        public float knockback = 3.0f;
        public StatusEffectMask grantsImmunityMask = StatusEffectMask.None;

        [Header("Consumable / Book / Egg")]
        public int healAmount;
        public float restoreStaminaAmount;
        public StatusEffectMask curesStatusMask = StatusEffectMask.None;
        public string unlockedBookId;
        public string petId;

        [Header("Upgrade Card")]
        public int cardBonusATK;
        public int cardBonusDEF;

        [Header("Tool Tier (v0.7.0 PSG2 Progression)")]
        public ToolType toolType = ToolType.None;
        [Range(0, 5)] public int toolTier;

        public bool IsEquippable =>
            category == ItemCategory.Weapon ||
            category == ItemCategory.Shield ||
            category == ItemCategory.Armor ||
            category == ItemCategory.Helmet ||
            category == ItemCategory.Ring ||
            category == ItemCategory.Tool;

        public static string FormatRequiredToolName(ToolType requiredType, int requiredTier)
        {
            if (requiredType == ToolType.Pickaxe)
            {
                return requiredTier switch
                {
                    <= 1 => "Pico de Madera+",
                    2 => "Pico de Cobre+",
                    3 => "Pico de Hierro+",
                    4 => "Pico de Oro+",
                    _ => "Pico de Obsidiana"
                };
            }
            if (requiredType == ToolType.Axe)
            {
                return requiredTier switch
                {
                    <= 1 => "Hacha de Madera+",
                    2 => "Hacha de Cobre+",
                    3 => "Hacha de Hierro+",
                    _ => "Hacha de Oro"
                };
            }
            return $"Herramienta Nivel {Mathf.Max(1, requiredTier)}+";
        }
    }
}
