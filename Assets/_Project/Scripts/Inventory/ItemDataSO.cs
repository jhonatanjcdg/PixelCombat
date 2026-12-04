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

        public bool IsEquippable =>
            category == ItemCategory.Weapon ||
            category == ItemCategory.Shield ||
            category == ItemCategory.Armor ||
            category == ItemCategory.Helmet ||
            category == ItemCategory.Ring ||
            category == ItemCategory.Tool;
    }
}
