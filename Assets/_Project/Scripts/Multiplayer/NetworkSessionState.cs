using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Persistent Host-authoritative session state (spawned with destroyWithScene: false by CoopSessionManager).
    /// Synchronizes ActiveWorldId, ActiveWorldSeed, ActiveSceneName, ActivePlayerCount, Arena & Day/Night clocks,
    /// traps, chests, resource nodes, teammate revives, Late-Join deltas, and Team Wipe returns.
    /// </summary>
    public sealed class NetworkSessionState : NetworkBehaviour
    {
        public static NetworkSessionState Instance { get; private set; }

        [Header("Authoritative World & Session State")]
        public readonly NetworkVariable<FixedString64Bytes> ActiveWorldId = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ActiveWorldSeed = new(
            12345, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString64Bytes> ActiveSceneName = new(
            new FixedString64Bytes("02_TownHub"), NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ActivePlayerCount = new(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> TownPortalOpen = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString64Bytes> OpenPortalName = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        [Header("Authoritative Mode Clocks")]
        public readonly NetworkVariable<float> ArenaRemainingSeconds = new(
            180f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> ArenaBossSpawned = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> ArenaVictory = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> SurvivalDayNumber = new(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> SurvivalIsNight = new(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> SurvivalPhaseRemaining = new(
            120f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private struct PlacedTrapRecord
        {
            public string ItemId;
            public Vector3 Position;
        }

        private readonly HashSet<ulong> _downedClients = new();
        private readonly HashSet<int> _openedChests = new();
        private readonly HashSet<int> _harvestedNodes = new();
        private readonly HashSet<int> _activeDroppedItemIds = new();
        private int _nextDroppedItemId = 1;
        private readonly List<PlacedTrapRecord> _placedTraps = new();
        private bool _teamWipeInProgress;
        private float _teamWipeReturnTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Instance = this;

            ActiveWorldId.OnValueChanged += HandleWorldIdChanged;
            ActiveWorldSeed.OnValueChanged += HandleWorldSeedChanged;
            ActiveSceneName.OnValueChanged += HandleSceneNameChanged;
            ActivePlayerCount.OnValueChanged += HandlePlayerCountChanged;
            TownPortalOpen.OnValueChanged += HandlePortalBoolChanged;
            OpenPortalName.OnValueChanged += HandlePortalNameChanged;

            ArenaRemainingSeconds.OnValueChanged += HandleArenaVarChanged;
            ArenaBossSpawned.OnValueChanged += HandleArenaBoolChanged;
            ArenaVictory.OnValueChanged += HandleArenaBoolChanged;

            SurvivalDayNumber.OnValueChanged += HandleSurvivalIntChanged;
            SurvivalIsNight.OnValueChanged += HandleSurvivalBoolChanged;
            SurvivalPhaseRemaining.OnValueChanged += HandleSurvivalFloatChanged;

            if (IsServer)
            {
                string currentScene = SceneManager.GetActiveScene().name;
                ActiveSceneName.Value = new FixedString64Bytes(currentScene);
                if (WorldSelectionState.SelectedWorld != null)
                {
                    ActiveWorldId.Value = new FixedString64Bytes(WorldSelectionState.SelectedWorld.worldId ?? string.Empty);
                    ActiveWorldSeed.Value = WorldSelectionState.SelectedWorld.defaultSeed;
                }
                int count = NetworkManager.Singleton != null
                    ? Mathf.Clamp(NetworkManager.Singleton.ConnectedClientsIds.Count, 1, CoopDifficultyScaler.MaxPlayers)
                    : 1;
                ActivePlayerCount.Value = count;

                if (NetworkManager.Singleton != null)
                {
                    NetworkManager.Singleton.OnClientDisconnectCallback += HandleServerClientDisconnected;
                    if (NetworkManager.Singleton.SceneManager != null)
                    {
                        NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += HandleSceneLoadEventCompleted;
                    }
                }
            }

            // Push initial synced values into CoopRuntimeBridge immediately (crucial for Late Joiners!)
            PushWorldStateToBridge();
            CoopDifficultyScaler.SetActivePlayerCount(ActivePlayerCount.Value);
            PublishArenaClockToBridge();
            PublishDayNightClockToBridge();

            BindBridgeCallbacks();

            if (!IsServer)
            {
                // Request Late-Join world delta (opened chests, harvested nodes, placed traps) from Host
                RequestLateJoinDeltaServerRpc();
            }
        }

        public override void OnNetworkDespawn()
        {
            ActiveWorldId.OnValueChanged -= HandleWorldIdChanged;
            ActiveWorldSeed.OnValueChanged -= HandleWorldSeedChanged;
            ActiveSceneName.OnValueChanged -= HandleSceneNameChanged;
            ActivePlayerCount.OnValueChanged -= HandlePlayerCountChanged;
            TownPortalOpen.OnValueChanged -= HandlePortalBoolChanged;
            OpenPortalName.OnValueChanged -= HandlePortalNameChanged;

            ArenaRemainingSeconds.OnValueChanged -= HandleArenaVarChanged;
            ArenaBossSpawned.OnValueChanged -= HandleArenaBoolChanged;
            ArenaVictory.OnValueChanged -= HandleArenaBoolChanged;

            SurvivalDayNumber.OnValueChanged -= HandleSurvivalIntChanged;
            SurvivalIsNight.OnValueChanged -= HandleSurvivalBoolChanged;
            SurvivalPhaseRemaining.OnValueChanged -= HandleSurvivalFloatChanged;

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleServerClientDisconnected;
                if (NetworkManager.Singleton.SceneManager != null)
                {
                    NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= HandleSceneLoadEventCompleted;
                }
            }

            UnbindBridgeCallbacks();
            _downedClients.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _teamWipeInProgress = false;

            if (Instance == this) Instance = null;
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsServer || !_teamWipeInProgress) return;

            _teamWipeReturnTimer -= Time.unscaledDeltaTime;
            if (_teamWipeReturnTimer <= 0f)
            {
                _teamWipeInProgress = false;
                _downedClients.Clear();
                HostActivatePortal(string.Empty, 0, "02_TownHub");
            }
        }

        private void BindBridgeCallbacks()
        {
            CoopRuntimeBridge.OnHostSpawnNetworkEnemy = HandleHostSpawnNetworkEnemy;
            CoopRuntimeBridge.OnHostRequestPortalTransition = HostActivatePortal;
            CoopRuntimeBridge.OnHostOpenTownPortal = HostOpenTownPortal;
            CoopRuntimeBridge.OnHostPublishArenaState = HandleHostPublishArenaState;
            CoopRuntimeBridge.OnHostPublishDayNightState = HandleHostPublishDayNightState;
            CoopRuntimeBridge.OnCoopRequestPlaceTrap = HandleCoopRequestPlaceTrap;
            CoopRuntimeBridge.OnCoopRequestOpenChest = HandleCoopRequestOpenChest;
            CoopRuntimeBridge.OnCoopRequestDamageResourceNode = HandleCoopRequestDamageResourceNode;
            CoopRuntimeBridge.OnCoopRequestDropItem = HandleCoopRequestDropItem;
            CoopRuntimeBridge.OnCoopRequestClaimDroppedItem = HandleCoopRequestClaimDroppedItem;
            CoopRuntimeBridge.OnLocalPlayerDownedChanged = HandleLocalPlayerDownedChanged;
            CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta = HandleClientRequestLateJoinDelta;
        }

        private void UnbindBridgeCallbacks()
        {
            if (CoopRuntimeBridge.OnHostSpawnNetworkEnemy == HandleHostSpawnNetworkEnemy) CoopRuntimeBridge.OnHostSpawnNetworkEnemy = null;
            if (CoopRuntimeBridge.OnHostRequestPortalTransition == HostActivatePortal) CoopRuntimeBridge.OnHostRequestPortalTransition = null;
            if (CoopRuntimeBridge.OnHostOpenTownPortal == HostOpenTownPortal) CoopRuntimeBridge.OnHostOpenTownPortal = null;
            if (CoopRuntimeBridge.OnHostPublishArenaState == HandleHostPublishArenaState) CoopRuntimeBridge.OnHostPublishArenaState = null;
            if (CoopRuntimeBridge.OnHostPublishDayNightState == HandleHostPublishDayNightState) CoopRuntimeBridge.OnHostPublishDayNightState = null;
            if (CoopRuntimeBridge.OnCoopRequestPlaceTrap == HandleCoopRequestPlaceTrap) CoopRuntimeBridge.OnCoopRequestPlaceTrap = null;
            if (CoopRuntimeBridge.OnCoopRequestOpenChest == HandleCoopRequestOpenChest) CoopRuntimeBridge.OnCoopRequestOpenChest = null;
            if (CoopRuntimeBridge.OnCoopRequestDamageResourceNode == HandleCoopRequestDamageResourceNode) CoopRuntimeBridge.OnCoopRequestDamageResourceNode = null;
            if (CoopRuntimeBridge.OnCoopRequestDropItem == HandleCoopRequestDropItem) CoopRuntimeBridge.OnCoopRequestDropItem = null;
            if (CoopRuntimeBridge.OnCoopRequestClaimDroppedItem == HandleCoopRequestClaimDroppedItem) CoopRuntimeBridge.OnCoopRequestClaimDroppedItem = null;
            if (CoopRuntimeBridge.OnLocalPlayerDownedChanged == HandleLocalPlayerDownedChanged) CoopRuntimeBridge.OnLocalPlayerDownedChanged = null;
            if (CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta == HandleClientRequestLateJoinDelta) CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta = null;
        }

        private void HandleClientRequestLateJoinDelta()
        {
            if (!IsSpawned || IsServer) return;
            RequestLateJoinDeltaServerRpc();
        }

        public void SetPlayerCountAuthoritative(int playerCount)
        {
            if (!IsServer || !IsSpawned) return;
            ActivePlayerCount.Value = Mathf.Clamp(playerCount, CoopDifficultyScaler.MinPlayers, CoopDifficultyScaler.MaxPlayers);
        }

        /// <summary>
        /// v0.7.1 Independent Co-op Town Portal: Host opens the physical Town Portal without forcing any player to teleport.
        /// Updates NetworkVariables + notifies all players so each teammate enters independently via [E].
        /// </summary>
        public bool HostOpenTownPortal(string worldId, int worldSeed, string sceneName, string displayName)
        {
            if (!IsSpawned || !IsServer || string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            _downedClients.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _teamWipeInProgress = false;

            string safeWorldId = worldId ?? string.Empty;
            int safeSeed = worldSeed != 0 ? worldSeed : 12345;
            string safeDisplay = string.IsNullOrWhiteSpace(displayName) ? sceneName : displayName;
            if (safeDisplay.Length > 58) safeDisplay = safeDisplay.Substring(0, 58);

            ActiveWorldId.Value = new FixedString64Bytes(safeWorldId);
            ActiveWorldSeed.Value = safeSeed;
            ActiveSceneName.Value = new FixedString64Bytes(sceneName);
            OpenPortalName.Value = new FixedString64Bytes(safeDisplay);
            TownPortalOpen.Value = true;

            ArenaRemainingSeconds.Value = 180f;
            ArenaBossSpawned.Value = false;
            ArenaVictory.Value = false;
            SurvivalDayNumber.Value = 1;
            SurvivalIsNight.Value = false;
            SurvivalPhaseRemaining.Value = 120f;

            CoopRuntimeBridge.SetSyncedWorldState(safeWorldId, safeSeed, sceneName, true, safeDisplay);
            BroadcastTownPortalOpenedClientRpc(
                new FixedString64Bytes(safeWorldId),
                safeSeed,
                new FixedString64Bytes(sceneName),
                new FixedString64Bytes(safeDisplay));
            return true;
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastTownPortalOpenedClientRpc(FixedString64Bytes worldId, int worldSeed, FixedString64Bytes sceneName, FixedString64Bytes displayName)
        {
            string label = displayName.ToString();
            CoopRuntimeBridge.SetSyncedWorldState(worldId.ToString(), worldSeed, sceneName.ToString(), true, label);
            EventBus.Publish(new CoopToastMessageEvent($"¡Portal encendido: {label}! Acércate y pulsa [E] para entrar."));
        }

        /// <summary>
        /// Host-only portal activation: updates ActiveWorldId, ActiveWorldSeed, ActiveSceneName FIRST
        /// and notifies all clients via RPC BEFORE calling NGO SceneManager.LoadScene.
        /// </summary>
        public bool HostActivatePortal(string worldId, int worldSeed, string sceneName)
        {
            if (!IsSpawned || !IsServer || NetworkManager.Singleton == null || string.IsNullOrWhiteSpace(sceneName))
            {
                return false;
            }

            // Reset per-scene transient state
            _downedClients.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _teamWipeInProgress = false;

            string safeWorldId = worldId ?? string.Empty;
            int safeSeed = worldSeed != 0 ? worldSeed : 12345;

            ActiveWorldId.Value = new FixedString64Bytes(safeWorldId);
            ActiveWorldSeed.Value = safeSeed;
            ActiveSceneName.Value = new FixedString64Bytes(sceneName);

            ArenaRemainingSeconds.Value = 180f;
            ArenaBossSpawned.Value = false;
            ArenaVictory.Value = false;
            SurvivalDayNumber.Value = 1;
            SurvivalIsNight.Value = false;
            SurvivalPhaseRemaining.Value = 120f;

            CoopRuntimeBridge.SetSyncedWorldState(safeWorldId, safeSeed, sceneName);
            PrePortalSyncClientRpc(new FixedString64Bytes(safeWorldId), safeSeed, new FixedString64Bytes(sceneName));

            NetworkManager.Singleton.SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            return true;
        }

        [Rpc(SendTo.NotServer)]
        private void PrePortalSyncClientRpc(FixedString64Bytes worldId, int worldSeed, FixedString64Bytes sceneName)
        {
            CoopRuntimeBridge.SetSyncedWorldState(worldId.ToString(), worldSeed, sceneName.ToString());
        }

        private GameObject HandleHostSpawnNetworkEnemy(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!IsSpawned || !IsServer || prefab == null) return null;

            GameObject go = Instantiate(prefab, position, rotation);
            if (go.TryGetComponent(out NetworkObject netObj))
            {
                netObj.Spawn(destroyWithScene: true);
            }
            return go;
        }

        private void HandleHostPublishArenaState(float remaining, bool bossSpawned, bool victory)
        {
            if (!IsSpawned || !IsServer) return;
            ArenaRemainingSeconds.Value = remaining;
            ArenaBossSpawned.Value = bossSpawned;
            ArenaVictory.Value = victory;
        }

        private void HandleHostPublishDayNightState(int dayNumber, bool isNight, float remaining)
        {
            if (!IsSpawned || !IsServer) return;
            SurvivalDayNumber.Value = dayNumber;
            SurvivalIsNight.Value = isNight;
            SurvivalPhaseRemaining.Value = remaining;
        }

        // --- Traps, Chests, Resource Nodes ---

        private bool HandleCoopRequestPlaceTrap(string itemId, Vector3 position)
        {
            if (!IsSpawned || string.IsNullOrWhiteSpace(itemId)) return false;
            RequestPlaceTrapServerRpc(new FixedString32Bytes(itemId), position);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestPlaceTrapServerRpc(FixedString32Bytes itemId, Vector3 position)
        {
            string id = itemId.ToString();
            if (string.IsNullOrWhiteSpace(id)) return;
            _placedTraps.Add(new PlacedTrapRecord { ItemId = id, Position = position });
            BroadcastPlaceTrapClientRpc(itemId, position);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastPlaceTrapClientRpc(FixedString32Bytes itemId, Vector3 position)
        {
            CoopRuntimeBridge.OnApplyNetworkTrapPlaced?.Invoke(itemId.ToString(), position);
        }

        private bool HandleCoopRequestOpenChest(int chestIndex)
        {
            if (!IsSpawned || chestIndex < 0) return false;
            RequestOpenChestServerRpc(chestIndex);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestOpenChestServerRpc(int chestIndex)
        {
            if (chestIndex < 0 || !_openedChests.Add(chestIndex))
            {
                return; // Already opened -> prevent duplicate loot!
            }
            BroadcastChestOpenedClientRpc(chestIndex);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastChestOpenedClientRpc(int chestIndex)
        {
            CoopRuntimeBridge.OnApplyNetworkChestOpened?.Invoke(chestIndex);
        }

        private bool HandleCoopRequestDamageResourceNode(int nodeIndex, int attackerAtk, float skillMultiplier)
        {
            if (!IsSpawned || nodeIndex < 0) return false;
            RequestDamageResourceNodeServerRpc(nodeIndex, attackerAtk, skillMultiplier);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDamageResourceNodeServerRpc(int nodeIndex, int attackerAtk, float skillMultiplier)
        {
            if (nodeIndex < 0 || _harvestedNodes.Contains(nodeIndex)) return;

            if (CoopCombatRegistry.TryApplyHostResourceNodeDamage(
                nodeIndex, attackerAtk, skillMultiplier,
                out int newHp, out int maxHp, out int dmg, out bool isCrit, out bool harvested))
            {
                if (harvested) _harvestedNodes.Add(nodeIndex);
                BroadcastResourceNodeSnapshotClientRpc(nodeIndex, newHp, maxHp, dmg, isCrit, harvested);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void BroadcastResourceNodeSnapshotClientRpc(int nodeIndex, int newHp, int maxHp, int dmg, bool isCrit, bool harvested)
        {
            CoopRuntimeBridge.OnApplyNetworkResourceNodeSnapshot?.Invoke(nodeIndex, newHp, maxHp, dmg, isCrit, harvested);
        }

        // --- v0.7.0 Synchronized Co-op Ground Item Drops ---

        private bool HandleCoopRequestDropItem(string itemId, int quantity, Vector3 position, Vector2 velocity)
        {
            if (!IsSpawned || string.IsNullOrWhiteSpace(itemId) || quantity <= 0) return false;
            RequestDropItemServerRpc(new FixedString64Bytes(itemId), quantity, position, velocity);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestDropItemServerRpc(FixedString64Bytes itemId, int quantity, Vector3 position, Vector2 velocity, RpcParams rpcParams = default)
        {
            string id = itemId.ToString();
            if (string.IsNullOrWhiteSpace(id) || quantity <= 0) return;

            int dropId = _nextDroppedItemId++;
            _activeDroppedItemIds.Add(dropId);
            ulong dropperClientId = rpcParams.Receive.SenderClientId;
            BroadcastItemDroppedClientRpc(dropId, itemId, quantity, position, velocity, dropperClientId);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastItemDroppedClientRpc(int dropId, FixedString64Bytes itemId, int quantity, Vector3 position, Vector2 velocity, ulong dropperClientId)
        {
            bool isLocalDropper = NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == dropperClientId;
            CoopRuntimeBridge.OnApplyNetworkItemDropped?.Invoke(dropId, itemId.ToString(), quantity, position, velocity, isLocalDropper);
        }

        private void HandleCoopRequestClaimDroppedItem(int dropId)
        {
            if (!IsSpawned || dropId <= 0) return;
            RequestClaimDroppedItemServerRpc(dropId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestClaimDroppedItemServerRpc(int dropId)
        {
            if (!_activeDroppedItemIds.Remove(dropId)) return;
            BroadcastItemDropClaimedClientRpc(dropId);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastItemDropClaimedClientRpc(int dropId)
        {
            CoopRuntimeBridge.OnApplyNetworkItemDropClaimed?.Invoke(dropId);
        }

        // --- Late Join World Delta Replay ---

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestLateJoinDeltaServerRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            if (senderId == NetworkManager.ServerClientId) return;

            var target = RpcTarget.Single(senderId, RpcTargetUse.Temp);
            SendLateJoinWorldHeaderClientRpc(ActiveWorldId.Value, ActiveWorldSeed.Value, ActiveSceneName.Value, target);

            foreach (int chestIdx in _openedChests)
            {
                SendLateJoinChestOpenedClientRpc(chestIdx, target);
            }
            foreach (int nodeIdx in _harvestedNodes)
            {
                SendLateJoinNodeHarvestedClientRpc(nodeIdx, target);
            }
            for (int i = 0; i < _placedTraps.Count; i++)
            {
                SendLateJoinTrapClientRpc(new FixedString32Bytes(_placedTraps[i].ItemId), _placedTraps[i].Position, target);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinWorldHeaderClientRpc(FixedString64Bytes worldId, int seed, FixedString64Bytes sceneName, RpcParams rpcParams = default)
        {
            CoopRuntimeBridge.SetSyncedWorldState(worldId.ToString(), seed, sceneName.ToString());
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinChestOpenedClientRpc(int chestIndex, RpcParams rpcParams = default)
        {
            CoopCombatRegistry.MarkChestOpenedSilently(chestIndex);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinNodeHarvestedClientRpc(int nodeIndex, RpcParams rpcParams = default)
        {
            CoopCombatRegistry.MarkNodeHarvestedSilently(nodeIndex);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinTrapClientRpc(FixedString32Bytes itemId, Vector3 pos, RpcParams rpcParams = default)
        {
            CoopRuntimeBridge.OnApplyNetworkTrapPlaced?.Invoke(itemId.ToString(), pos);
        }

        // --- Independent Death, Teammate Revive, and Team Wipe ---

        private void HandleLocalPlayerDownedChanged(bool isDowned)
        {
            if (!IsSpawned) return;
            ReportPlayerDownedServerRpc(isDowned);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportPlayerDownedServerRpc(bool isDowned, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (isDowned)
            {
                _downedClients.Add(clientId);
            }
            else
            {
                _downedClients.Remove(clientId);
            }

            EvaluateTeamWipeOnServer();
        }

        public void RequestReviveTeammate(ulong targetClientId, string reviverName)
        {
            if (!IsSpawned) return;
            RequestRevivePlayerServerRpc(targetClientId, new FixedString32Bytes(reviverName ?? "Compañero"));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestRevivePlayerServerRpc(ulong targetClientId, FixedString32Bytes reviverName)
        {
            if (!_downedClients.Contains(targetClientId)) return;
            _downedClients.Remove(targetClientId);
            _teamWipeInProgress = false;
            BroadcastPlayerRevivedClientRpc(targetClientId, reviverName);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastPlayerRevivedClientRpc(ulong targetClientId, FixedString32Bytes reviverName)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClientId == targetClientId)
            {
                EventBus.Publish(new CoopLocalPlayerRevivedEvent(0.5f, reviverName.ToString()));
            }
            else
            {
                EventBus.Publish(new CoopToastMessageEvent($"{reviverName} revivió a un compañero."));
            }
        }

        private void EvaluateTeamWipeOnServer()
        {
            if (!IsServer || _teamWipeInProgress || NetworkManager.Singleton == null) return;

            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene != "03_Exploration" && activeScene != "04_Arena" && activeScene != "05_Survival")
            {
                return;
            }

            int totalConnected = NetworkManager.Singleton.ConnectedClientsIds.Count;
            if (ShouldTriggerTeamWipe(totalConnected, _downedClients.Count))
            {
                _teamWipeInProgress = true;
                _teamWipeReturnTimer = 2.0f;
                BroadcastTeamWipeClientRpc();
            }
        }

        public static bool ShouldTriggerTeamWipe(int connectedPlayerCount, int downedPlayerCount)
        {
            return connectedPlayerCount > 0 && downedPlayerCount >= connectedPlayerCount;
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastTeamWipeClientRpc()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                int penalty = Mathf.RoundToInt(WorldSelectionState.SessionGoldEarned * 0.15f);
                if (penalty > 0)
                {
                    GameManager.Instance.CurrentSaveData.gold = Mathf.Max(0, GameManager.Instance.CurrentSaveData.gold - penalty);
                }
                WorldSelectionState.SessionGoldEarned = 0;
                GameManager.Instance.CurrentSaveData.lastSceneName = "02_TownHub";
                GameManager.Instance.SaveGame();
            }

            EventBus.Publish(new CoopTeamWipeEvent("¡Todo el equipo ha caído! Volviendo juntos al Pueblo (-15% oro de sesión)..."));
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            _downedClients.Remove(clientId);
            int remaining = NetworkManager.Singleton != null
                ? Mathf.Clamp(Mathf.Max(1, NetworkManager.Singleton.ConnectedClientsIds.Count - 1), 1, CoopDifficultyScaler.MaxPlayers)
                : 1;
            ActivePlayerCount.Value = remaining;
            EvaluateTeamWipeOnServer();
        }

        private void HandleSceneLoadEventCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (!IsServer) return;
            ActiveSceneName.Value = new FixedString64Bytes(sceneName);
            _downedClients.Clear();
            _teamWipeInProgress = false;
        }

        // --- NetworkVariable Callbacks ---

        private void HandleWorldIdChanged(FixedString64Bytes prev, FixedString64Bytes curr) => PushWorldStateToBridge();
        private void HandleWorldSeedChanged(int prev, int curr) => PushWorldStateToBridge();
        private void HandleSceneNameChanged(FixedString64Bytes prev, FixedString64Bytes curr) => PushWorldStateToBridge();
        private void HandlePortalBoolChanged(bool prev, bool curr) => PushWorldStateToBridge();
        private void HandlePortalNameChanged(FixedString64Bytes prev, FixedString64Bytes curr) => PushWorldStateToBridge();

        private void PushWorldStateToBridge()
        {
            CoopRuntimeBridge.SetSyncedWorldState(
                ActiveWorldId.Value.ToString(),
                ActiveWorldSeed.Value,
                ActiveSceneName.Value.ToString(),
                TownPortalOpen.Value,
                OpenPortalName.Value.ToString());
        }

        private void HandlePlayerCountChanged(int prev, int curr)
        {
            CoopDifficultyScaler.SetActivePlayerCount(curr);
        }

        private void HandleArenaVarChanged(float prev, float curr) => PublishArenaClockToBridge();
        private void HandleArenaBoolChanged(bool prev, bool curr) => PublishArenaClockToBridge();

        private void PublishArenaClockToBridge()
        {
            EventBus.Publish(new CoopArenaStateSyncedEvent(
                ArenaRemainingSeconds.Value,
                ArenaBossSpawned.Value,
                ArenaVictory.Value));
        }

        private void HandleSurvivalIntChanged(int prev, int curr) => PublishDayNightClockToBridge();
        private void HandleSurvivalBoolChanged(bool prev, bool curr) => PublishDayNightClockToBridge();
        private void HandleSurvivalFloatChanged(float prev, float curr) => PublishDayNightClockToBridge();

        private void PublishDayNightClockToBridge()
        {
            EventBus.Publish(new CoopDayNightStateSyncedEvent(
                SurvivalDayNumber.Value,
                SurvivalIsNight.Value,
                SurvivalPhaseRemaining.Value));
        }

        public static void ApplySimulatedWorldSyncForTests(string worldId, int worldSeed, string sceneName)
        {
            CoopRuntimeBridge.SetSyncedWorldState(worldId, worldSeed, sceneName);
        }
    }
}
