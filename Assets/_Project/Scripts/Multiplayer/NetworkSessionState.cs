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

        public struct PlacedStructureRecord
        {
            public int StructureId;
            public int TrapTypeInt;
            public Vector3 Position;
            public Vector2Int Cell;
            public int CurrentHp;
            public int Level;
        }

        private readonly HashSet<ulong> _downedClients = new();
        private readonly Dictionary<ulong, string> _clientScenes = new();
        private readonly Dictionary<string, float> _pendingWipeTimersByScene = new();
        private readonly List<string> _wipeScenesScratch = new();
        private readonly HashSet<int> _openedChests = new();
        private readonly HashSet<int> _harvestedNodes = new();
        private readonly HashSet<int> _activeDroppedItemIds = new();
        private int _nextDroppedItemId = 1;
        private readonly List<PlacedTrapRecord> _placedTraps = new();
        private readonly Dictionary<int, PlacedStructureRecord> _activeStructures = new();
        private readonly Dictionary<Vector2Int, int> _structureIdByCell = new();
        private int _nextServerStructureId = 1;
        private readonly HashSet<int> _rewardedSurvivalDays = new();
        private bool _endZonePortalOpened;
        private float _endZonePortalX;

        public IReadOnlyCollection<PlacedStructureRecord> ActiveStructuresSnapshot => _activeStructures.Values;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            AdventureSession.SendRequest = SendAdventureAction;
            AdventureSession.PublishState = PublishAdventure;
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

            SceneManager.sceneLoaded += HandleLocalSceneLoaded;

            if (IsServer)
            {
                string currentScene = SceneManager.GetActiveScene().name;
                ActiveSceneName.Value = new FixedString64Bytes(currentScene);
                _clientScenes[NetworkManager.ServerClientId] = NormalizeSceneName(currentScene);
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
                    NetworkManager.Singleton.OnClientConnectedCallback += HandleServerClientConnected;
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
                // Report local scene and request Late-Join world delta from Host
                ReportClientSceneServerRpc(new FixedString64Bytes(SceneManager.GetActiveScene().name));
                RequestLateJoinDeltaServerRpc();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (AdventureSession.SendRequest == SendAdventureAction) AdventureSession.SendRequest = null;
            if (AdventureSession.PublishState == PublishAdventure) AdventureSession.PublishState = null;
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

            SceneManager.sceneLoaded -= HandleLocalSceneLoaded;

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= HandleServerClientConnected;
                NetworkManager.Singleton.OnClientDisconnectCallback -= HandleServerClientDisconnected;
                if (NetworkManager.Singleton.SceneManager != null)
                {
                    NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= HandleSceneLoadEventCompleted;
                }
            }

            UnbindBridgeCallbacks();
            _downedClients.Clear();
            _clientScenes.Clear();
            _pendingWipeTimersByScene.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _activeStructures.Clear();
            _structureIdByCell.Clear();
            _nextServerStructureId = 1;
            _rewardedSurvivalDays.Clear();
            _endZonePortalOpened = false;
            _endZonePortalX = 0f;

            if (Instance == this) Instance = null;
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsServer || _pendingWipeTimersByScene.Count == 0) return;

            _wipeScenesScratch.Clear();
            foreach (var kvp in _pendingWipeTimersByScene)
            {
                _wipeScenesScratch.Add(kvp.Key);
            }

            for (int i = 0; i < _wipeScenesScratch.Count; i++)
            {
                string sceneName = _wipeScenesScratch[i];
                if (!_pendingWipeTimersByScene.TryGetValue(sceneName, out float remaining)) continue;
                remaining -= Time.unscaledDeltaTime;
                if (remaining > 0f)
                {
                    _pendingWipeTimersByScene[sceneName] = remaining;
                    continue;
                }

                _pendingWipeTimersByScene.Remove(sceneName);
                ClearDownedClientsInScene(sceneName);
                ReturnWipedSceneToTownClientRpc(new FixedString64Bytes(sceneName));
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
            CoopRuntimeBridge.OnCoopRequestStructureAction = HandleCoopRequestStructureAction;
            CoopRuntimeBridge.OnHostPublishSurvivalEvent = HandleHostPublishSurvivalEvent;
            CoopRuntimeBridge.OnHostPublishSurvivalNightReward = HandleHostPublishSurvivalNightReward;
            CoopRuntimeBridge.OnHostPublishEndZonePortal = HandleHostPublishEndZonePortal;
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
            if (CoopRuntimeBridge.OnCoopRequestStructureAction == HandleCoopRequestStructureAction) CoopRuntimeBridge.OnCoopRequestStructureAction = null;
            if (CoopRuntimeBridge.OnHostPublishSurvivalEvent == HandleHostPublishSurvivalEvent) CoopRuntimeBridge.OnHostPublishSurvivalEvent = null;
            if (CoopRuntimeBridge.OnHostPublishSurvivalNightReward == HandleHostPublishSurvivalNightReward) CoopRuntimeBridge.OnHostPublishSurvivalNightReward = null;
            if (CoopRuntimeBridge.OnHostPublishEndZonePortal == HandleHostPublishEndZonePortal) CoopRuntimeBridge.OnHostPublishEndZonePortal = null;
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
            _pendingWipeTimersByScene.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _activeStructures.Clear();
            _structureIdByCell.Clear();
            _nextServerStructureId = 1;
            _rewardedSurvivalDays.Clear();
            _endZonePortalOpened = false;
            _endZonePortalX = 0f;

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
            _pendingWipeTimersByScene.Clear();
            _openedChests.Clear();
            _harvestedNodes.Clear();
            _activeDroppedItemIds.Clear();
            _placedTraps.Clear();
            _activeStructures.Clear();
            _structureIdByCell.Clear();
            _nextServerStructureId = 1;
            _rewardedSurvivalDays.Clear();
            _endZonePortalOpened = false;
            _endZonePortalX = 0f;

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

        public bool TryValidateServerStructureAction(int actionType, int structureId, Vector3 position)
        {
            return TryProcessServerStructureAction(actionType, structureId, 0, position, -1, 1, out _, out _, out _);
        }

        public bool TryProcessServerStructureAction(
            int actionType,
            int requestedStructureId,
            int trapTypeInt,
            Vector3 position,
            int requestedHp,
            int requestedLevel,
            out int resolvedStructureId,
            out int resolvedHp,
            out int resolvedLevel)
        {
            resolvedStructureId = requestedStructureId;
            resolvedHp = requestedHp;
            resolvedLevel = Mathf.Clamp(requestedLevel, 1, TrapBase.MaxStructureLevel);

            Vector3 snapped = TrapPlacer.SnapToGrid(position);
            Vector2Int cell = TrapPlacer.ToGridCell(snapped);
            int clampedType = Mathf.Clamp(trapTypeInt, 0, 14);
            TrapType kind = (TrapType)clampedType;

            switch (actionType)
            {
                case 0: // Place: server assigns authoritative unique ID and rejects duplicate cells
                    if (_structureIdByCell.ContainsKey(cell) || _activeStructures.Count >= TrapPlacer.MaxActiveStructures)
                    {
                        return false;
                    }

                    int assignedId = _nextServerStructureId++;
                    int baseMaxHp = TrapBase.ComputeMaxHpForLevel(kind, 1);
                    int initialHp = (requestedHp > 0 && requestedHp <= baseMaxHp) ? requestedHp : baseMaxHp;

                    var created = new PlacedStructureRecord
                    {
                        StructureId = assignedId,
                        TrapTypeInt = clampedType,
                        Position = snapped,
                        Cell = cell,
                        CurrentHp = initialHp,
                        Level = 1
                    };
                    _activeStructures[assignedId] = created;
                    _structureIdByCell[cell] = assignedId;

                    resolvedStructureId = assignedId;
                    resolvedHp = initialHp;
                    resolvedLevel = 1;
                    return true;

                case 1: // Repair: preserve current structure level, restore HP up to max for that level
                    if (!TryResolveExistingStructure(requestedStructureId, cell, out PlacedStructureRecord repairTarget))
                    {
                        return false;
                    }

                    int repairMaxHp = TrapBase.ComputeMaxHpForLevel((TrapType)repairTarget.TrapTypeInt, repairTarget.Level);
                    int repairedHp = requestedHp > 0 ? Mathf.Clamp(requestedHp, repairTarget.CurrentHp, repairMaxHp) : repairMaxHp;
                    repairTarget.CurrentHp = repairedHp;
                    _activeStructures[repairTarget.StructureId] = repairTarget;

                    resolvedStructureId = repairTarget.StructureId;
                    resolvedHp = repairedHp;
                    resolvedLevel = repairTarget.Level;
                    return true;

                case 2: // Upgrade: advance authoritative level (max 3) and scale HP
                    if (!TryResolveExistingStructure(requestedStructureId, cell, out PlacedStructureRecord upgradeTarget))
                    {
                        return false;
                    }
                    if (upgradeTarget.Level >= TrapBase.MaxStructureLevel)
                    {
                        return false;
                    }

                    int prevMaxHp = TrapBase.ComputeMaxHpForLevel((TrapType)upgradeTarget.TrapTypeInt, upgradeTarget.Level);
                    int nextLevel = Mathf.Clamp(upgradeTarget.Level + 1, 1, TrapBase.MaxStructureLevel);
                    int nextMaxHp = TrapBase.ComputeMaxHpForLevel((TrapType)upgradeTarget.TrapTypeInt, nextLevel);
                    float hpRatio = prevMaxHp > 0 ? Mathf.Clamp01((float)upgradeTarget.CurrentHp / prevMaxHp) : 1f;
                    int upgradedHp = requestedHp > 0
                        ? Mathf.Clamp(requestedHp, 1, nextMaxHp)
                        : Mathf.Clamp(Mathf.CeilToInt(nextMaxHp * hpRatio), 1, nextMaxHp);

                    upgradeTarget.Level = nextLevel;
                    upgradeTarget.CurrentHp = upgradedHp;
                    _activeStructures[upgradeTarget.StructureId] = upgradeTarget;

                    resolvedStructureId = upgradeTarget.StructureId;
                    resolvedHp = upgradedHp;
                    resolvedLevel = nextLevel;
                    return true;

                case 3: // Dismantle: remove structure cleanly
                    if (!TryResolveExistingStructure(requestedStructureId, cell, out PlacedStructureRecord victim))
                    {
                        return false;
                    }

                    _activeStructures.Remove(victim.StructureId);
                    _structureIdByCell.Remove(victim.Cell);
                    resolvedStructureId = victim.StructureId;
                    resolvedHp = 0;
                    resolvedLevel = victim.Level;
                    return true;

                case 4: // Damage snapshot: preserve level, update or remove if destroyed
                    if (!TryResolveExistingStructure(requestedStructureId, cell, out PlacedStructureRecord dmgTarget))
                    {
                        return false;
                    }

                    int dmgMaxHp = TrapBase.ComputeMaxHpForLevel((TrapType)dmgTarget.TrapTypeInt, dmgTarget.Level);
                    int clampedHp = Mathf.Clamp(requestedHp, 0, dmgMaxHp);
                    if (clampedHp <= 0)
                    {
                        _activeStructures.Remove(dmgTarget.StructureId);
                        _structureIdByCell.Remove(dmgTarget.Cell);
                    }
                    else
                    {
                        dmgTarget.CurrentHp = clampedHp;
                        _activeStructures[dmgTarget.StructureId] = dmgTarget;
                    }

                    resolvedStructureId = dmgTarget.StructureId;
                    resolvedHp = clampedHp;
                    resolvedLevel = dmgTarget.Level;
                    return true;

                default:
                    return false;
            }
        }

        private bool TryResolveExistingStructure(int requestedStructureId, Vector2Int cell, out PlacedStructureRecord record)
        {
            if (requestedStructureId > 0 && _activeStructures.TryGetValue(requestedStructureId, out record))
            {
                return true;
            }
            if (_structureIdByCell.TryGetValue(cell, out int mappedId) && _activeStructures.TryGetValue(mappedId, out record))
            {
                return true;
            }
            record = default;
            return false;
        }

        public bool TryRegisterServerNightReward(int survivedDay)
        {
            return survivedDay > 0 && _rewardedSurvivalDays.Add(survivedDay);
        }

        private bool HandleCoopRequestStructureAction(int actionType, int structureId, int trapTypeInt, Vector3 pos, int hp, int level)
        {
            if (!IsSpawned) return false;
            RequestStructureActionServerRpc(actionType, structureId, trapTypeInt, pos, hp, level);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestStructureActionServerRpc(int actionType, int structureId, int trapTypeInt, Vector3 pos, int hp, int level)
        {
            if (!TryProcessServerStructureAction(
                actionType, structureId, trapTypeInt, pos, hp, level,
                out int resolvedId, out int resolvedHp, out int resolvedLevel))
            {
                return;
            }
            BroadcastStructureActionClientRpc(
                actionType,
                resolvedId,
                Mathf.Clamp(trapTypeInt, 0, 14),
                TrapPlacer.SnapToGrid(pos),
                resolvedHp,
                resolvedLevel);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastStructureActionClientRpc(int actionType, int structureId, int trapTypeInt, Vector3 pos, int hp, int level)
        {
            CoopRuntimeBridge.OnApplyNetworkStructureAction?.Invoke(actionType, structureId, trapTypeInt, pos, hp, level);
        }

        private void SendAdventureAction(int seed, int flag)
        {
            if (IsSpawned) RequestAdventureServerRpc(seed, flag);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestAdventureServerRpc(int seed, int flag, RpcParams rpcParams = default)
        {
            var run = AdventureSession.Current;
            if (run == null || run.Seed != seed || seed != ActiveWorldSeed.Value) return;
            ulong id = rpcParams.Receive.SenderClientId;
            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(id, out var client) ||
                client.PlayerObject == null) return;
            run.Authorize((AdventureFlag)flag, client.PlayerObject.transform.position);
        }

        private void PublishAdventure(int seed, int flags, int curse, int wave)
        {
            if (IsServer && IsSpawned) AdventureClientRpc(seed, flags, curse, wave, false,
                RpcTarget.NotServer);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void AdventureClientRpc(int seed, int flags, int curse, int wave, bool snapshot,
            RpcParams rpcParams = default)
        {
            var run = AdventureSession.Current;
            if (run != null && run.Seed == seed) run.Apply((AdventureFlag)flags, curse, wave, snapshot);
        }

        private void HandleHostPublishEndZonePortal(float portalX)
        {
            if (!IsSpawned || !IsServer) return;
            _endZonePortalOpened = true;
            _endZonePortalX = portalX;
            BroadcastEndZonePortalClientRpc(portalX);
        }

        [Rpc(SendTo.NotServer)]
        private void BroadcastEndZonePortalClientRpc(float portalX)
        {
            CoopRuntimeBridge.OnApplyNetworkEndZonePortal?.Invoke(portalX);
        }

        private void HandleHostPublishSurvivalEvent(int dayNumber, int eventTypeInt)
        {
            if (!IsSpawned || !IsServer) return;
            BroadcastSurvivalEventClientRpc(dayNumber, eventTypeInt);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastSurvivalEventClientRpc(int dayNumber, int eventTypeInt)
        {
            CoopRuntimeBridge.OnApplyNetworkSurvivalEvent?.Invoke(dayNumber, eventTypeInt);
        }

        private void HandleHostPublishSurvivalNightReward(int survivedDay, int tokens, int gold)
        {
            if (!IsSpawned || !IsServer) return;
            if (!TryRegisterServerNightReward(survivedDay)) return;
            BroadcastSurvivalNightRewardClientRpc(survivedDay, tokens, gold);
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastSurvivalNightRewardClientRpc(int survivedDay, int tokens, int gold)
        {
            CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward?.Invoke(survivedDay, tokens, gold);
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
            if (chestIndex < 0 || (AdventureSession.Current != null && !CoopCombatRegistry.CanOpenChest(chestIndex)) ||
                !_openedChests.Add(chestIndex))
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

            var adventure = AdventureSession.Current;
            if (adventure != null)
                AdventureClientRpc(adventure.Seed, (int)adventure.State, adventure.CurseLeft,
                    adventure.WaveLeft, true, target);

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
            foreach (PlacedStructureRecord s in _activeStructures.Values)
            {
                SendLateJoinStructureClientRpc(s.StructureId, s.TrapTypeInt, s.Position, s.CurrentHp, s.Level, target);
            }
            if (_endZonePortalOpened)
            {
                SendLateJoinEndZonePortalClientRpc(_endZonePortalX, target);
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

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinStructureClientRpc(int structureId, int trapTypeInt, Vector3 pos, int hp, int level, RpcParams rpcParams = default)
        {
            CoopRuntimeBridge.OnApplyNetworkStructureAction?.Invoke(0, structureId, trapTypeInt, pos, hp, level);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void SendLateJoinEndZonePortalClientRpc(float portalX, RpcParams rpcParams = default)
        {
            CoopRuntimeBridge.OnApplyNetworkEndZonePortal?.Invoke(portalX);
        }

        // --- Independent Death, Teammate Revive, and Team Wipe ---

        public static bool IsCombatScene(string sceneName)
        {
            return sceneName == "03_Exploration" || sceneName == "04_Arena" || sceneName == "05_Survival";
        }

        private static string NormalizeSceneName(string sceneName)
        {
            return string.IsNullOrWhiteSpace(sceneName) ? "02_TownHub" : sceneName.Trim();
        }

        private void HandleLocalSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsSpawned) return;
            if (IsServer)
            {
                SetClientSceneAuthoritative(NetworkManager.ServerClientId, scene.name);
            }
            else
            {
                ReportClientSceneServerRpc(new FixedString64Bytes(scene.name));
            }
        }

        private void HandleServerClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            if (!_clientScenes.ContainsKey(clientId))
            {
                _clientScenes[clientId] = NormalizeSceneName(ActiveSceneName.Value.ToString());
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportClientSceneServerRpc(FixedString64Bytes sceneName, RpcParams rpcParams = default)
        {
            SetClientSceneAuthoritative(rpcParams.Receive.SenderClientId, sceneName.ToString());
        }

        private void SetClientSceneAuthoritative(ulong clientId, string sceneName)
        {
            string normalized = NormalizeSceneName(sceneName);
            _clientScenes.TryGetValue(clientId, out string prevScene);
            _clientScenes[clientId] = normalized;

            if (!string.Equals(prevScene, normalized, System.StringComparison.Ordinal))
            {
                _downedClients.Remove(clientId);
                if (IsCombatScene(prevScene))
                {
                    EvaluateTeamWipeForScene(prevScene);
                }
            }

            if (IsCombatScene(normalized))
            {
                EvaluateTeamWipeForScene(normalized);
            }
        }

        private void HandleLocalPlayerDownedChanged(bool isDowned)
        {
            if (!IsSpawned) return;
            ReportPlayerDownedServerRpc(isDowned);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void ReportPlayerDownedServerRpc(bool isDowned, RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (!_clientScenes.ContainsKey(clientId))
            {
                _clientScenes[clientId] = NormalizeSceneName(SceneManager.GetActiveScene().name);
            }

            if (isDowned)
            {
                _downedClients.Add(clientId);
            }
            else
            {
                _downedClients.Remove(clientId);
                if (_clientScenes.TryGetValue(clientId, out string scene))
                {
                    _pendingWipeTimersByScene.Remove(scene);
                }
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
            if (_clientScenes.TryGetValue(targetClientId, out string scene))
            {
                _pendingWipeTimersByScene.Remove(scene);
            }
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

        private void EvaluateTeamWipeOnServer(ulong? excludedClientId = null)
        {
            if (!IsServer) return;
            EvaluateTeamWipeForScene("03_Exploration", excludedClientId);
            EvaluateTeamWipeForScene("04_Arena", excludedClientId);
            EvaluateTeamWipeForScene("05_Survival", excludedClientId);
        }

        private bool EvaluateTeamWipeForScene(string sceneName, ulong? excludedClientId = null)
        {
            if (!IsServer || !IsCombatScene(sceneName) || _pendingWipeTimersByScene.ContainsKey(sceneName))
            {
                return false;
            }

            if (ShouldTriggerTeamWipeInScene(sceneName, _clientScenes, _downedClients, excludedClientId))
            {
                _pendingWipeTimersByScene[sceneName] = 2.0f;
                BroadcastTeamWipeForSceneClientRpc(new FixedString64Bytes(sceneName));
                return true;
            }
            return false;
        }

        private void ClearDownedClientsInScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            var toRemove = new List<ulong>();
            foreach (ulong cid in _downedClients)
            {
                if (_clientScenes.TryGetValue(cid, out string s) && string.Equals(s, sceneName, System.StringComparison.Ordinal))
                {
                    toRemove.Add(cid);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                _downedClients.Remove(toRemove[i]);
            }
        }

        public static bool ShouldTriggerTeamWipeInScene(
            string combatSceneName,
            IReadOnlyDictionary<ulong, string> clientScenes,
            ISet<ulong> downedClients,
            ulong? excludedClientId = null)
        {
            if (!IsCombatScene(combatSceneName) || clientScenes == null || downedClients == null)
            {
                return false;
            }

            int playersInScene = 0;
            int downedInScene = 0;
            foreach (var kvp in clientScenes)
            {
                if (excludedClientId.HasValue && kvp.Key == excludedClientId.Value) continue;
                if (!string.Equals(kvp.Value, combatSceneName, System.StringComparison.Ordinal)) continue;

                playersInScene++;
                if (downedClients.Contains(kvp.Key))
                {
                    downedInScene++;
                }
            }

            return ShouldTriggerTeamWipe(playersInScene, downedInScene);
        }

        public static bool ShouldTriggerTeamWipe(int connectedPlayerCount, int downedPlayerCount)
        {
            return connectedPlayerCount > 0 && downedPlayerCount >= connectedPlayerCount;
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastTeamWipeForSceneClientRpc(FixedString64Bytes wipedScene)
        {
            string targetScene = wipedScene.ToString();
            if (!string.Equals(SceneManager.GetActiveScene().name, targetScene, System.StringComparison.Ordinal))
            {
                return;
            }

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

            EventBus.Publish(new CoopTeamWipeEvent("¡Todo el equipo ha caído! Volviendo al Pueblo (-15% oro de sesión)..."));
        }

        [Rpc(SendTo.Everyone)]
        private void ReturnWipedSceneToTownClientRpc(FixedString64Bytes wipedScene)
        {
            string targetScene = wipedScene.ToString();
            if (!string.Equals(SceneManager.GetActiveScene().name, targetScene, System.StringComparison.Ordinal))
            {
                return;
            }

            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene("02_TownHub", useFade: true);
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene("02_TownHub");
            }
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            _clientScenes.TryGetValue(clientId, out string departedScene);
            _downedClients.Remove(clientId);
            _clientScenes.Remove(clientId);

            int remaining = 1;
            if (NetworkManager.Singleton != null)
            {
                int activeOthers = 0;
                var ids = NetworkManager.Singleton.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (ids[i] != clientId) activeOthers++;
                }
                remaining = Mathf.Clamp(Mathf.Max(1, activeOthers), 1, CoopDifficultyScaler.MaxPlayers);
            }
            ActivePlayerCount.Value = remaining;

            if (IsCombatScene(departedScene))
            {
                EvaluateTeamWipeForScene(departedScene, excludedClientId: clientId);
            }
            else
            {
                EvaluateTeamWipeOnServer(excludedClientId: clientId);
            }
        }

        private void HandleSceneLoadEventCompleted(string sceneName, LoadSceneMode loadSceneMode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            if (!IsServer) return;
            string normalized = NormalizeSceneName(sceneName);
            ActiveSceneName.Value = new FixedString64Bytes(normalized);
            if (clientsCompleted != null)
            {
                for (int i = 0; i < clientsCompleted.Count; i++)
                {
                    ulong cid = clientsCompleted[i];
                    _clientScenes[cid] = normalized;
                    _downedClients.Remove(cid);
                }
            }
            _pendingWipeTimersByScene.Remove(normalized);
        }

        public void RegisterClientSceneForTests(ulong clientId, string sceneName)
        {
            _clientScenes[clientId] = NormalizeSceneName(sceneName);
        }

        public void SetClientDownedForTests(ulong clientId, bool isDowned)
        {
            if (isDowned) _downedClients.Add(clientId);
            else _downedClients.Remove(clientId);
        }

        public void RemoveClientForTests(ulong clientId)
        {
            _downedClients.Remove(clientId);
            _clientScenes.Remove(clientId);
        }

        public bool EvaluateTeamWipeForSceneForTests(string sceneName)
        {
            return ShouldTriggerTeamWipeInScene(sceneName, _clientScenes, _downedClients);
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
