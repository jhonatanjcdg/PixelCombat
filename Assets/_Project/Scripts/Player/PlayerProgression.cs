using System;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Player
{
    /// <summary>
    /// Configurable character progression (Levels 1..60, XP curve, class-scaled base growth,
    /// skill points, and gold rewards per level-up) without making equipment obsolete.
    /// </summary>
    public static class PlayerProgression
    {
        public const int DefaultMaxLevel = 60;
        public const int XpPerNormalEnemy = 25;
        public const int XpPerBoss = 180;
        public const int XpPerQuestCompleted = 120;

        public static int ExplorationKillXp(int level, int recommendedLevel, bool boss)
        {
            // A full route has roughly 20–25 enemies. Scale with actual progress so
            // jumping straight to a late biome cannot award dozens of levels at once.
            int rewardLevel = Mathf.Clamp(level, 1, Mathf.Max(1, recommendedLevel + 2));
            int scaled = Mathf.RoundToInt(GetXpRequiredForNextLevel(rewardLevel) * (boss ? .65f : .10f));
            return Mathf.Max(boss ? XpPerBoss : XpPerNormalEnemy, scaled);
        }

        public static int GetXpRequiredForNextLevel(int level)
        {
            int lv = Mathf.Max(1, level);
            return Mathf.RoundToInt(100f * Mathf.Pow(lv, 1.38f));
        }

        public static void ComputeLevelBonusStats(
            string archetype,
            int level,
            out int bonusHp,
            out int bonusDef,
            out int bonusMp,
            out int bonusAtk)
        {
            int gainedLevels = Mathf.Max(0, level - 1);
            bool isMystic = string.Equals(archetype, "Mystic", StringComparison.OrdinalIgnoreCase);

            if (isMystic)
            {
                bonusHp = gainedLevels * 5;
                bonusDef = gainedLevels / 2;
                bonusMp = gainedLevels * 4;
                bonusAtk = Mathf.RoundToInt(gainedLevels * 0.85f);
            }
            else
            {
                bonusHp = gainedLevels * 8;
                bonusDef = Mathf.RoundToInt(gainedLevels * 0.65f);
                bonusMp = gainedLevels * 2;
                bonusAtk = Mathf.RoundToInt(gainedLevels * 0.75f);
            }
        }

        public static bool AddExperience(
            PlayerSaveData save,
            int amount,
            out int levelsGained,
            int maxLevel = DefaultMaxLevel)
        {
            levelsGained = 0;
            if (save == null || amount <= 0) return false;

            int cap = Mathf.Max(1, maxLevel);
            save.level = Mathf.Clamp(save.level < 1 ? 1 : save.level, 1, cap);
            if (save.level >= cap)
            {
                save.experience = 0;
                return false;
            }

            save.experience = Mathf.Max(0, save.experience) + amount;
            int totalGoldReward = 0;

            while (save.level < cap)
            {
                int needed = GetXpRequiredForNextLevel(save.level);
                if (save.experience < needed) break;

                save.experience -= needed;
                save.level++;
                save.skillPoints++;
                levelsGained++;
                totalGoldReward += 25 * save.level;
            }

            if (save.level >= cap)
            {
                save.experience = 0;
            }

            if (totalGoldReward > 0)
            {
                save.gold += totalGoldReward;
            }

            save.SyncRootToActiveCharacterSlot();

            int nextNeeded = save.level >= cap ? 0 : GetXpRequiredForNextLevel(save.level);
            EventBus.Publish(new PlayerXpChangedEvent(save.level, save.experience, nextNeeded, save.skillPoints));

            if (levelsGained > 0)
            {
                EventBus.Publish(new PlayerLevelUpEvent(save.level, save.skillPoints));
                if (totalGoldReward > 0)
                {
                    EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                }
            }

            return levelsGained > 0;
        }
    }
}
