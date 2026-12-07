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

    /// <summary>
    /// Persistent time-based smelting queue (GDD 6.2: 5 ores + 1 coal -> 1 ingot).
    /// Continues ticking across scenes and persists progress in <see cref="PlayerSaveData"/>.
    /// </summary>
    public sealed class SmeltingSystem : MonoBehaviour
    {
        public static SmeltingSystem Instance { get; private set; }

        [SerializeField] private RecipeDatabaseSO recipeDatabase;

        private readonly List<SmeltingJob> _queue = new();

        public RecipeDatabaseSO RecipeDatabase => recipeDatabase;
        public IReadOnlyList<SmeltingJob> Queue => _queue;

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

        public void InitializeForTests(RecipeDatabaseSO db)
        {
            recipeDatabase = db;
            _queue.Clear();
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

        public void Tick(float deltaTime, InventoryManager inventory)
        {
            if (_queue.Count == 0 || deltaTime <= 0f) return;

            float remainingDt = deltaTime;
            bool changed = false;
            string lastCompletedName = null;

            while (_queue.Count > 0 && remainingDt > 0f)
            {
                SmeltingJob current = _queue[0];
                if (current.RemainingSeconds > remainingDt)
                {
                    current.RemainingSeconds -= remainingDt;
                    remainingDt = 0f;
                    changed = true;
                }
                else
                {
                    remainingDt -= current.RemainingSeconds;
                    current.RemainingSeconds = 0f;
                    _queue.RemoveAt(0);

                    if (inventory != null && current.Recipe != null && current.Recipe.resultItem != null)
                    {
                        int outQty = Mathf.Max(1, current.Recipe.resultQuantity);
                        inventory.AddItem(current.Recipe.resultItem, outQty);
                        lastCompletedName = current.Recipe.resultItem.displayName;
                        EventBus.Publish(new ItemSmeltedEvent(current.Recipe.resultItem.itemId, outQty));
                    }
                    changed = true;
                }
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
            if (save == null || recipeDatabase == null || save.smeltingQueue == null) return;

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
