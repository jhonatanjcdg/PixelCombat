using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum TownBuildingType
    {
        Blacksmith = 0,
        Alchemist = 1,
        Warehouse = 2,
        Hatchery = 3,
        Shop = 4,
        Tavern = 5,
        PlayerHouse = 6,
        TrophyHall = 7,
        ContractBoard = 8,
        MedicinalGarden = 9
    }

    public readonly struct TownBuildingDefinition
    {
        public TownBuildingType Type { get; }
        public string DisplayName { get; }
        public string FunctionSummary { get; }
        public int BaseGoldCost { get; }
        public string PrimaryMatId { get; }
        public int BasePrimaryMatCost { get; }
        public string SecondaryMatId { get; }
        public int BaseSecondaryMatCost { get; }

        public TownBuildingDefinition(
            TownBuildingType type,
            string displayName,
            string functionSummary,
            int baseGoldCost,
            string primaryMatId,
            int basePrimaryMatCost,
            string secondaryMatId,
            int baseSecondaryMatCost)
        {
            Type = type;
            DisplayName = displayName;
            FunctionSummary = functionSummary;
            BaseGoldCost = baseGoldCost;
            PrimaryMatId = primaryMatId;
            BasePrimaryMatCost = basePrimaryMatCost;
            SecondaryMatId = secondaryMatId;
            BaseSecondaryMatCost = baseSecondaryMatCost;
        }
    }

    /// <summary>
    /// Account-wide upgradable Town progression across all 10 buildings (Phase 8).
    /// </summary>
    public sealed class TownProgressionSystem : MonoBehaviour
    {
        public const int MaxBuildingLevel = 5;
        public static TownProgressionSystem Instance { get; private set; }

        private static readonly TownBuildingDefinition[] Definitions =
        {
            new(TownBuildingType.Blacksmith, "Herrería", "Reduce el coste de mejora y fundición.", 150, "wood", 6, "stone", 4),
            new(TownBuildingType.Alchemist, "Alquimista", "Aumenta la potencia de pociones y elixires.", 140, "wood", 4, "gelatin", 4),
            new(TownBuildingType.Warehouse, "Almacén", "Amplía ranuras compartidas del baúl del pueblo.", 160, "wood", 8, "stone", 5),
            new(TownBuildingType.Hatchery, "Incubadora", "Acelera la eclosión de huevos y afinidad.", 150, "wood", 5, "gelatin", 3),
            new(TownBuildingType.Shop, "Tienda", "Descuento en compras y mejores ofertas.", 140, "wood", 5, "stone", 3),
            new(TownBuildingType.Tavern, "Taberna", "Otorga bonos de regeneración al descansar.", 160, "wood", 6, "stone", 4),
            new(TownBuildingType.PlayerHouse, "Casa del Jugador", "Aumenta la recuperación de HP/MP en el pueblo.", 180, "wood", 8, "stone", 6),
            new(TownBuildingType.TrophyHall, "Sala de Trofeos", "Aumenta el oro ganado por trofeos y jefes.", 200, "stone", 8, "iron_ingot", 3),
            new(TownBuildingType.ContractBoard, "Tablón de Contratos", "Desbloquea más contratos y mejores recompensas.", 140, "wood", 6, "stone", 2),
            new(TownBuildingType.MedicinalGarden, "Jardín Medicinal", "Desbloquea parcelas de cultivo (2 por nivel).", 130, "wood", 5, "gelatin", 2)
        };

        private readonly Dictionary<TownBuildingType, int> _levels = new();

        public static IReadOnlyList<TownBuildingDefinition> AllDefinitions => Definitions;

        public event Action<TownBuildingType, int> OnBuildingUpgraded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
            InitializeDefaults();
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void HandleSaveLoaded(SaveLoadedEvent evt)
        {
            LoadFromPlayerData(GameManager.Instance?.CurrentSaveData);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void InitializeDefaults()
        {
            foreach (TownBuildingType t in Enum.GetValues(typeof(TownBuildingType)))
            {
                if (!_levels.ContainsKey(t)) _levels[t] = 1;
            }
        }

        public static TownBuildingDefinition GetDefinition(TownBuildingType type)
        {
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (Definitions[i].Type == type) return Definitions[i];
            }
            return Definitions[0];
        }

        public int GetLevel(TownBuildingType type) => _levels.TryGetValue(type, out int lvl) ? Mathf.Clamp(lvl, 1, MaxBuildingLevel) : 1;

        public static (int gold, int primaryMat, int secondaryMat) GetUpgradeCost(TownBuildingType type, int currentLevel)
        {
            TownBuildingDefinition def = GetDefinition(type);
            int mult = Mathf.Max(1, currentLevel);
            return (def.BaseGoldCost * mult, def.BasePrimaryMatCost * mult, def.BaseSecondaryMatCost * mult);
        }

        public float GetBuildingBonus(TownBuildingType type)
        {
            int lvl = GetLevel(type);
            return type switch
            {
                TownBuildingType.Blacksmith => (lvl - 1) * 0.08f,       // Up to 32% forge cost reduction
                TownBuildingType.Alchemist => 1f + (lvl - 1) * 0.15f,   // Up to 1.6x potion potency
                TownBuildingType.Warehouse => (lvl - 1) * 10f,          // Up to +40 bonus storage slots
                TownBuildingType.Hatchery => 1f + (lvl - 1) * 0.20f,    // Up to 1.8x incubation speed
                TownBuildingType.Shop => (lvl - 1) * 0.05f,             // Up to 20% shop discount
                TownBuildingType.Tavern => (lvl - 1) * 0.10f,           // Up to +40% tavern buff
                TownBuildingType.PlayerHouse => lvl * 4f,               // Up to 20 HP/s town rest
                TownBuildingType.TrophyHall => 1f + (lvl - 1) * 0.08f,  // Up to +32% trophy gold bonus
                TownBuildingType.ContractBoard => 2 + lvl,              // 3..7 active contracts
                TownBuildingType.MedicinalGarden => 2 + (lvl - 1) * 2,  // 2..10 farm plots
                _ => 1f
            };
        }

        public bool TryUpgradeBuilding(TownBuildingType type, PlayerSaveData save, InventoryManager inv, out string message)
        {
            InitializeDefaults();
            int cur = GetLevel(type);
            if (cur >= MaxBuildingLevel)
            {
                message = "Edificio al nivel máximo (Nv.5).";
                return false;
            }

            TownBuildingDefinition def = GetDefinition(type);
            var (goldCost, pCost, sCost) = GetUpgradeCost(type, cur);

            if (save != null && save.gold < goldCost)
            {
                message = $"Necesitas {goldCost} Oro.";
                return false;
            }
            if (inv != null)
            {
                if (pCost > 0 && inv.GetItemCount(def.PrimaryMatId) < pCost)
                {
                    message = $"Faltan {pCost}x {def.PrimaryMatId}.";
                    return false;
                }
                if (sCost > 0 && !string.IsNullOrEmpty(def.SecondaryMatId) && inv.GetItemCount(def.SecondaryMatId) < sCost)
                {
                    message = $"Faltan {sCost}x {def.SecondaryMatId}.";
                    return false;
                }
                if (pCost > 0 && !ConsumeById(inv, def.PrimaryMatId, pCost))
                {
                    message = "Error al consumir material primario.";
                    return false;
                }
                if (sCost > 0 && !string.IsNullOrEmpty(def.SecondaryMatId) && !ConsumeById(inv, def.SecondaryMatId, sCost))
                {
                    message = "Error al consumir material secundario.";
                    return false;
                }
            }

            if (save != null) save.gold -= goldCost;

            int next = cur + 1;
            _levels[type] = next;
            SaveToPlayerData(save);
            RefreshSceneVisuals();
            CodexAchievementSystem.Instance?.RecordBuildingUpgraded();
            PixelFrontier.Quests.ExtendedQuestTracker.Instance?.RecordProgress(PixelFrontier.Quests.QuestObjectiveType.UpgradeBuilding, type.ToString(), 1);
            OnBuildingUpgraded?.Invoke(type, next);

            if (save != null)
            {
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            }
            if (Application.isPlaying && GameManager.Instance != null && (save == null || ReferenceEquals(save, GameManager.Instance.CurrentSaveData)))
            {
                GameManager.Instance.SaveGame();
            }
            message = $"{def.DisplayName} mejorado a Nv.{next}!";
            return true;
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            save.townBuildings ??= new List<TownBuildingSaveData>();
            save.townBuildings.Clear();
            foreach (var kv in _levels)
            {
                save.townBuildings.Add(new TownBuildingSaveData
                {
                    buildingType = (int)kv.Key,
                    level = Mathf.Clamp(kv.Value, 1, MaxBuildingLevel)
                });
            }
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            foreach (TownBuildingType t in Enum.GetValues(typeof(TownBuildingType)))
            {
                _levels[t] = 1;
            }
            if (save == null || save.townBuildings == null) return;
            for (int i = 0; i < save.townBuildings.Count; i++)
            {
                var entry = save.townBuildings[i];
                if (Enum.IsDefined(typeof(TownBuildingType), entry.buildingType))
                {
                    _levels[(TownBuildingType)entry.buildingType] = Mathf.Clamp(entry.level, 1, MaxBuildingLevel);
                }
            }
            RefreshSceneVisuals();
        }

        private void RefreshSceneVisuals()
        {
            var visuals = FindObjectsByType<TownBuildingVisual>();
            for (int i = 0; i < visuals.Length; i++)
            {
                if (visuals[i] != null)
                {
                    visuals[i].ApplyLevelVisual(GetLevel(visuals[i].BuildingType));
                }
            }
        }

        private static bool ConsumeById(InventoryManager inv, string itemId, int quantity)
        {
            int remaining = quantity;
            var containers = new[]
            {
                (InventoryContainerType.Backpack, InventoryManager.BackpackSize),
                (InventoryContainerType.Hotbar, InventoryManager.HotbarSize)
            };
            for (int c = 0; c < containers.Length && remaining > 0; c++)
            {
                var (container, size) = containers[c];
                for (int i = 0; i < size && remaining > 0; i++)
                {
                    InventorySlot slot = inv.GetSlot(container, i);
                    if (slot.IsEmpty || slot.item == null || slot.item.itemId != itemId) continue;
                    int take = Mathf.Min(remaining, slot.quantity);
                    if (inv.RemoveFromSlot(container, i, take)) remaining -= take;
                }
            }
            return remaining <= 0;
        }
    }
}
