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

        public List<InventorySlotSaveData> inventory = new();
        public List<string> discoveredRecipeIds = new();
        public List<string> completedQuestIds = new();
        public List<string> activeQuestIds = new();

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
                inventory = new List<InventorySlotSaveData>(),
                discoveredRecipeIds = new List<string>(),
                completedQuestIds = new List<string>(),
                activeQuestIds = new List<string>()
            };
        }
    }
}
