using System;
using UnityEngine;

namespace PixelFrontier.Core
{
    public readonly struct CoopWorldStateSyncedEvent : IGameEvent
    {
        public string WorldId { get; }
        public int WorldSeed { get; }
        public string SceneName { get; }

        public CoopWorldStateSyncedEvent(string worldId, int worldSeed, string sceneName)
        {
            WorldId = worldId ?? string.Empty;
            WorldSeed = worldSeed;
            SceneName = sceneName ?? string.Empty;
        }
    }

    public readonly struct CoopArenaStateSyncedEvent : IGameEvent
    {
        public float RemainingSeconds { get; }
        public bool BossSpawned { get; }
        public bool Victory { get; }

        public CoopArenaStateSyncedEvent(float remainingSeconds, bool bossSpawned, bool victory)
        {
            RemainingSeconds = remainingSeconds;
            BossSpawned = bossSpawned;
            Victory = victory;
        }
    }

    public readonly struct CoopDayNightStateSyncedEvent : IGameEvent
    {
        public int DayNumber { get; }
        public bool IsNight { get; }
        public float PhaseRemainingSeconds { get; }

        public CoopDayNightStateSyncedEvent(int dayNumber, bool isNight, float phaseRemainingSeconds)
        {
            DayNumber = dayNumber;
            IsNight = isNight;
            PhaseRemainingSeconds = phaseRemainingSeconds;
        }
    }

    public readonly struct CoopLocalPlayerRevivedEvent : IGameEvent
    {
        public float HealthFraction { get; }
        public string RevivedByName { get; }

        public CoopLocalPlayerRevivedEvent(float healthFraction, string revivedByName)
        {
            HealthFraction = healthFraction;
            RevivedByName = revivedByName ?? string.Empty;
        }
    }

    public readonly struct CoopTeamWipeEvent : IGameEvent
    {
        public string Message { get; }

        public CoopTeamWipeEvent(string message)
        {
            Message = message ?? string.Empty;
        }
    }

