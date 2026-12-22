using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using UnityEngine;

namespace PixelFrontier.World
{
    public readonly struct FishDefinition
    {
        public string FishId { get; }
        public string DisplayName { get; }
        public ItemRarity Rarity { get; }
        public int GoldValue { get; }
        public float SweetSpotWidth { get; }

        public FishDefinition(string fishId, string displayName, ItemRarity rarity, int goldValue, float sweetSpotWidth)
        {
            FishId = fishId;
            DisplayName = displayName;
            Rarity = rarity;
            GoldValue = goldValue;
            SweetSpotWidth = sweetSpotWidth;
        }
    }

    /// <summary>
    /// Biome Fishing system with 6 fish across rarities, recipes, and timing minigame (Phase 8).
    /// </summary>
    public sealed class FishingSystem : MonoBehaviour
    {
        public static FishingSystem Instance { get; private set; }

        private static readonly FishDefinition[] FishPool =
        {
            new("fish_sardine", "Sardina de Río", ItemRarity.Common, 15, 0.34f),
            new("fish_trout", "Trucha Plateada", ItemRarity.Uncommon, 30, 0.28f),
            new("fish_golden_carp", "Carpa Dorada", ItemRarity.Rare, 55, 0.22f),
            new("fish_electric_eel", "Anguila Eléctrica", ItemRarity.Epic, 90, 0.18f),
            new("fish_royal_salmon", "Salmón Real", ItemRarity.Legendary, 150, 0.14f),
            new("fish_abyssal", "Pez Abisal Mítico", ItemRarity.Mythic, 300, 0.11f)
        };

        private static readonly string[] FishRecipes =
        {
            "Sopa de Pescado (+40 HP)",
            "Festín del Pescador (+15% ATK temporal)",
            "Galleta de Mascota (+30 XP y +15 Afinidad)"
        };

        public bool IsCasting { get; private set; }
        public float CursorPosition { get; private set; }
        public float SweetSpotMin { get; private set; }
        public float SweetSpotMax { get; private set; }
        public FishDefinition CurrentTargetFish { get; private set; }

        private float _cursorDir = 1f;

        public static IReadOnlyList<FishDefinition> AllFish => FishPool;
        public static IReadOnlyList<string> AllFishRecipes => FishRecipes;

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
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (IsCasting && Application.isPlaying)
            {
                TickMinigame(Time.unscaledDeltaTime);
            }
        }

        public void CancelCast()
        {
            IsCasting = false;
            CursorPosition = 0f;
            _cursorDir = 1f;
        }

        public void StartCast(BiomeIdentityType biome, int seed)
        {
            var rng = new System.Random((seed * 48611) ^ ((int)biome + 17));
            int roll = rng.Next(0, 100);
            int idx = roll < 40 ? 0 : roll < 68 ? 1 : roll < 84 ? 2 : roll < 93 ? 3 : roll < 98 ? 4 : 5;
            CurrentTargetFish = FishPool[idx];

            float width = CurrentTargetFish.SweetSpotWidth;
            float center = 0.25f + (float)rng.NextDouble() * 0.50f;
            SweetSpotMin = Mathf.Clamp01(center - width * 0.5f);
            SweetSpotMax = Mathf.Clamp01(center + width * 0.5f);
            CursorPosition = 0f;
            _cursorDir = 1f;
            IsCasting = true;
        }

        public void SetCursorForTests(float pos) => CursorPosition = Mathf.Clamp01(pos);

        public void TickMinigame(float deltaTime)
        {
            if (!IsCasting || deltaTime <= 0f) return;
            CursorPosition += _cursorDir * deltaTime * 1.15f;
            if (CursorPosition >= 1f)
            {
                CursorPosition = 1f;
                _cursorDir = -1f;
            }
            else if (CursorPosition <= 0f)
            {
                CursorPosition = 0f;
                _cursorDir = 1f;
            }
        }

        public bool AttemptCatch(out FishDefinition caught)
        {
            caught = default;
            if (!IsCasting) return false;
            IsCasting = false;

            if (CursorPosition < SweetSpotMin || CursorPosition > SweetSpotMax)
            {
                return false;
            }

            caught = CurrentTargetFish;

            if (InventoryManager.Instance != null && InventoryManager.Instance.ItemDatabase != null)
            {
                ItemDataSO fishItem = InventoryManager.Instance.ItemDatabase.GetItemById(caught.FishId);
                if (fishItem != null)
                {
                    int rem = InventoryManager.Instance.AddItem(fishItem, 1);
                    if (rem > 0 && Application.isPlaying)
                    {
                        GameObject player = GameObject.FindWithTag("Player");
                        Vector3 dropPos = player != null ? player.transform.position : Vector3.zero;
                        PickupItem.SpawnDynamicDrop(fishItem, rem, dropPos, new Vector2(1.4f, 3.2f), isLocalDropper: true, networkDropId: 0);
                    }
                }
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                save.gold += caught.GoldValue;
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                if (Application.isPlaying)
                {
                    GameManager.Instance.SaveGame();
                }
            }

            CodexAchievementSystem.Instance?.RecordFishCaught(caught.FishId);
            ExtendedQuestTracker.Instance?.RecordProgress(QuestObjectiveType.CatchFish, caught.FishId, 1);
            ExtendedQuestTracker.Instance?.RecordProgress(QuestObjectiveType.WeeklyMilestone, "harvest_fish", 1);
            return true;
        }
    }
}
