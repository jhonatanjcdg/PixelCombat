using System;
using System.Collections.Generic;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Serializable inventory item entry stored inside <see cref="PlayerSaveData"/>.
    /// </summary>
    [Serializable]
    public struct InventorySlotSaveData
    {
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public struct EquippedSlotSaveData
    {
        public int slotIndex;
        public string itemId;
    }

    [Serializable]
    public struct SmeltingJobSaveData
    {
        public string recipeId;
        public float remainingSeconds;
        public float totalSeconds;
    }

    [Serializable]
    public struct PetSaveData
    {
        public string petId;
        public int level;
        public int xp;
    }

    [Serializable]
    public struct IncubatingEggSaveData
    {
        public string petId;
        public string eggItemId;
        public float remainingSeconds;
        public float totalSeconds;
    }

    [Serializable]
    public struct EquipmentCardSaveData
    {
        public int equipSlotIndex;
        public List<string> cardItemIds;
    }

    [Serializable]
    public struct QuestProgressSaveData
    {
        public string questId;
        public int stepA;
        public int stepB;
        public int stepC;
        public bool completed;
    }

    /// <summary>
    /// Root JSON-serializable player progression DTO compatible with UnityEngine.JsonUtility and IL2CPP.
    /// </summary>
    [Serializable]
    public class PlayerSaveData
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public long lastSavedUtcUnixMs;

        public string heroName = "Adventurer";
        public string heroArchetype = "Vanguard";
        public int level = 1;
        public int experience;

        public int gold;
        public int survivalTokens;
        public int gems;

        public string lastSceneName = "02_TownHub";
        public int highestBiomeUnlocked = 1;
        public int highestSurvivalDay;
        public bool smelterUnlocked;
        public bool secretWallBroken;
        public bool secretChestOpened;

        public List<InventorySlotSaveData> inventory = new();
        public List<InventorySlotSaveData> hotbar = new();
        public List<InventorySlotSaveData> storageVault = new();
        public int unlockedStorageSlots = 24;
        public List<EquippedSlotSaveData> equippedItems = new();
        public List<SmeltingJobSaveData> smeltingQueue = new();
        public long lastSmeltUtcUnixMs;
        public List<string> discoveredRecipeIds = new();
        public List<string> completedQuestIds = new();
        public List<string> activeQuestIds = new();

        // Phase 4: Pets, Socketed Cards, Quest Step Tracking
        public string activePetId = string.Empty;
        public List<PetSaveData> ownedPets = new();
        public List<IncubatingEggSaveData> incubatingEggs = new();
        public long lastHatcheryUtcUnixMs;
        public List<EquipmentCardSaveData> socketedCards = new();
        public List<QuestProgressSaveData> questProgress = new();

        public static PlayerSaveData CreateDefault()
        {
            return new PlayerSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                lastSavedUtcUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                heroName = "Adventurer",
                heroArchetype = "Vanguard",
                level = 1,
                experience = 0,
                gold = 0,
                survivalTokens = 0,
                gems = 0,
                lastSceneName = "02_TownHub",
                highestBiomeUnlocked = 1,
                highestSurvivalDay = 0,
                smelterUnlocked = false,
                secretWallBroken = false,
                secretChestOpened = false,
                inventory = new List<InventorySlotSaveData>(),
                hotbar = new List<InventorySlotSaveData>(),
                storageVault = new List<InventorySlotSaveData>(),
                unlockedStorageSlots = 24,
                equippedItems = new List<EquippedSlotSaveData>(),
                smeltingQueue = new List<SmeltingJobSaveData>(),
                lastSmeltUtcUnixMs = 0,
                discoveredRecipeIds = new List<string>(),
                completedQuestIds = new List<string>(),
                activeQuestIds = new List<string>(),
                activePetId = string.Empty,
                ownedPets = new List<PetSaveData>(),
                incubatingEggs = new List<IncubatingEggSaveData>(),
                lastHatcheryUtcUnixMs = 0,
                socketedCards = new List<EquipmentCardSaveData>(),
                questProgress = new List<QuestProgressSaveData>()
            };
        }
    }
}
