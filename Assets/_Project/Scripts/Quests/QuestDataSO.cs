using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Quests
{
    public enum QuestCategory
    {
        Tutorial = 0,
        Main = 1,
        Side = 2,
        HuntingContract = 3,
        Gathering = 4,
        Exploration = 5,
        Coop = 6,
        WeeklyChallenge = 7
    }

    public enum QuestObjectiveType
    {
        FirstShelter,
        GelatinHunt,
        ArtOfFurnace,
        ArenaBaptism,
        SurviveNightWithTraps,
        DefeatEnemies = 5,
        DefeatBoss = 6,
        GatherResource = 7,
        ExploreBiome = 8,
        UpgradeBuilding = 9,
        HarvestCrops = 10,
        CatchFish = 11,
        FeedOrLevelPet = 12,
        CoopSessionActivity = 13,
        WeeklyMilestone = 14
    }

    [CreateAssetMenu(menuName = "PixelFrontier/QuestData")]
    public class QuestDataSO : ScriptableObject
    {
        public string questId;
        public int questNumber = 1;
        public QuestCategory category = QuestCategory.Tutorial;
        public string title;
        [TextArea] public string description;
        public QuestObjectiveType objectiveType = QuestObjectiveType.FirstShelter;
        public string targetId = string.Empty;
        public int targetCount = 1;

        [Header("Detailed Guide (v0.7.0)")]
        [TextArea] public string stepByStepGuide;
        [TextArea] public string whereToFindHint;
        public bool requiresSmeltCopperStep;

        [Header("Optional Item Turn-In")]
        public ItemDataSO requiredTurnInItem;
        public int requiredTurnInCount;

        [Header("Rewards")]
        public ItemDataSO[] rewardItems;
        public int[] rewardQuantities;
        public int rewardGold;
        public int rewardSurvivalTokens;
        public int rewardGems;
        public bool unlocksSmelter;
    }
}
