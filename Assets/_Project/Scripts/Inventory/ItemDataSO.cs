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
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4,
        Master = 4,
        Mythic = 5
    }

    public enum WeaponAttackType
    {
        Melee = 0,
        RangedBow = 1,
        MagicStaff = 2,
        HealingStaff = 3
    }

    public enum ProjectileVisualType
    {
        None = 0,
        Arrow = 1,
        ArcaneOrb = 2,
        Fireball = 3,
        FrostShard = 4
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

        [Header("Ranged, Magic & Healing Weapon (v0.7.2)")]
        public WeaponAttackType weaponAttackType = WeaponAttackType.Melee;
        public int manaCost;
        public float projectileSpeed = 13.5f;
        public ProjectileVisualType projectileType = ProjectileVisualType.None;
        public bool inflictsBurn;
        public bool inflictsFreeze;

        [Header("Source & Economy (Phase 4)")]
        public string sourceLocationHint;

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

        public static string ResolveMaterialSourceHint(ItemDataSO item)
        {
            if (item == null) return string.Empty;
            if (!string.IsNullOrWhiteSpace(item.sourceLocationHint))
            {
                return item.sourceLocationHint.Trim();
            }

            string id = (item.itemId ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(id)) return "Exploración, cofres o comercio en el Pueblo.";

            return id switch
            {
                "wood" => "Árboles en Praderas, Tierras Oscuras y Valle de Hongos (Hacha).",
                "stone" => "Rocas en Praderas, Tierras Oscuras y Ruinas Antiguas (Pico).",
                "herb" => "Arbustos en Praderas, Tierras Oscuras y Valle de Hongos.",
                "coal" => "Al extraer cobre o hierro en una mazmorra.",
                "gelatin" => "Slimes en Praderas y Supervivencia.",
                "copper_ore" => "Vetas de cobre en Praderas y Tierras Oscuras (Pico de Madera+).",
                "iron_ore" => "Valle de Hongos y Profundidades Ígneas (Pico de Cobre+).",
                "silver_ore" or "ice_crystal" => "Valle Nevado (Pico de Hierro+) o enemigos de la zona.",
                "gold_ore" => "Ruinas Antiguas (Pico de Hierro+) y espectros.",
                "obsidian" => "Profundidades Ígneas (Pico de Oro+) y enemigos de la zona.",
                "combination_book_1" => "Combina lingote de cobre, gelatina y hierba.",
                "combination_book_2" => "Combina lingote de hierro, mena de plata y cristal de hielo.",
                "copper_ingot" => "Horno del Pueblo o cofres especiales en Praderas y Tierras Oscuras.",
                "iron_ingot" => "Horno del Pueblo o cofres especiales del Valle de Hongos.",
                _ => "Botín de enemigos, cofres, fundición o mercaderes del Pueblo."
            };
        }
    }
}
