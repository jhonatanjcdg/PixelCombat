using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Pets
{
    public enum PetPassiveType
    {
        BonusDefense,
        ManaRegenPerSecond,
        BonusAttack,
        GatherBonusPercent
    }

    [CreateAssetMenu(menuName = "PixelFrontier/PetData")]
    public class PetDataSO : ScriptableObject
    {
        public string petId;
        public string displayName;
        public string evolvedDisplayName;
        public ItemRarity rarity = ItemRarity.Common;
        public string eggItemId;

        [Header("Visuals & Evolution")]
        public Sprite baseSprite;
        public Sprite evolvedSprite;
        public int evolveLevel = 10;
        public float incubationSeconds = 30f;

        [Header("Combat & Movement")]
        public int baseAttackDamage = 6;
        public float attackInterval = 1.6f;
        public float attackRange = 3.2f;
        public float followSpeed = 6.5f;

        [Header("Passive Bonus")]
        public PetPassiveType passiveType = PetPassiveType.BonusDefense;
        public float passiveValue = 5f;

        public bool IsEvolved(int level) => level >= evolveLevel;

        public string GetNameForLevel(int level)
        {
            return IsEvolved(level) && !string.IsNullOrEmpty(evolvedDisplayName)
                ? evolvedDisplayName
                : displayName;
        }

        public Sprite GetSpriteForLevel(int level)
        {
            return IsEvolved(level) && evolvedSprite != null ? evolvedSprite : baseSprite;
        }

        public int GetAttackForLevel(int level)
        {
            int lvl = Mathf.Max(1, level);
            return baseAttackDamage + ((lvl - 1) / 2) + (IsEvolved(lvl) ? 4 : 0);
        }

        public float GetPassiveValueForLevel(int level)
        {
            return IsEvolved(level) ? passiveValue * 1.5f : passiveValue;
        }

        public string GetPassiveSummaryForLevel(int level)
        {
            float val = GetPassiveValueForLevel(level);
            return passiveType switch
            {
                PetPassiveType.BonusDefense => $"+{Mathf.RoundToInt(val)} DEF pasiva",
                PetPassiveType.ManaRegenPerSecond => $"+{val:0.#} MP/s regeneración",
                PetPassiveType.BonusAttack => $"+{Mathf.RoundToInt(val)} ATK pasivo",
                PetPassiveType.GatherBonusPercent => $"+{Mathf.RoundToInt(val)}% recolección",
                _ => "Compañero aliado"
            };
        }

        public string GetFullCapabilitySummary(int level, int xp, int xpToNext)
        {
            int atk = GetAttackForLevel(level);
            string evoTag = IsEvolved(level) ? $"Evolucionada (Nv.{evolveLevel}+) [EVO]" : $"Evoluciona en Nv.{evolveLevel}";
            return $"{GetNameForLevel(level)} · Nv.{level} ({xp}/{xpToNext} XP)\n" +
                   $"Estado: {evoTag}\n" +
                   $"Ataque a enemigos: {atk} DMG cada {attackInterval:0.#}s\n" +
                   $"Bono pasivo: {GetPassiveSummaryForLevel(level)}";
        }
    }
}