    public readonly struct CoopToastMessageEvent : IGameEvent
    {
        public string Message { get; }

        public CoopToastMessageEvent(string message)
        {
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// Decoupled runtime bridge between offline Core/Gameplay assemblies and PixelFrontier.Multiplayer (NGO + UGS).
    /// When no Co-op session is active, every flag defaults to Solo offline so existing Solo gameplay and tests remain 100% untouched.
    /// </summary>
    public static class CoopRuntimeBridge
    {
        public static bool IsCoopSessionActive { get; private set; }
        public static bool IsHost { get; private set; }
        public static bool IsCoopHost => IsCoopSessionActive && IsHost;
        public static bool IsCoopClient => IsCoopSessionActive && !IsHost;

        /// <summary>
        /// True while PauseMenuUI is open in Co-op so local movement/combat pause WITHOUT freezing Time.timeScale.
        /// </summary>
        public static bool IsLocalInputPaused { get; set; }

        // Authoritative World/Seed & Open Town Portal state synced from Host NetworkSessionState
        public static string ActiveWorldId { get; private set; } = string.Empty;
        public static int ActiveWorldSeed { get; private set; }
        public static string ActiveSceneName { get; private set; } = string.Empty;
        public static bool HasSyncedWorldState { get; private set; }
        public static bool IsTownPortalOpen { get; private set; }
        public static string OpenPortalDisplayName { get; private set; } = string.Empty;

        // Legacy entity-key bridge (kept for fallback) + Direct NetworkObject enemy spawn bridge
        public static Func<int, int, float, float, float, int, bool> OnClientRequestEnemyDamage;
        public static Action<int, int, int, int, bool, bool> OnHostBroadcastEnemyDamage;

        /// <summary>
        /// Host spawns an enemy/boss prefab as an NGO NetworkObject so all clients and late-joiners see identical enemies.
        /// Signature: (prefab, position, rotation) -> spawned GameObject (or null to fall back to Instantiate).
        /// </summary>
        public static Func<GameObject, Vector3, Quaternion, GameObject> OnHostSpawnNetworkEnemy;

        /// <summary>
        /// Host activates portal: updates NetworkSessionState (worldId, seed, scene) BEFORE NGO SceneManager.LoadScene.
        /// Signature: (worldId, worldSeed, sceneName) -> true if handled by NGO.
        /// </summary>
        public static Func<string, int, string, bool> OnHostRequestPortalTransition;

        /// <summary>
        /// v0.7.1 Independent Co-op Town Portal: Host opens the physical Town Portal without forcing any player to teleport.
        /// Each player enters independently when walking up and pressing [E].
        /// Signature: (worldId, worldSeed, sceneName, displayName) -> true if handled by NetworkSessionState.
        /// </summary>
        public static Func<string, int, string, string, bool> OnHostOpenTownPortal;

        /// <summary>
        /// Gameplay layer resolves a WorldConfigSO by worldId (across all 8 worlds) on clients & late-joiners.
        /// </summary>
        public static Action<string> OnClientApplySelectedWorldId;

        // Synchronized Arena & Survival clocks (Host -> NetworkSessionState -> Clients)
        public static Action<float, bool, bool> OnHostPublishArenaState;
        public static Action<int, bool, float> OnHostPublishDayNightState;

        // Synchronized Traps, Loot Chests & Resource Nodes
        public static Func<string, Vector3, bool> OnCoopRequestPlaceTrap;
        public static Action<string, Vector3> OnApplyNetworkTrapPlaced;

        // Phase 7: Survival Structure Lifecycle & Night Events / Rewards Sync
        public static Func<int, int, int, Vector3, int, int, bool> OnCoopRequestStructureAction;
        public static Action<int, int, int, Vector3, int, int> OnApplyNetworkStructureAction;
        public static Action<int, int> OnHostPublishSurvivalEvent;
        public static Action<int, int> OnApplyNetworkSurvivalEvent;
        public static Action<int, int, int> OnHostPublishSurvivalNightReward;
        public static Action<int, int, int> OnApplyNetworkSurvivalNightReward;
        public static Action<float> OnHostPublishEndZonePortal;
        public static Action<float> OnApplyNetworkEndZonePortal;

        public static Func<int, bool> OnCoopRequestOpenChest;
        public static Action<int> OnApplyNetworkChestOpened;

        public static Func<int, int, float, bool> OnCoopRequestDamageResourceNode;
        public static Action<int, int, int, int, bool, bool> OnApplyNetworkResourceNodeSnapshot;

        // v0.7.0: Synchronized Ground Item Drops between Co-op players
        public static Func<string, int, Vector3, Vector2, bool> OnCoopRequestDropItem;
        public static Action<int, string, int, Vector3, Vector2, bool> OnApplyNetworkItemDropped;
        public static Action<int> OnCoopRequestClaimDroppedItem;
        public static Action<int> OnApplyNetworkItemDropClaimed;

        // v0.7.2: Synchronized Player Projectiles & Healing Staff Waves in Co-op
        public static Action<Vector3, Vector2, int, float, int, float, bool, bool, string> OnCoopBroadcastPlayerProjectile;
        public static Action<Vector3, Vector2, int, float, int, float, bool, bool, string> OnApplyNetworkPlayerProjectile;
        public static Action<Vector3, int, float, string, string> OnCoopBroadcastHealingWave;
        public static Action<Vector3, int, float, string, string> OnApplyNetworkHealingWave;

        // Independent Death, Downed/Ghost Revive & Team Wipe
        public static Action<bool> OnLocalPlayerDownedChanged;
        public static Action<string> OnHostTriggerTeamWipeReturn;
        public static Func<bool> OnClientLeaveCoopAndReturnSolo;
        public static Action OnLeaveCoopSessionSilent;
        public static Action OnClientRequestLateJoinWorldDelta;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsCoopSessionActive = false;
            IsHost = false;
            IsLocalInputPaused = false;
            ActiveWorldId = string.Empty;
            ActiveWorldSeed = 0;
            ActiveSceneName = string.Empty;
            HasSyncedWorldState = false;
            IsTownPortalOpen = false;
            OpenPortalDisplayName = string.Empty;

            OnClientRequestEnemyDamage = null;
            OnHostBroadcastEnemyDamage = null;
            OnHostSpawnNetworkEnemy = null;
            OnHostRequestPortalTransition = null;
            OnHostOpenTownPortal = null;
            OnClientApplySelectedWorldId = null;
            OnHostPublishArenaState = null;
            OnHostPublishDayNightState = null;
            OnCoopRequestPlaceTrap = null;
            OnApplyNetworkTrapPlaced = null;
            OnCoopRequestStructureAction = null;
            OnApplyNetworkStructureAction = null;
            OnHostPublishSurvivalEvent = null;
            OnApplyNetworkSurvivalEvent = null;
            OnHostPublishSurvivalNightReward = null;
            OnApplyNetworkSurvivalNightReward = null;
            OnHostPublishEndZonePortal = null;
            OnApplyNetworkEndZonePortal = null;
            OnCoopRequestOpenChest = null;
            OnApplyNetworkChestOpened = null;
            OnCoopRequestDamageResourceNode = null;
            OnApplyNetworkResourceNodeSnapshot = null;
            OnCoopRequestDropItem = null;
            OnApplyNetworkItemDropped = null;
            OnCoopRequestClaimDroppedItem = null;
            OnApplyNetworkItemDropClaimed = null;
            OnCoopBroadcastPlayerProjectile = null;
            OnApplyNetworkPlayerProjectile = null;
            OnCoopBroadcastHealingWave = null;
            OnApplyNetworkHealingWave = null;
            OnLocalPlayerDownedChanged = null;
            OnHostTriggerTeamWipeReturn = null;
            OnClientLeaveCoopAndReturnSolo = null;
            OnLeaveCoopSessionSilent = null;
            OnClientRequestLateJoinWorldDelta = null;
        }

        public static void SetSessionState(bool isCoopActive, bool isHost, int playerCount)
        {
            IsCoopSessionActive = isCoopActive;
            IsHost = isCoopActive && isHost;
            CoopDifficultyScaler.SetActivePlayerCount(isCoopActive ? playerCount : 1);
        }

        public static void SetSyncedWorldState(string worldId, int worldSeed, string sceneName, bool? townPortalOpen = null, string openPortalDisplayName = null)
        {
            ActiveWorldId = worldId ?? string.Empty;
            ActiveWorldSeed = worldSeed;
            ActiveSceneName = sceneName ?? string.Empty;
            HasSyncedWorldState = !string.IsNullOrEmpty(ActiveWorldId) || !string.IsNullOrEmpty(ActiveSceneName);
            if (townPortalOpen.HasValue) IsTownPortalOpen = townPortalOpen.Value;
            if (openPortalDisplayName != null) OpenPortalDisplayName = openPortalDisplayName;

            if (!string.IsNullOrEmpty(ActiveWorldId))
            {
                OnClientApplySelectedWorldId?.Invoke(ActiveWorldId);
            }
            EventBus.Publish(new CoopWorldStateSyncedEvent(ActiveWorldId, ActiveWorldSeed, ActiveSceneName));
        }

        public static void ClearSession()
        {
            IsCoopSessionActive = false;
            IsHost = false;
            IsLocalInputPaused = false;
            ActiveWorldId = string.Empty;
            ActiveWorldSeed = 0;
            ActiveSceneName = string.Empty;
            HasSyncedWorldState = false;
            IsTownPortalOpen = false;
            OpenPortalDisplayName = string.Empty;
            CoopDifficultyScaler.ResetToSolo();
        }
    }
}
