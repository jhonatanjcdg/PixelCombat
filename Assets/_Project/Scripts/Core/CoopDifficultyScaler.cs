using UnityEngine;

namespace PixelFrontier.Core
{
    public readonly struct CoopDifficultyScaleChangedEvent : IGameEvent
    {
        public int ActivePlayerCount { get; }
        public float EnemyHealthMultiplier { get; }

        public CoopDifficultyScaleChangedEvent(int activePlayerCount, float enemyHealthMultiplier)
        {
            ActivePlayerCount = activePlayerCount;
            EnemyHealthMultiplier = enemyHealthMultiplier;
        }
    }

    /// <summary>
    /// Implements GDD §4.2 Co-op difficulty scaling:
    /// Solo (1 player) = 1.0x enemy/boss HP; Co-op (2, 3, or 4 players) = strict 2.0x cap.
    /// Lives in PixelFrontier.Core so EnemyAI/BossAI remain 100% decoupled from NGO/UGS.
    /// </summary>
    public static class CoopDifficultyScaler
    {
        public const int MinPlayers = 1;
        public const int MaxPlayers = 4;
        public const float SoloEnemyHealthMultiplier = 1.0f;
        public const float CoopEnemyHealthMultiplier = 2.0f;

        public static int ActivePlayerCount { get; private set; } = 1;
        public static float CurrentEnemyHealthMultiplier => GetEnemyHealthMultiplier(ActivePlayerCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActivePlayerCount = 1;
        }

        public static float GetEnemyHealthMultiplier(int playerCount)
        {
            int clamped = Mathf.Clamp(playerCount, MinPlayers, MaxPlayers);
            return clamped >= 2 ? CoopEnemyHealthMultiplier : SoloEnemyHealthMultiplier;
        }

        public static int ScaleMaxHP(int baseMaxHp, int playerCount)
        {
            int safeBase = Mathf.Max(1, baseMaxHp);
            return Mathf.Max(1, Mathf.RoundToInt(safeBase * GetEnemyHealthMultiplier(playerCount)));
        }

        public static int ScaleMaxHPForCurrentSession(int baseMaxHp)
        {
            return ScaleMaxHP(baseMaxHp, ActivePlayerCount);
        }

        public static void SetActivePlayerCount(int playerCount)
        {
            int clamped = Mathf.Clamp(playerCount, MinPlayers, MaxPlayers);
            if (ActivePlayerCount == clamped) return;

            ActivePlayerCount = clamped;
            EventBus.Publish(new CoopDifficultyScaleChangedEvent(ActivePlayerCount, CurrentEnemyHealthMultiplier));
        }

        public static void ResetToSolo()
        {
            SetActivePlayerCount(1);
        }
    }
}
