using System;
using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum CropType
    {
        HealingHerb = 0,
        GoldenWheat = 1,
        SweetBerry = 2,
        ManaBlossom = 3,
        Sunroot = 4,
        FrostMint = 5
    }

    public readonly struct CropDefinition
    {
        public CropType Type { get; }
        public string DisplayName { get; }
        public string YieldItemId { get; }
        public float GrowthSeconds { get; }
        public int YieldQuantity { get; }
        public int PetAffinityBonus { get; }

        public CropDefinition(CropType type, string displayName, string yieldItemId, float growthSeconds, int yieldQuantity, int petAffinityBonus)
        {
            Type = type;
            DisplayName = displayName;
            YieldItemId = yieldItemId;
            GrowthSeconds = growthSeconds;
            YieldQuantity = yieldQuantity;
            PetAffinityBonus = petAffinityBonus;
        }
    }

    public sealed class FarmPlotState
    {
        public int PlotIndex;
        public bool HasCrop;
        public CropType Crop;
        public float RemainingSeconds;
        public float TotalSeconds;
        public bool Watered;

        public bool IsReady => HasCrop && RemainingSeconds <= 0f;
        public float Progress => !HasCrop || TotalSeconds <= 0f ? 0f : Mathf.Clamp01(1f - RemainingSeconds / TotalSeconds);
    }

    /// <summary>
    /// Account-wide Town Agriculture system for medicinal herbs, food, and pet treats (Phase 8).
    /// </summary>
    public sealed class FarmingSystem : MonoBehaviour
    {
        public const int MaxFarmPlots = 10;
        public static FarmingSystem Instance { get; private set; }

        private static readonly CropDefinition[] Crops =
        {
            new(CropType.HealingHerb, "Hierba Curativa", "healing_herb", 30f, 2, 5),
            new(CropType.GoldenWheat, "Trigo Dorado", "golden_wheat", 40f, 3, 8),
            new(CropType.SweetBerry, "Baya Dulce", "sweet_berry", 35f, 3, 12),
            new(CropType.ManaBlossom, "Flor de Maná", "mana_blossom", 50f, 2, 10),
            new(CropType.Sunroot, "Raíz Solar", "sunroot", 60f, 2, 14),
            new(CropType.FrostMint, "Menta Gélida", "frost_mint", 55f, 2, 12)
        };

        private readonly FarmPlotState[] _plots = CreateEmptyPlots();

        public static IReadOnlyList<CropDefinition> AllCrops => Crops;
        public int UnlockedPlotCount => TownProgressionSystem.Instance != null
            ? Mathf.Clamp(Mathf.RoundToInt(TownProgressionSystem.Instance.GetBuildingBonus(TownBuildingType.MedicinalGarden)), 2, MaxFarmPlots)
            : 2;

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

        private void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        public static CropDefinition GetCrop(CropType type)
        {
            for (int i = 0; i < Crops.Length; i++)
            {
                if (Crops[i].Type == type) return Crops[i];
            }
            return Crops[0];
        }

        public FarmPlotState GetPlot(int index) => index >= 0 && index < MaxFarmPlots ? _plots[index] : null;

        public bool PlantCrop(int plotIndex, CropType crop)
        {
            if (plotIndex < 0 || plotIndex >= UnlockedPlotCount) return false;
            FarmPlotState plot = _plots[plotIndex];
            if (plot.HasCrop) return false;

            CropDefinition def = GetCrop(crop);
            plot.HasCrop = true;
            plot.Crop = crop;
            plot.TotalSeconds = def.GrowthSeconds;
            plot.RemainingSeconds = def.GrowthSeconds;
            plot.Watered = false;
            PersistPlotsIfLive();
            return true;
        }

        public bool WaterPlot(int plotIndex)
        {
            if (plotIndex < 0 || plotIndex >= UnlockedPlotCount) return false;
            FarmPlotState plot = _plots[plotIndex];
            if (!plot.HasCrop || plot.Watered || plot.IsReady) return false;

            plot.Watered = true;
            plot.RemainingSeconds *= 0.65f;
            PersistPlotsIfLive();
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            for (int i = 0; i < MaxFarmPlots; i++)
            {
                FarmPlotState p = _plots[i];
                if (p.HasCrop && p.RemainingSeconds > 0f)
                {
                    p.RemainingSeconds = Mathf.Max(0f, p.RemainingSeconds - deltaTime);
                }
            }
        }

        public bool IsPlotReady(int plotIndex) => plotIndex >= 0 && plotIndex < MaxFarmPlots && _plots[plotIndex].IsReady;

        public bool HarvestPlot(int plotIndex, InventoryManager inv, ItemDatabaseSO db, out string yieldItemId, out int yieldQty)
        {
            yieldItemId = string.Empty;
            yieldQty = 0;
            if (!IsPlotReady(plotIndex)) return false;

            FarmPlotState plot = _plots[plotIndex];
            CropDefinition def = GetCrop(plot.Crop);
            yieldItemId = def.YieldItemId;
            yieldQty = def.YieldQuantity;

            if (inv != null && db != null)
            {
                ItemDataSO item = db.GetItemById(yieldItemId) ?? (yieldItemId == "healing_herb" ? db.GetItemById("herb") : null);
                if (item != null)
                {
                    int fitCapacity = ComputeAvailableCapacity(inv, item);
                    if (fitCapacity < yieldQty)
                    {
                        if (!Application.isPlaying)
                        {
                            return false;
                        }

                        int remainder = inv.AddItem(item, yieldQty);
                        if (remainder > 0)
                        {
                            GameObject player = GameObject.FindWithTag("Player");
                            Vector3 dropPos = player != null ? player.transform.position : Vector3.zero;
                            PickupItem.SpawnDynamicDrop(item, remainder, dropPos, new Vector2(1.4f, 3.2f), isLocalDropper: true, networkDropId: 0);
                            EventBus.Publish(new CoopToastMessageEvent("Mochila llena: cosecha excedente soltada en el suelo."));
                        }
                    }
                    else
                    {
                        inv.AddItem(item, yieldQty);
                    }
                }
            }

            plot.HasCrop = false;
            plot.RemainingSeconds = 0f;
            plot.TotalSeconds = 0f;
            plot.Watered = false;

            CodexAchievementSystem.Instance?.RecordCropHarvested();
            ExtendedQuestTracker.Instance?.RecordProgress(QuestObjectiveType.HarvestCrops, yieldItemId, 1);
            ExtendedQuestTracker.Instance?.RecordProgress(QuestObjectiveType.WeeklyMilestone, "harvest_fish", 1);
            PersistPlotsIfLive();
            return true;
        }

        private void PersistPlotsIfLive()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                if (Application.isPlaying)
                {
                    GameManager.Instance.SaveGame();
                }
            }
        }

        private static int ComputeAvailableCapacity(InventoryManager inv, ItemDataSO item)
        {
            if (inv == null || item == null) return 0;
            int maxStack = Mathf.Max(1, item.maxStack);
            int capacity = 0;

            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, i);
                if (slot.IsEmpty) capacity += maxStack;
                else if (slot.item != null && slot.item.itemId == item.itemId && slot.quantity < maxStack)
                    capacity += maxStack - slot.quantity;
            }
            for (int i = 0; i < InventoryManager.HotbarSize; i++)
            {
                InventorySlot slot = inv.GetSlot(InventoryContainerType.Hotbar, i);
                if (slot.item != null && slot.item.itemId == item.itemId && slot.quantity < maxStack)
                    capacity += maxStack - slot.quantity;
            }
            return capacity;
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            save.farmPlots ??= new List<FarmPlotSaveData>();
            save.farmPlots.Clear();
            for (int i = 0; i < MaxFarmPlots; i++)
            {
                FarmPlotState p = _plots[i];
                if (!p.HasCrop) continue;
                save.farmPlots.Add(new FarmPlotSaveData
                {
                    plotIndex = i,
                    cropType = (int)p.Crop,
                    remainingSeconds = p.RemainingSeconds,
                    totalSeconds = p.TotalSeconds,
                    watered = p.Watered
                });
            }
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            for (int i = 0; i < MaxFarmPlots; i++)
            {
                _plots[i].HasCrop = false;
                _plots[i].RemainingSeconds = 0f;
                _plots[i].TotalSeconds = 0f;
                _plots[i].Watered = false;
            }

            if (save == null || save.farmPlots == null) return;
            for (int i = 0; i < save.farmPlots.Count; i++)
            {
                FarmPlotSaveData s = save.farmPlots[i];
                if (s.plotIndex < 0 || s.plotIndex >= MaxFarmPlots) continue;
                _plots[s.plotIndex].HasCrop = true;
                _plots[s.plotIndex].Crop = Enum.IsDefined(typeof(CropType), s.cropType) ? (CropType)s.cropType : CropType.HealingHerb;
                _plots[s.plotIndex].RemainingSeconds = Mathf.Max(0f, s.remainingSeconds);
                _plots[s.plotIndex].TotalSeconds = Mathf.Max(1f, s.totalSeconds);
                _plots[s.plotIndex].Watered = s.watered;
            }
        }

        private static FarmPlotState[] CreateEmptyPlots()
        {
            var arr = new FarmPlotState[MaxFarmPlots];
            for (int i = 0; i < MaxFarmPlots; i++) arr[i] = new FarmPlotState { PlotIndex = i };
            return arr;
        }
    }
}
