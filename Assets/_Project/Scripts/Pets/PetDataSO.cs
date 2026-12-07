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

    public enum PetMovementMode
    {
        Ground = 0,
        Flying = 1
    }

    [CreateAssetMenu(menuName = "PixelFrontier/PetData")]
    public class PetDataSO : ScriptableObject
    {
        public string petId;
        public string displayName;
        public string evolvedDisplayName;
        public ItemRarity rarity = ItemRarity.Common;
        public string eggItemId;

        [Header("Visuals, Scale & 2-Frame Animation (v0.7.2)")]
        public Sprite baseSprite;
        public Sprite baseSpriteFrameB;
        public Sprite evolvedSprite;
        public Sprite evolvedSpriteFrameB;
        [Range(0.45f, 1.35f)] public float visualScale = 0.65f;
        public int evolveLevel = 10;
        public float incubationSeconds = 30f;

        [Header("Combat & Movement (Ground vs Flying)")]
        public PetMovementMode movementMode = PetMovementMode.Ground;
        public int baseAttackDamage = 6;
        public float attackInterval = 1.6f;
        public float attackRange = 3.2f;
        public float followSpeed = 6.5f;

        [Header("Passive Bonus")]
        public PetPassiveType passiveType = PetPassiveType.BonusDefense;
        public float passiveValue = 5f;

        public bool IsEvolved(int level) => level >= evolveLevel;

        public float GetEffectiveScale(int level)
        {
            float baseScale = Mathf.Clamp(visualScale > 0.05f ? visualScale : 0.65f, 0.45f, 1.35f);
            return IsEvolved(level) ? baseScale * 1.16f : baseScale;
        }

        public string GetNameForLevel(int level)
        {
            return IsEvolved(level) && !string.IsNullOrEmpty(evolvedDisplayName)
                ? evolvedDisplayName
                : displayName;
        }

        public Sprite GetSpriteForLevel(int level, bool alternateFrame = false)
        {
            if (IsEvolved(level))
            {
                if (alternateFrame && evolvedSpriteFrameB != null) return evolvedSpriteFrameB;
                if (evolvedSprite != null) return evolvedSprite;
            }
            if (alternateFrame && baseSpriteFrameB != null) return baseSpriteFrameB;
            return baseSprite;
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
            string moveTag = movementMode == PetMovementMode.Flying ? "Voladora" : "Terrestre";
            return $"{GetNameForLevel(level)} · Nv.{level} ({xp}/{xpToNext} XP) · {moveTag}\n" +
                   $"Estado: {evoTag}\n" +
                   $"Ataque a enemigos: {atk} DMG cada {attackInterval:0.#}s\n" +
                   $"Bono pasivo: {GetPassiveSummaryForLevel(level)}";
        }
    }
}
