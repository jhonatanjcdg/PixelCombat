using System;
using PixelFrontier.Combat;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum GameModeType
    {
        Exploration,
        Arena,
        Survival
    }

    public enum EnemyRarityTier
    {
        Common = 0,
        Uncommon = 1,
        Elite = 2,
        MiniBoss = 3
    }

    public enum WorldRandomEventType
    {
        LostMerchant = 0,
        GuardedChest = 1,
        EnemyInvasion = 2,
        TempBuffShrine = 3,
        RareResourceVein = 4,
        WanderingMiniBoss = 5,
        VillagerRescue = 6,
        SecretRoomPortal = 7
    }

    [Serializable]
    public struct EnemySpawnEntry
    {
        public EnemyDataSO enemyData;
        public EnemyRarityTier tier;
        [Min(0.01f)] public float weight;
        [Range(0, WorldConfigSO.MaxZoneCount - 1)] public int minZone;
        [Range(0, WorldConfigSO.MaxZoneCount - 1)] public int maxZone;
        [Min(0)] public int minGuaranteedCount;
        [Min(1f)] public float eliteHpMultiplier;
        [Min(1f)] public float eliteAtkMultiplier;
    }

    [Serializable]
    public struct RandomEventWeightEntry
    {
        public WorldRandomEventType eventType;
        [Min(0.01f)] public float weight;
    }

    // Per-dungeon overrides. The original EnemyDataSO and prefab remain the defaults for other modes.
    [Serializable]
    public sealed class ExplorationEnemyBalance
    {
        public EnemyDataSO enemy;
        [Min(1)] public int maxHP, attackDamage;
        [Min(0)] public int defense, goldDrop;
        [Range(0, 1)] public float statusApplyChance;
        public GameObject bossDropOverride;
    }

    [CreateAssetMenu(menuName = "PixelFrontier/WorldConfig")]
    public class WorldConfigSO : ScriptableObject
    {
        public string worldId;
        public string displayName;
        public GameModeType mode = GameModeType.Exploration;
        public string sceneName = "03_Exploration";
        public int recommendedLevel = 1;
        public int defaultSeed = 12345;
        public Color ambientColor = Color.white;
        public EnemyDataSO[] enemyPool;
        public GameObject[] resourcePool;
        public GameObject bossPrefab;
        public ExplorationEnemyBalance[] explorationBalance;

        public ExplorationEnemyBalance GetExplorationBalance(EnemyDataSO enemy)
        {
            if (mode != GameModeType.Exploration || enemy == null || explorationBalance == null) return null;
            foreach (var entry in explorationBalance)
                if (entry != null && entry.enemy == enemy) return entry;
            return null;
        }

        [Header("Biome Multi-Layer Parallax Backgrounds (v0.7.1)")]
        public Sprite skyBackgroundSprite;
        public Sprite farParallaxSprite;
        public Sprite midParallaxSprite;

        [Header("Multizone Exploration, Enclosed Arena & Ambience (v0.8.0)")]
        public BiomeAmbienceKind ambienceKind = BiomeAmbienceKind.GrasslandsFireflies;
        public const int MaxZoneCount = 12;
        [Range(1, MaxZoneCount)] public int zoneCount = 4;
        public float zoneWidth = 34f;
        [Range(0f, 1f)] public float endBossSpawnChance = 0.90f;
        public Color arenaWallTint = new(0.54f, 0.58f, 0.66f, 1f);

        [Header("Phase 2: Biome Identity, Weighted Enemies & Random Events")]
        public BiomeIdentityType biomeIdentity = BiomeIdentityType.Grasslands;
        public EnemySpawnEntry[] enemySpawnTable;
        public RandomEventWeightEntry[] randomEventTable;
        public float safeStartHalfWidth = 10f;
        [Min(1)] public int restZoneInterval = 4;
        [Min(1)] public int maxConsecutiveSameEnemy = 2;
        [Min(1f)] public float minEnemyGroupSpacing = 5.0f;
        [Min(1)] public int maxSimultaneousActiveEnemies = 16;
        public bool lockTutorialSeed = false;
    }

    public static class WorldSelectionState
    {
        public static WorldConfigSO SelectedWorld { get; set; }

        // A selection may survive a scene transition. Never use a previous dungeon's
        // rewards or stats for entities spawned in the next scene.
        public static WorldConfigSO ForScene(string sceneName)
        {
            var world = SelectedWorld;
            return world != null && world.sceneName == sceneName ? world : null;
        }
        public static int SessionGoldEarned { get; set; }
        public static int ActiveExpeditionSeed { get; set; }
        public static int ExpeditionCounter { get; set; }

        public static int ResolveExpeditionSeed(WorldConfigSO config, bool tutorialCompleted)
        {
            if (config == null) return 12345;
            if (config.lockTutorialSeed && !tutorialCompleted)
            {
                ActiveExpeditionSeed = config.defaultSeed;
                return ActiveExpeditionSeed;
            }

            ExpeditionCounter++;
            int varied = config.defaultSeed + ExpeditionCounter * 7919;
            if (varied == 0) varied = 12345;
            ActiveExpeditionSeed = varied;
            return varied;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            SelectedWorld = null;
            SessionGoldEarned = 0;
            ActiveExpeditionSeed = 0;
            ExpeditionCounter = 0;
        }
    }
}
