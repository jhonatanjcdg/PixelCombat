using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.World
{
    public readonly struct StructureDefinition
    {
        public TrapType Type { get; }
        public string ItemId { get; }
        public string DisplayName { get; }
        public int BaseMaxHP { get; }
        public int BaseDefense { get; }
        public int ActionPower { get; }
        public float ActionInterval { get; }
        public float Range { get; }
        public string PrimaryCostItemId { get; }
        public int PrimaryCostQty { get; }
        public string SecondaryCostItemId { get; }
        public int SecondaryCostQty { get; }
        public bool IsDamageable { get; }
        public bool HasLight { get; }
        public Color Tint { get; }

        public StructureDefinition(
            TrapType type,
            string itemId,
            string displayName,
            int baseMaxHP,
            int baseDefense,
            int actionPower,
            float actionInterval,
            float range,
            string primaryCostItemId,
            int primaryCostQty,
            string secondaryCostItemId,
            int secondaryCostQty,
            bool isDamageable,
            bool hasLight,
            Color tint)
        {
            Type = type;
            ItemId = itemId;
            DisplayName = displayName;
            BaseMaxHP = baseMaxHP;
            BaseDefense = baseDefense;
            ActionPower = actionPower;
            ActionInterval = actionInterval;
            Range = range;
            PrimaryCostItemId = primaryCostItemId;
            PrimaryCostQty = primaryCostQty;
            SecondaryCostItemId = secondaryCostItemId;
            SecondaryCostQty = secondaryCostQty;
            IsDamageable = isDamageable;
            HasLight = hasLight;
            Tint = tint;
        }
    }

    /// <summary>
    /// Central Phase 7 catalog of all 15 buildable Survival structures with HP, defense,
    /// behavior parameters, material costs, and 50% partial dismantle recovery.
    /// </summary>
    public static class SurvivalStructureCatalog
    {
        private static readonly StructureDefinition[] Definitions =
        {
            new(TrapType.WoodWall, "wood_wall", "Muro de Madera", 80, 2, 0, 0f, 0f, "wood", 4, string.Empty, 0, true, false, new Color(0.68f, 0.44f, 0.24f, 1f)),
            new(TrapType.SpikeTrap, "spike_trap", "Trampa de Pinchos", 60, 1, 12, 0.75f, 1.1f, "wood", 2, "stone", 2, true, false, new Color(0.64f, 0.68f, 0.74f, 1f)),
            new(TrapType.Torch, "torch", "Antorcha", 35, 0, 0, 0f, 4.5f, "wood", 2, "coal", 1, false, true, new Color(1.0f, 0.80f, 0.35f, 1f)),
            new(TrapType.StoneWall, "stone_wall", "Muro de Piedra", 160, 5, 0, 0f, 0f, "stone", 5, string.Empty, 0, true, false, new Color(0.56f, 0.58f, 0.64f, 1f)),
            new(TrapType.IronWall, "iron_wall", "Muro de Hierro", 280, 10, 0, 0f, 0f, "iron_ingot", 4, "stone", 2, true, false, new Color(0.75f, 0.80f, 0.88f, 1f)),
            new(TrapType.Door, "wood_door", "Puerta", 110, 3, 0, 0f, 1.2f, "wood", 4, "iron_ingot", 1, true, false, new Color(0.58f, 0.36f, 0.18f, 1f)),
            new(TrapType.Barricade, "barricade", "Barricada", 140, 4, 8, 0.8f, 1.1f, "wood", 4, "stone", 2, true, false, new Color(0.52f, 0.38f, 0.24f, 1f)),
            new(TrapType.Platform, "wood_platform", "Plataforma", 50, 0, 0, 0f, 0f, "wood", 2, string.Empty, 0, false, false, new Color(0.74f, 0.52f, 0.30f, 1f)),
            new(TrapType.Watchtower, "watchtower", "Torre de Vigilancia", 180, 4, 15, 1.0f, 6.5f, "wood", 6, "stone", 4, true, true, new Color(0.72f, 0.62f, 0.44f, 1f)),
            new(TrapType.ArrowTurret, "arrow_turret", "Torreta de Flechas", 130, 3, 18, 1.15f, 7.5f, "wood", 5, "iron_ingot", 2, true, false, new Color(0.46f, 0.62f, 0.40f, 1f)),
            new(TrapType.MagicTurret, "magic_turret", "Torreta Mágica", 140, 3, 24, 1.35f, 8.0f, "stone", 4, "gem_shard", 2, true, true, new Color(0.58f, 0.44f, 0.94f, 1f)),
            new(TrapType.FireTrap, "fire_trap", "Trampa de Fuego", 75, 2, 14, 0.9f, 1.3f, "iron_ingot", 2, "coal", 2, true, true, new Color(0.96f, 0.44f, 0.18f, 1f)),
            new(TrapType.FrostTrap, "frost_trap", "Trampa Congelante", 75, 2, 10, 0.9f, 1.4f, "stone", 3, "gelatin", 2, true, true, new Color(0.42f, 0.82f, 0.98f, 1f)),
            new(TrapType.Campfire, "campfire", "Hoguera", 90, 1, 5, 2.0f, 4.0f, "wood", 4, "stone", 2, true, true, new Color(1.0f, 0.62f, 0.22f, 1f)),
            new(TrapType.RepairStation, "repair_station", "Estación de Reparación", 150, 4, 8, 3.0f, 5.5f, "wood", 4, "iron_ingot", 3, true, false, new Color(0.36f, 0.78f, 0.62f, 1f))
        };

        private static readonly Dictionary<TrapType, StructureDefinition> ByType = BuildByType();
        private static readonly Dictionary<string, StructureDefinition> ByItemId = BuildByItemId();

        public static IReadOnlyList<StructureDefinition> AllDefinitions => Definitions;

        public static StructureDefinition Get(TrapType type)
        {
            return ByType.TryGetValue(type, out StructureDefinition def) ? def : Definitions[0];
        }

        public static bool TryGetByItemId(string itemId, out StructureDefinition def)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                def = default;
                return false;
            }
            return ByItemId.TryGetValue(itemId, out def);
        }

        public static (int primaryQty, int secondaryQty) GetPartialRefund(TrapType type, int level = 1)
        {
            StructureDefinition def = Get(type);
            int mult = Mathf.Max(1, level);
            int p = Mathf.Max(1, Mathf.FloorToInt(def.PrimaryCostQty * mult * 0.5f));
            int s = def.SecondaryCostQty > 0 ? Mathf.Max(0, Mathf.FloorToInt(def.SecondaryCostQty * mult * 0.5f)) : 0;
            return (p, s);
        }

        private static Dictionary<TrapType, StructureDefinition> BuildByType()
        {
            var map = new Dictionary<TrapType, StructureDefinition>(Definitions.Length);
            for (int i = 0; i < Definitions.Length; i++)
            {
                map[Definitions[i].Type] = Definitions[i];
            }
            return map;
        }

        private static Dictionary<string, StructureDefinition> BuildByItemId()
        {
            var map = new Dictionary<string, StructureDefinition>(Definitions.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Definitions.Length; i++)
            {
                map[Definitions[i].ItemId] = Definitions[i];
            }
            return map;
        }
    }
}
