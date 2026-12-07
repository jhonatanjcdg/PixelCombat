using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Quests
{
    public enum QuestObjectiveType
    {
        FirstShelter,
        GelatinHunt,
        ArtOfFurnace,
        ArenaBaptism,
        SurviveNightWithTraps
    }

    [CreateAssetMenu(menuName = "PixelFrontier/QuestData")]
    public class QuestDataSO : ScriptableObject
    {
        public string questId;
        public int questNumber = 1;
        public string title;
        [TextArea] public string description;
        public QuestObjectiveType objectiveType = QuestObjectiveType.FirstShelter;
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
        public bool unlocksSmelter;
    }
}
