using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    public sealed class SmeltingJob
    {
        public SmeltingRecipeSO Recipe;
        public float RemainingSeconds;
        public float TotalSeconds;

        public float Progress => TotalSeconds > 0f ? Mathf.Clamp01(1f - (RemainingSeconds / TotalSeconds)) : 1f;
    }

    public readonly struct SmelterUpgradeCost
    {
        public readonly int TargetLevel;
        public readonly int GoldCost;
        public readonly string MaterialItemId;
        public readonly string MaterialDisplayName;
        public readonly int MaterialQuantity;

        public SmelterUpgradeCost(int targetLevel, int goldCost, string materialItemId, string materialDisplayName, int materialQuantity)
        {
            TargetLevel = targetLevel;
            GoldCost = goldCost;
            MaterialItemId = materialItemId;
            MaterialDisplayName = materialDisplayName;
            MaterialQuantity = materialQuantity;
        }
    }

    /// <summary>
    /// Persistent time-based smelting queue (GDD 6.2: 5 ores + 1 coal -> 1 ingot)
    /// with 5-level Town Furnace upgrades (speed, parallel queues, double-ingot bonus).
    /// </summary>
    public sealed class SmeltingSystem : MonoBehaviour
    {
        public const int MaxSmelterLevel = 5;

        private static readonly float[] SpeedMultipliers = { 1.0f, 1.35f, 1.75f, 2.25f, 3.0f };
        private static readonly int[] ParallelSlotsByLevel = { 1, 2, 3, 4, 5 };
        private static readonly float[] DoubleIngotChances = { 0f, 0.10f, 0.15f, 0.20f, 0.25f };

        public static SmeltingSystem Instance { get; private set; }

        [SerializeField] private RecipeDatabaseSO recipeDatabase;

        private readonly List<SmeltingJob> _queue = new();
        private readonly List<int> _completedIndices = new();
        private int _smelterLevel = 1;

        public RecipeDatabaseSO RecipeDatabase => recipeDatabase;
        public IReadOnlyList<SmeltingJob> Queue => _queue;
        public int SmelterLevel => _smelterLevel;
        public float SpeedMultiplier => SpeedMultipliers[Mathf.Clamp(_smelterLevel - 1, 0, MaxSmelterLevel - 1)];
        public int MaxParallelSlots => ParallelSlotsByLevel[Mathf.Clamp(_smelterLevel - 1, 0, MaxSmelterLevel - 1)];
        public float DoubleIngotChance => DoubleIngotChances[Mathf.Clamp(_smelterLevel - 1, 0, MaxSmelterLevel - 1)];
        public bool LastCompletionWasDouble { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_queue.Count > 0)
            {
                Tick(Time.deltaTime, InventoryManager.Instance);
            }
        }

        public void InitializeForTests(RecipeDatabaseSO db, int smelterLevel = 1)
        {
            recipeDatabase = db;
            _queue.Clear();
            _smelterLevel = Mathf.Clamp(smelterLevel, 1, MaxSmelterLevel);
            LastCompletionWasDouble = false;
        }

        public void SetSmelterLevelForTests(int level)
        {
            _smelterLevel = Mathf.Clamp(level, 1, MaxSmelterLevel);
            EventBus.Publish(new SmeltingUpdatedEvent());
        }

        public SmelterUpgradeCost? GetNextUpgradeCost()
        {
            return GetUpgradeCostForLevel(_smelterLevel + 1);
        }

        public static SmelterUpgradeCost? GetUpgradeCostForLevel(int targetLevel)
        {
            return targetLevel switch
            {
                2 => new SmelterUpgradeCost(2, 120, "stone", "Piedra", 10),
                3 => new SmelterUpgradeCost(3, 280, "copper_ingot", "Lingote de Cobre", 6),
                4 => new SmelterUpgradeCost(4, 520, "iron_ingot", "Lingote de Hierro", 8),
                5 => new SmelterUpgradeCost(5, 900, "gold_ore", "Mena de Oro", 10),
                _ => null
            };
        }

        public bool CanUpgradeSmelter(PlayerSaveData save, InventoryManager inventory, out string reason)
        {
            if (_smelterLevel >= MaxSmelterLevel)
            {
                reason = "El horno ya está al nivel máximo (5/5).";
                return false;
            }

            SmelterUpgradeCost? costOpt = GetNextUpgradeCost();
            if (!costOpt.HasValue || save == null || inventory == null)
            {
                reason = "Datos no disponibles para mejorar.";
                return false;
            }

            SmelterUpgradeCost cost = costOpt.Value;
            if (save.gold < cost.GoldCost)
            {
                reason = $"Necesitas {cost.GoldCost} Oro (tienes {save.gold}).";
                return false;
            }

            int haveMat = inventory.GetItemCount(cost.MaterialItemId);
            if (haveMat < cost.MaterialQuantity)
            {
                reason = $"Necesitas {cost.MaterialQuantity}x {cost.MaterialDisplayName} (tienes {haveMat}).";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public bool TryUpgradeSmelter(PlayerSaveData save, InventoryManager inventory, out string message)
        {
            if (!CanUpgradeSmelter(save, inventory, out message))
            {
                return false;
            }

            SmelterUpgradeCost cost = GetNextUpgradeCost().Value;
            ItemDataSO matItem = inventory.ItemDatabase != null ? inventory.ItemDatabase.GetItemById(cost.MaterialItemId) : null;
            if (matItem == null || !inventory.RemoveItem(matItem, cost.MaterialQuantity))
            {
                message = $"No se pudo consumir {cost.MaterialDisplayName}.";
                return false;
            }

            save.gold -= cost.GoldCost;
            _smelterLevel = cost.TargetLevel;
            save.smelterLevel = _smelterLevel;
            SaveToPlayerData(save);
            GameManager.Instance?.SaveGame();

            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) VFXManager.Instance?.SpawnSmeltComplete(p.transform.position);

            message = $"¡Horno mejorado a Nivel {_smelterLevel}! Vel. {SpeedMultiplier:0.##}x · {MaxParallelSlots} colas · {Mathf.RoundToInt(DoubleIngotChance * 100)}% doble.";
            EventBus.Publish(new SmeltingUpdatedEvent());
            return true;
        }

        public bool CanStartSmelt(SmeltingRecipeSO recipe, InventoryManager inventory)
        {
            if (recipe == null || inventory == null || recipe.oreItem == null || recipe.coalItem == null || recipe.resultItem == null)
            {
                return false;
            }

            return inventory.GetItemCount(recipe.oreItem) >= recipe.oreQuantity &&
                   inventory.GetItemCount(recipe.coalItem) >= recipe.coalQuantity;
        }

        public bool StartSmelt(SmeltingRecipeSO recipe, InventoryManager inventory)
        {
            if (!CanStartSmelt(recipe, inventory))
            {
                return false;
            }

            if (!inventory.RemoveItem(recipe.oreItem, recipe.oreQuantity)) return false;
            if (!inventory.RemoveItem(recipe.coalItem, recipe.coalQuantity))
            {
                inventory.AddItem(recipe.oreItem, recipe.oreQuantity);
                return false;
            }

            _queue.Add(new SmeltingJob
            {
                Recipe = recipe,
                RemainingSeconds = Mathf.Max(0.1f, recipe.smeltDurationSeconds),
                TotalSeconds = Mathf.Max(0.1f, recipe.smeltDurationSeconds)
            });

            SyncToSaveData();
            EventBus.Publish(new SmeltingUpdatedEvent());
            return true;
        }

        public void Tick(float deltaTime, InventoryManager inventory, Func<float> randomRoll01 = null)
        {
            if (_queue.Count == 0 || deltaTime <= 0f) return;

            float effectiveDt = deltaTime * SpeedMultiplier;
            int activeSlots = Mathf.Min(_queue.Count, MaxParallelSlots);
            bool changed = false;
            string lastCompletedName = null;
            _completedIndices.Clear();

            for (int i = 0; i < activeSlots; i++)
            {
                SmeltingJob job = _queue[i];
                if (job == null)
                {
                    _completedIndices.Add(i);
                    continue;
                }

                job.RemainingSeconds = Mathf.Max(0f, job.RemainingSeconds - effectiveDt);
                changed = true;
                if (job.RemainingSeconds <= 0.0001f)
                {
                    _completedIndices.Add(i);
                }
            }

            // Process completions from highest index down so removal doesn't shift indices
            for (int k = _completedIndices.Count - 1; k >= 0; k--)
            {
                int idx = _completedIndices[k];
                if (idx < 0 || idx >= _queue.Count) continue;
                SmeltingJob completed = _queue[idx];
                _queue.RemoveAt(idx);

                if (inventory != null && completed.Recipe != null && completed.Recipe.resultItem != null)
                {
                    int outQty = Mathf.Max(1, completed.Recipe.resultQuantity);
                    float roll = randomRoll01 != null ? randomRoll01() : UnityEngine.Random.value;
                    bool isDouble = DoubleIngotChance > 0f && roll < DoubleIngotChance;
                    LastCompletionWasDouble = isDouble;
                    if (isDouble)
                    {
                        outQty *= 2;
                    }

                    inventory.AddItem(completed.Recipe.resultItem, outQty);
                    lastCompletedName = isDouble
                        ? $"{completed.Recipe.resultItem.displayName} x{outQty} (DOBLE!)"
                        : completed.Recipe.resultItem.displayName;

                    EventBus.Publish(new ItemSmeltedEvent(completed.Recipe.resultItem.itemId, outQty));
                    GameObject p = GameObject.FindWithTag("Player");
                    if (p != null) VFXManager.Instance?.SpawnSmeltComplete(p.transform.position);
                }
                changed = true;
            }

            if (changed)
            {
                SyncToSaveData();
                EventBus.Publish(new SmeltingUpdatedEvent(lastCompletedName));
            }
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            save.smelterLevel = Mathf.Clamp(_smelterLevel, 1, MaxSmelterLevel);
            save.smeltingQueue.Clear();
            for (int i = 0; i < _queue.Count; i++)
            {
                SmeltingJob job = _queue[i];
                if (job.Recipe == null) continue;
                save.smeltingQueue.Add(new SmeltingJobSaveData
                {
                    recipeId = job.Recipe.recipeId,
                    remainingSeconds = job.RemainingSeconds,
                    totalSeconds = job.TotalSeconds
                });
            }
            save.lastSmeltUtcUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            _queue.Clear();
            if (save == null) return;

            _smelterLevel = Mathf.Clamp(save.smelterLevel < 1 ? 1 : save.smelterLevel, 1, MaxSmelterLevel);
            if (recipeDatabase == null || save.smeltingQueue == null)
            {
                EventBus.Publish(new SmeltingUpdatedEvent());
                return;
            }

            for (int i = 0; i < save.smeltingQueue.Count; i++)
            {
                SmeltingJobSaveData saved = save.smeltingQueue[i];
                SmeltingRecipeSO recipe = recipeDatabase.GetSmeltingRecipeById(saved.recipeId);
                if (recipe != null)
                {
                    _queue.Add(new SmeltingJob
                    {
                        Recipe = recipe,
                        RemainingSeconds = Mathf.Max(0.01f, saved.remainingSeconds),
                        TotalSeconds = Mathf.Max(0.1f, saved.totalSeconds)
                    });
                }
            }

            EventBus.Publish(new SmeltingUpdatedEvent());
        }

        private void SyncToSaveData()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }
    }
}
