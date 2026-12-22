using System;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    public enum EnchantmentType
    {
        None = 0,
        LifeSteal = 1,
        CritChance = 2,
        CritDamage = 3,
        AttackSpeed = 4,
        ManaRegen = 5,
        ElementalResist = 6,
        BossDamage = 7,
        GatheringBonus = 8
    }

    public readonly struct EquipmentEnchantment
    {
        public EnchantmentType Type { get; }
        public float Value { get; }

        public EquipmentEnchantment(EnchantmentType type, float value)
        {
            Type = type;
            Value = value;
        }
    }

    public readonly struct EnhancementCostInfo
    {
        public int TargetLevel { get; }
        public int GoldCost { get; }
        public string MaterialItemId { get; }
        public int MaterialQuantity { get; }
        public int SuccessRatePercent { get; }
        public float StatBonusPercent { get; }

        public EnhancementCostInfo(
            int targetLevel,
            int goldCost,
            string materialItemId,
            int materialQuantity,
            int successRatePercent,
            float statBonusPercent)
        {
            TargetLevel = targetLevel;
            GoldCost = goldCost;
            MaterialItemId = materialItemId;
            MaterialQuantity = materialQuantity;
            SuccessRatePercent = successRatePercent;
            StatBonusPercent = statBonusPercent;
        }
    }

    /// <summary>
    /// Phase 4 Blacksmith (+1..+10 safe enhancement without item destruction) and
    /// 8-type Enchantment system integrated with EquipmentManager & socketed cards.
    /// </summary>
    public static class BlacksmithSystem
    {
        public const int MaxEnhancementLevel = 10;

        public static float GetEnhancementStatMultiplier(int level)
        {
            int clamped = Mathf.Clamp(level, 0, MaxEnhancementLevel);
            return 1f + clamped * 0.08f;
        }

        public static EnhancementCostInfo GetEnhancementCost(int currentLevel)
        {
            int target = Mathf.Clamp(currentLevel + 1, 1, MaxEnhancementLevel);
            int gold = 40 * target * target;
            string matId = target switch
            {
                <= 2 => "copper_ingot",
                <= 4 => "iron_ingot",
                <= 6 => "silver_ore",
                <= 8 => "gold_ore",
                _ => "obsidian"
            };
            // Only copper and iron are smelted. Higher ranks use the raw local mineral.
            int matQty = target;
            int successRate = target <= 3 ? 100 : Mathf.Max(45, 100 - (target - 3) * 8);
            return new EnhancementCostInfo(target, gold, matId, matQty, successRate, target * 8f);
        }

        public static bool CanEnhanceSlot(EquipmentManager equip, EquipmentSlot slot, out ItemDataSO item)
        {
            item = equip != null ? equip.GetEquipped(slot) : null;
            if (item == null) return false;
            return item.category == ItemCategory.Weapon ||
                   item.category == ItemCategory.Armor ||
                   item.category == ItemCategory.Helmet ||
                   item.category == ItemCategory.Shield ||
                   item.category == ItemCategory.Ring ||
                   item.category == ItemCategory.Tool;
        }

        public static bool TryUpgradeEquippedSlot(
            EquipmentSlot slot,
            EquipmentManager equip,
            InventoryManager inv,
            PlayerSaveData save,
            out string message,
            Func<int> roll1To100Override = null)
        {
            if (!CanEnhanceSlot(equip, slot, out ItemDataSO item))
            {
                message = "Equipa primero un arma, armadura o herramienta mejorable.";
                return false;
            }

            int curLv = equip.GetEnhancementLevel(slot);
            if (curLv >= MaxEnhancementLevel)
            {
                message = $"{item.displayName} ya alcanzó el nivel máximo (+{MaxEnhancementLevel}).";
                return false;
            }

            EnhancementCostInfo cost = GetEnhancementCost(curLv);
            if (save == null || save.gold < cost.GoldCost)
            {
                message = $"Necesitas {cost.GoldCost} Oro para mejorar a +{cost.TargetLevel}.";
                return false;
            }

            ItemDataSO matItem = inv != null && inv.ItemDatabase != null ? inv.ItemDatabase.GetItemById(cost.MaterialItemId) : null;
            if (inv == null || matItem == null || inv.GetItemCount(matItem) < cost.MaterialQuantity)
            {
                string matName = matItem != null ? matItem.displayName : cost.MaterialItemId;
                message = $"Faltan {cost.MaterialQuantity}x {matName}.";
                return false;
            }

            if (!inv.RemoveItem(matItem, cost.MaterialQuantity))
            {
                message = "No se pudieron consumir los materiales de herrería.";
                return false;
            }
            save.gold -= cost.GoldCost;

            int roll = roll1To100Override != null ? roll1To100Override() : UnityEngine.Random.Range(1, 101);
            if (roll <= cost.SuccessRatePercent)
            {
                equip.SetEnhancementLevel(slot, cost.TargetLevel);
                equip.SaveToPlayerData(save);
                AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                message = $"¡Éxito! {item.displayName} mejorado a +{cost.TargetLevel} (+{cost.StatBonusPercent:0}%).";
                return true;
            }

            // Failure NEVER destroys or downgrades the player's equipment.
            equip.SaveToPlayerData(save);
            AudioManager.Instance?.PlaySFX(SfxId.ComboFail, 0.9f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            message = $"La forja falló (+{cost.TargetLevel}), pero {item.displayName} sigue intacto en +{curLv}.";
            return false;
        }

        public static string GetEnchantmentLabel(EnchantmentType type, float value)
        {
            return type switch
            {
                EnchantmentType.LifeSteal => $"Robo de Vida +{value:0.#}%",
                EnchantmentType.CritChance => $"Prob. Crítica +{value:0.#}%",
                EnchantmentType.CritDamage => $"Daño Crítico +{value:0.#}%",
                EnchantmentType.AttackSpeed => $"Vel. Ataque +{value:0.##}",
                EnchantmentType.ManaRegen => $"Regen. Maná +{value:0.#}/s",
                EnchantmentType.ElementalResist => $"Resist. Elemental +{value:0.#}%",
                EnchantmentType.BossDamage => $"Daño a Jefes +{value:0.#}%",
                EnchantmentType.GatheringBonus => $"Recolección +{value:0.#}%",
                _ => "Sin Encantamiento"
            };
        }

        public static bool TryApplyEnchantment(
            EquipmentSlot slot,
            EnchantmentType type,
            float value,
            int goldCost,
            EquipmentManager equip,
            PlayerSaveData save,
            out string message)
        {
            if (type == EnchantmentType.None || value <= 0f)
            {
                message = "Encantamiento inválido.";
                return false;
            }
            if (!CanEnhanceSlot(equip, slot, out ItemDataSO item))
            {
                message = "No hay equipamiento válido en esa ranura.";
                return false;
            }
            int safeCost = Mathf.Max(0, goldCost);
            if (save == null || save.gold < safeCost)
            {
                message = $"Necesitas {safeCost} Oro para encantar.";
                return false;
            }

            save.gold -= safeCost;
            equip.SetEnchantment(slot, new EquipmentEnchantment(type, value));
            equip.SaveToPlayerData(save);
            AudioManager.Instance?.PlaySFX(SfxId.ComboSuccess, 1.0f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            message = $"{item.displayName} encantado: {GetEnchantmentLabel(type, value)}.";
            return true;
        }
    }
}
