using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Multiplayer
{
    public enum CoopSessionState
    {
        OfflineSolo,
        OfflineUnavailable,
        Connecting,
        InRoomHost,
        InRoomClient,
        Error
    }

    public readonly struct CoopPlayerSlotInfo
    {
        public string PlayerId { get; }
        public string DisplayName { get; }
        public string Archetype { get; }
        public bool IsHost { get; }
        public bool IsLocal { get; }
        public string PlayerTag { get; }

        public CoopPlayerSlotInfo(string playerId, string displayName, string archetype, bool isHost, bool isLocal, string playerTag = null)
        {
            PlayerId = playerId ?? string.Empty;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Aventurero" : displayName;
            Archetype = string.IsNullOrWhiteSpace(archetype) ? "Vanguard" : archetype;
            IsHost = isHost;
            IsLocal = isLocal;
            PlayerTag = playerTag ?? string.Empty;
        }
    }

    public readonly struct CoopPublicRoomInfo
    {
        public string LobbyId { get; }
        public string RoomName { get; }
        public string HostName { get; }
        public int PlayerCount { get; }
        public int MaxPlayers { get; }

        public CoopPublicRoomInfo(string lobbyId, string roomName, string hostName, int playerCount, int maxPlayers)
        {
            LobbyId = lobbyId ?? string.Empty;
            RoomName = string.IsNullOrWhiteSpace(roomName) ? "Sala Co-op" : roomName;
            HostName = string.IsNullOrWhiteSpace(hostName) ? "Host" : hostName;
            PlayerCount = playerCount;
            MaxPlayers = maxPlayers;
        }
    }

    public readonly struct CoopSessionStateChangedEvent : IGameEvent
    {
        public CoopSessionState State { get; }
        public string StatusMessage { get; }
        public string RoomCode { get; }
        public int PlayerCount { get; }

        public CoopSessionStateChangedEvent(CoopSessionState state, string statusMessage, string roomCode, int playerCount)
        {
            State = state;
            StatusMessage = statusMessage ?? string.Empty;
            RoomCode = roomCode ?? string.Empty;
            PlayerCount = playerCount;
        }
    }

    /// <summary>
    /// Coordinates up to 4-player online Co-op sessions via UGS Authentication (Anonymous),
    /// UGS Lobby, UGS Relay, and Netcode for GameObjects.
    /// Completely non-blocking and silent when offline or when no Unity Cloud Project ID is linked.
    /// </summary>
    public sealed class CoopSessionManager : MonoBehaviour
    {
        public const int MaxPlayers = CoopDifficultyScaler.MaxPlayers;
        public const string RelayCodeLobbyKey = "relayCode";
        public const string HostNameLobbyKey = "hostName";
        public const string PlayerNameKey = "playerName";
        public const string PlayerArchetypeKey = "archetype";
        public const string PlayerTagKey = "playerTag";

        private const float HeartbeatIntervalSeconds = 15f;
        private const float LobbyPollIntervalSeconds = 2.5f;

        public static CoopSessionManager Instance { get; private set; }

        [Header("NGO References")]
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject combatSyncPrefab;
        [SerializeField] private GameObject sessionStatePrefab;
        [SerializeField] private WorldCatalogSO worldCatalog;

        private readonly List<CoopPlayerSlotInfo> _playerSlots = new(MaxPlayers);
        private readonly List<CoopPublicRoomInfo> _publicRooms = new(10);
        private readonly CoopReconnectionPolicy _reconnectionPolicy = new();

        private Lobby _activeLobby;
        private NetworkCombatSync _spawnedCombatSync;
        private NetworkSessionState _spawnedSessionState;
        private float _heartbeatTimer;
        private float _pollTimer;
        private bool _isBusy;
        private bool _leavingExplicitly;
        private bool _isReconnecting;
        private float _reconnectCountdown;
        private string _reconnectPlayerName = string.Empty;
        private Func<string, string, Task<bool>> _reconnectAttemptOverrideForTests;

        public CoopReconnectionPolicy ReconnectionPolicy => _reconnectionPolicy;
        public bool IsReconnecting => _isReconnecting;
        public float ReconnectCountdownSeconds => _isReconnecting ? Mathf.Max(0f, _reconnectCountdown) : 0f;

        public CoopSessionState State { get; private set; } = CoopSessionState.OfflineSolo;
        public string StatusMessage { get; private set; } = "Modo Solo listo.";
        public string ActiveRoomCode { get; private set; } = string.Empty;
        public string ActiveRoomName { get; private set; } = string.Empty;
        public bool IsRoomPrivate { get; private set; }
        public bool IsInSession => State == CoopSessionState.InRoomHost || State == CoopSessionState.InRoomClient;
        public bool IsHost => State == CoopSessionState.InRoomHost;
        public int ActivePlayerCount => IsInSession ? Mathf.Clamp(Mathf.Max(1, _playerSlots.Count), 1, MaxPlayers) : 1;
        public IReadOnlyList<CoopPlayerSlotInfo> PlayerSlots => _playerSlots;
        public IReadOnlyList<CoopPublicRoomInfo> PublicRooms => _publicRooms;

        public static bool IsCloudProjectConfigured => !string.IsNullOrWhiteSpace(Application.cloudProjectId);
        public static bool HasInternetConnection => Application.internetReachability != NetworkReachability.NotReachable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public static CoopSessionManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            CoopSessionManager existing = FindAnyObjectByType<CoopSessionManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("CoopSessionManager");
            return go.AddComponent<CoopSessionManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            ResolveNetworkManager();
            if (worldCatalog != null && worldCatalog.worlds != null)
            {
                CoopCombatRegistry.RegisterWorlds(worldCatalog.worlds);
            }
            CoopRuntimeBridge.OnClientLeaveCoopAndReturnSolo = HandleClientLeaveCoopAndReturnSolo;
            CoopRuntimeBridge.OnLeaveCoopSessionSilent = HandleLeaveCoopSessionSilent;
            FriendsManager.OnJoinRoomByCodeRequested = JoinRoomByCodeAsync;
            RefreshOfflineAvailabilityStatus();
        }

        private bool HandleClientLeaveCoopAndReturnSolo()
        {
            if (!IsInSession) return false;
            _ = LeaveSessionAsync("Saliste de la sala Co-op. Volviendo al Pueblo en modo Solo.", returnToTownIfInCombatScene: true);
            return true;
        }

        private void HandleLeaveCoopSessionSilent()
        {
            if (!IsInSession && (networkManager == null || !networkManager.IsListening)) return;
            _ = LeaveSessionAsync("Sesión Co-op finalizada.", returnToTownIfInCombatScene: false);
        }

        private void OnDestroy()
        {
            UnhookNetworkCallbacks();
            if (CoopRuntimeBridge.OnClientLeaveCoopAndReturnSolo == HandleClientLeaveCoopAndReturnSolo)
            {
                CoopRuntimeBridge.OnClientLeaveCoopAndReturnSolo = null;
            }
            if (CoopRuntimeBridge.OnLeaveCoopSessionSilent == HandleLeaveCoopSessionSilent)
            {
                CoopRuntimeBridge.OnLeaveCoopSessionSilent = null;
            }
            if (FriendsManager.OnJoinRoomByCodeRequested == JoinRoomByCodeAsync)
            {
                FriendsManager.OnJoinRoomByCodeRequested = null;
            }
            if (Instance == this)
            {
                CoopRuntimeBridge.ClearSession();
                Instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_isReconnecting && !_leavingExplicitly && !_isBusy)
            {
                _reconnectCountdown -= Time.unscaledDeltaTime;
                if (_reconnectCountdown <= 0f)
                {
                    _ = ExecuteReconnectAttemptAsync();
                }
                return;
            }

            if (_activeLobby == null || _isBusy)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (IsHost)
            {
                _heartbeatTimer -= dt;
                if (_heartbeatTimer <= 0f)
                {
                    _heartbeatTimer = HeartbeatIntervalSeconds;
                    _ = SendHeartbeatSafeAsync(_activeLobby.Id);
                }
            }

            _pollTimer -= dt;
            if (_pollTimer <= 0f)
            {
                _pollTimer = LobbyPollIntervalSeconds;
                _ = PollActiveLobbySafeAsync(_activeLobby.Id);
            }
        }

        public static string NormalizeRoomCode(string rawCode)
        {
            if (string.IsNullOrWhiteSpace(rawCode)) return string.Empty;
            string cleaned = rawCode.Trim().ToUpperInvariant().Replace(" ", string.Empty).Replace("-", string.Empty);
            return cleaned.Length > 8 ? cleaned.Substring(0, 8) : cleaned;
        }

        public string GetAvailabilityExplanation()
        {
            if (!IsCloudProjectConfigured)
            {
                return "Co-op Online requiere vincular un Unity Project ID en Project Settings > Services.\nMientras tanto, el modo Solo funciona 100% offline.";
            }
            if (!HasInternetConnection)
            {
                return "Sin conexión a internet. El modo Solo sigue funcionando sin conexión.";
            }
            return "Servicios Online listos (hasta 4 jugadores vía Lobby + Relay).";
        }

        private void RefreshOfflineAvailabilityStatus()
        {
            if (!IsCloudProjectConfigured || !HasInternetConnection)
            {
                SetState(CoopSessionState.OfflineUnavailable, GetAvailabilityExplanation());
            }
            else
            {
                SetState(CoopSessionState.OfflineSolo, GetAvailabilityExplanation());
            }
        }

        private async Task<(bool Ok, string Message)> EnsureUgsReadyAsync()
        {
            if (!IsCloudProjectConfigured)
            {
                return (false, GetAvailabilityExplanation());
            }
            if (!HasInternetConnection)
            {
                return (false, GetAvailabilityExplanation());
            }

            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                return (AuthenticationService.Instance.IsSignedIn, string.Empty);
            }
            catch (AuthenticationException ex)
            {
                return (false, $"Autenticación UGS falló ({ex.ErrorCode}). Verifica tu Project ID en Unity Dashboard.");
            }
            catch (RequestFailedException ex)
            {
                return (false, $"No se pudo conectar a Unity Gaming Services ({ex.ErrorCode}).");
            }
            catch (Exception ex)
            {
                return (false, $"Error inicializando servicios online: {ex.Message}");
            }
        }

        public async Task<bool> CreateRoomAsync(string roomName, bool isPrivate, string playerDisplayName)
        {
            if (_isBusy) return false;
            if (!IsCloudProjectConfigured || !HasInternetConnection)
            {
                SetState(CoopSessionState.OfflineUnavailable, GetAvailabilityExplanation());
                return false;
            }

            _isBusy = true;
            SetState(CoopSessionState.Connecting, "Creando sala Co-op y asignando Relay...");

            try
            {
                var (ok, err) = await EnsureUgsReadyAsync();
                if (!ok)
                {
                    SetState(CoopSessionState.OfflineUnavailable, err);
                    return false;
                }

                ResolveNetworkManager();
                if (networkManager == null)
                {
                    SetState(CoopSessionState.Error, "NetworkManager no configurado en la escena.");
                    return false;
                }

                if (networkManager.IsListening)
                {
                    networkManager.Shutdown();
                }

                // 1. Allocate Unity Relay for up to 3 remote clients (+1 host = 4 players)
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
                string relayJoinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                UnityTransport transport = networkManager.GetComponent<UnityTransport>();
                if (transport == null)
                {
                    SetState(CoopSessionState.Error, "UnityTransport faltante en NetworkManager.");
                    return false;
                }

                RelayServerData relayData = BuildHostRelayServerData(allocation);
                transport.SetRelayServerData(relayData);

                // 2. Create UGS Lobby storing Relay Join Code
                string safeName = string.IsNullOrWhiteSpace(roomName) ? "Sala Pixel Frontier" : roomName.Trim();
                string safePlayer = ResolvePlayerName(playerDisplayName);
                string arch = ResolveLocalArchetype();

                var options = new CreateLobbyOptions
                {
                    IsPrivate = isPrivate,
                    Player = CreateLobbyPlayer(safePlayer, arch),
                    Data = new Dictionary<string, DataObject>
                    {
                        { RelayCodeLobbyKey, new DataObject(DataObject.VisibilityOptions.Member, relayJoinCode) },
                        { HostNameLobbyKey, new DataObject(DataObject.VisibilityOptions.Public, safePlayer) }
                    }
                };

                _activeLobby = await LobbyService.Instance.CreateLobbyAsync(safeName, MaxPlayers, options);
                ActiveRoomName = _activeLobby.Name;
                ActiveRoomCode = !string.IsNullOrEmpty(_activeLobby.LobbyCode) ? _activeLobby.LobbyCode : relayJoinCode;
                IsRoomPrivate = isPrivate;

                // 3. Start NGO Host & spawn persistent NetworkCombatSync
                HookNetworkCallbacks();
                if (!networkManager.StartHost())
                {
                    await CleanupLobbySafeAsync();
                    SetState(CoopSessionState.Error, "No se pudo iniciar el servidor local (Host).");
                    return false;
                }

                SpawnCombatSyncIfHost();
                SpawnSessionStateIfHost();
                SyncSlotsFromLobby(_activeLobby);
                _heartbeatTimer = HeartbeatIntervalSeconds;
                _pollTimer = LobbyPollIntervalSeconds;

                CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: true, playerCount: ActivePlayerCount);
                SetState(CoopSessionState.InRoomHost, $"Sala creada · Código: {ActiveRoomCode} ({(isPrivate ? "Privada" : "Pública")})");
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.RecordProgress(
                    PixelFrontier.Quests.QuestObjectiveType.CoopSessionActivity, "session", 1);
                _ = EnsureFriendsPresencePublishedAsync();
                return true;
            }
            catch (LobbyServiceException ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"Lobby no disponible ({ex.Reason}): {ex.Message}");
                return false;
            }
            catch (RelayServiceException ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"Relay no disponible ({ex.Reason}): {ex.Message}");
                return false;
            }
            catch (Exception ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"Error al crear sala Co-op: {ex.Message}");
                return false;
            }
            finally
            {
                _isBusy = false;
            }
        }

        public async Task<bool> JoinRoomByCodeAsync(string rawCode, string playerDisplayName)
        {
            if (_isBusy) return false;
            string code = NormalizeRoomCode(rawCode);
            if (code.Length < 4)
            {
                SetState(State, "Ingresa un código de sala válido (6 caracteres).");
                return false;
            }
            if (!IsCloudProjectConfigured || !HasInternetConnection)
            {
                SetState(CoopSessionState.OfflineUnavailable, GetAvailabilityExplanation());
                return false;
            }

            _isBusy = true;
            SetState(CoopSessionState.Connecting, $"Uniéndose a la sala {code}...");

            try
            {
                var (ok, err) = await EnsureUgsReadyAsync();
                if (!ok)
                {
                    SetState(CoopSessionState.OfflineUnavailable, err);
                    return false;
                }

                var joinOptions = new JoinLobbyByCodeOptions
                {
                    Player = CreateLobbyPlayer(ResolvePlayerName(playerDisplayName), ResolveLocalArchetype())
                };

                _activeLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(code, joinOptions);
                return await ConnectClientToActiveLobbyAsync();
            }
            catch (LobbyServiceException ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"No se pudo unir con el código {code} ({ex.Reason}).");
                return false;
            }
            catch (Exception ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"Error al unirse a la sala: {ex.Message}");
                return false;
            }
            finally
            {
                _isBusy = false;
            }
        }

        public async Task<bool> JoinPublicRoomAsync(string lobbyId, string playerDisplayName)
        {
            if (_isBusy || string.IsNullOrWhiteSpace(lobbyId)) return false;
            if (!IsCloudProjectConfigured || !HasInternetConnection)
            {
                SetState(CoopSessionState.OfflineUnavailable, GetAvailabilityExplanation());
                return false;
            }

            _isBusy = true;
            SetState(CoopSessionState.Connecting, "Conectando a la sala pública...");

            try
            {
                var (ok, err) = await EnsureUgsReadyAsync();
                if (!ok)
                {
                    SetState(CoopSessionState.OfflineUnavailable, err);
                    return false;
                }

                var options = new JoinLobbyByIdOptions
                {
                    Player = CreateLobbyPlayer(ResolvePlayerName(playerDisplayName), ResolveLocalArchetype())
                };

                _activeLobby = await LobbyService.Instance.JoinLobbyByIdAsync(lobbyId, options);
                return await ConnectClientToActiveLobbyAsync();
            }
            catch (Exception ex)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, $"No se pudo entrar a la sala: {ex.Message}");
                return false;
            }
            finally
            {
                _isBusy = false;
            }
        }

        public async Task<IReadOnlyList<CoopPublicRoomInfo>> RefreshPublicRoomsAsync()
        {
            _publicRooms.Clear();
            if (!IsCloudProjectConfigured || !HasInternetConnection)
            {
                SetState(CoopSessionState.OfflineUnavailable, GetAvailabilityExplanation());
                return _publicRooms;
            }

            var (ok, err) = await EnsureUgsReadyAsync();
            if (!ok)
            {
                SetState(CoopSessionState.OfflineUnavailable, err);
                return _publicRooms;
            }

            try
            {
                var queryOptions = new QueryLobbiesOptions
                {
                    Count = 10,
                    Filters = new List<QueryFilter>
                    {
                        new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT)
                    }
                };

                QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(queryOptions);
                if (response?.Results != null)
                {
                    for (int i = 0; i < response.Results.Count; i++)
                    {
                        Lobby lob = response.Results[i];
                        string hostName = lob.Data != null && lob.Data.TryGetValue(HostNameLobbyKey, out DataObject hObj)
                            ? hObj.Value
                            : "Host";
                        int count = lob.Players != null ? lob.Players.Count : 1;
                        _publicRooms.Add(new CoopPublicRoomInfo(lob.Id, lob.Name, hostName, count, lob.MaxPlayers));
                    }
                }

                string msg = _publicRooms.Count > 0
                    ? $"Se encontraron {_publicRooms.Count} sala(s) pública(s)."
                    : "No hay salas públicas disponibles. ¡Crea una nueva!";
                SetState(IsInSession ? State : CoopSessionState.OfflineSolo, msg);
            }
            catch (Exception ex)
            {
                SetState(IsInSession ? State : CoopSessionState.Error, $"Error consultando salas: {ex.Message}");
            }

            return _publicRooms;
        }

        public bool StartCoopAdventureFromMenu()
        {
            if (!IsHost || networkManager == null || !networkManager.IsHost)
            {
                return false;
            }

            string activeScene = SceneManager.GetActiveScene().name;
            if (activeScene == "01_MainMenu")
            {
                if (GameManager.Instance != null)
                {
                    if (!GameManager.Instance.HasExistingSave())
                    {
                        GameManager.Instance.StartNewGame("Vanguard");
                    }
                    else
                    {
                        GameManager.Instance.LoadGame();
                    }
                    GameManager.Instance.SetState(GameState.TownHub);
                }

                networkManager.SceneManager.LoadScene("02_TownHub", LoadSceneMode.Single);
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.RecordProgress(
                    PixelFrontier.Quests.QuestObjectiveType.CoopSessionActivity, "session", 1);
                return true;
            }

            return true;
        }

        public async Task LeaveSessionAsync(string customMessage = null, bool returnToTownIfInCombatScene = false)
        {
            if (_leavingExplicitly) return;
            _leavingExplicitly = true;
            _isReconnecting = false;
            _reconnectCountdown = 0f;
            _reconnectionPolicy.Reset();

            try
            {
                UnhookNetworkCallbacks();
                if (networkManager != null && networkManager.IsListening)
                {
                    networkManager.Shutdown();
                }

                await CleanupLobbySafeAsync();

                _playerSlots.Clear();
                ActiveRoomCode = string.Empty;
                ActiveRoomName = string.Empty;
                _spawnedCombatSync = null;
                _spawnedSessionState = null;
                Time.timeScale = 1f;
                CoopRuntimeBridge.ClearSession();
                GameManager.Instance?.SaveGame();

                string finalMsg = string.IsNullOrWhiteSpace(customMessage)
                    ? "Saliste de la sala Co-op. Modo Solo restaurado."
                    : customMessage;
                SetState(IsCloudProjectConfigured && HasInternetConnection ? CoopSessionState.OfflineSolo : CoopSessionState.OfflineUnavailable, finalMsg);

                if (returnToTownIfInCombatScene && Application.isPlaying)
                {
                    string scene = SceneManager.GetActiveScene().name;
                    if (scene == "03_Exploration" || scene == "04_Arena" || scene == "05_Survival")
                    {
                        Time.timeScale = 1f;
                        if (SceneLoader.Instance != null)
                        {
                            SceneLoader.Instance.LoadScene("02_TownHub", useFade: true);
                        }
                        else
                        {
                            SceneManager.LoadScene("02_TownHub");
                        }
                    }
                }
            }
            finally
            {
                _leavingExplicitly = false;
            }
        }

        private async Task<bool> ConnectClientToActiveLobbyAsync()
        {
            if (_activeLobby == null) return false;

            ResolveNetworkManager();
            if (networkManager == null)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, "NetworkManager no disponible.");
                return false;
            }

            if (_activeLobby.Data == null ||
                !_activeLobby.Data.TryGetValue(RelayCodeLobbyKey, out DataObject relayObj) ||
                string.IsNullOrWhiteSpace(relayObj.Value))
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, "La sala no contiene código de conexión Relay.");
                return false;
            }

            JoinAllocation joinAlloc = await RelayService.Instance.JoinAllocationAsync(relayObj.Value);
            UnityTransport transport = networkManager.GetComponent<UnityTransport>();
            if (transport == null)
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, "UnityTransport faltante en NetworkManager.");
                return false;
            }

            RelayServerData relayData = BuildClientRelayServerData(joinAlloc);
            transport.SetRelayServerData(relayData);

            ActiveRoomName = _activeLobby.Name;
            ActiveRoomCode = !string.IsNullOrEmpty(_activeLobby.LobbyCode) ? _activeLobby.LobbyCode : relayObj.Value;
            IsRoomPrivate = _activeLobby.IsPrivate;
            _reconnectPlayerName = ResolvePlayerName(null);
            _reconnectionPolicy.SetActiveRoomCode(ActiveRoomCode);
            _reconnectionPolicy.RecordReconnectSuccess();
            _isReconnecting = false;
            _reconnectCountdown = 0f;

            if (networkManager.IsListening)
            {
                networkManager.Shutdown();
            }

            HookNetworkCallbacks();
            if (!networkManager.StartClient())
            {
                await CleanupLobbySafeAsync();
                SetState(CoopSessionState.Error, "No se pudo conectar como cliente al Host.");
                return false;
            }

            SyncSlotsFromLobby(_activeLobby);
            _pollTimer = LobbyPollIntervalSeconds;

            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: ActivePlayerCount);
            SetState(CoopSessionState.InRoomClient, $"Conectado a la sala {ActiveRoomName} ({ActiveRoomCode})");
            PixelFrontier.Quests.ExtendedQuestTracker.Instance?.RecordProgress(
                PixelFrontier.Quests.QuestObjectiveType.CoopSessionActivity, "session", 1);
            _ = EnsureFriendsPresencePublishedAsync();
            return true;
        }

        private void SpawnSessionStateIfHost()
        {
            if (networkManager == null || !networkManager.IsServer || sessionStatePrefab == null) return;
            if (_spawnedSessionState != null && _spawnedSessionState.IsSpawned) return;

            GameObject obj = Instantiate(sessionStatePrefab);
            if (obj.TryGetComponent(out NetworkObject netObj))
            {
                netObj.Spawn(destroyWithScene: false);
                _spawnedSessionState = obj.GetComponent<NetworkSessionState>();
                _spawnedSessionState?.SetPlayerCountAuthoritative(ActivePlayerCount);
            }
        }

        private void SpawnCombatSyncIfHost()
        {
            if (networkManager == null || !networkManager.IsServer || combatSyncPrefab == null) return;
            if (_spawnedCombatSync != null && _spawnedCombatSync.IsSpawned) return;

            GameObject obj = Instantiate(combatSyncPrefab);
            if (obj.TryGetComponent(out NetworkObject netObj))
            {
                netObj.Spawn(destroyWithScene: false);
                _spawnedCombatSync = obj.GetComponent<NetworkCombatSync>();
                _spawnedCombatSync?.UpdateSyncedPlayerCount(ActivePlayerCount);
            }
        }

        private void HookNetworkCallbacks()
        {
            if (networkManager == null) return;
            UnhookNetworkCallbacks();
            networkManager.OnClientConnectedCallback += HandleNetworkClientConnected;
            networkManager.OnClientDisconnectCallback += HandleNetworkClientDisconnected;
            networkManager.OnTransportFailure += HandleTransportFailure;
        }

        private void UnhookNetworkCallbacks()
        {
            if (networkManager == null) return;
            networkManager.OnClientConnectedCallback -= HandleNetworkClientConnected;
            networkManager.OnClientDisconnectCallback -= HandleNetworkClientDisconnected;
            networkManager.OnTransportFailure -= HandleTransportFailure;
        }

        private void HandleNetworkClientConnected(ulong clientId)
        {
            if (networkManager == null || !IsInSession) return;
            if (networkManager.IsServer)
            {
                int connectedCount = Mathf.Clamp(networkManager.ConnectedClientsIds.Count, 1, MaxPlayers);
                CoopRuntimeBridge.SetSessionState(true, true, connectedCount);
                _spawnedCombatSync?.UpdateSyncedPlayerCount(connectedCount);
                _spawnedSessionState?.SetPlayerCountAuthoritative(connectedCount);
            }
            else if (clientId == networkManager.LocalClientId)
            {
                _reconnectionPolicy.RecordReconnectSuccess();
                _isReconnecting = false;
                _reconnectCountdown = 0f;
            }
            PublishStateChanged();
        }

        private void HandleNetworkClientDisconnected(ulong clientId)
        {
            if (_leavingExplicitly || networkManager == null) return;

            // If we are a client and disconnected transiently, try exponential backoff reconnection before falling back to Solo.
            if (!networkManager.IsServer && (clientId == networkManager.LocalClientId || clientId == NetworkManager.ServerClientId))
            {
                if (_isReconnecting) return;
                TryScheduleClientReconnect("El anfitrión cerró la sala o se perdió la conexión. Regresando al modo Solo.");
                return;
            }

            if (networkManager.IsServer)
            {
                int activeOthers = 0;
                var ids = networkManager.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (ids[i] != clientId) activeOthers++;
                }
                int remaining = Mathf.Clamp(Mathf.Max(1, activeOthers), 1, MaxPlayers);
                CoopRuntimeBridge.SetSessionState(true, true, remaining);
                _spawnedCombatSync?.UpdateSyncedPlayerCount(remaining);
                _spawnedSessionState?.SetPlayerCountAuthoritative(remaining);
                PublishStateChanged();
            }
        }

        private void HandleTransportFailure()
        {
            if (_leavingExplicitly) return;
            if (!IsHost)
            {
                if (_isReconnecting) return;
                TryScheduleClientReconnect("Error de red en la sesión Co-op. Regresando al modo Solo.");
                return;
            }
            _ = LeaveSessionAsync("Error de red en la sesión Co-op. Regresando al modo Solo.", returnToTownIfInCombatScene: true);
        }

        private void TryScheduleClientReconnect(string fallbackFailureMessage)
        {
            string roomCode = !string.IsNullOrEmpty(ActiveRoomCode) ? ActiveRoomCode : _reconnectionPolicy.LastRoomCode;
            if (string.IsNullOrEmpty(roomCode))
            {
                _isReconnecting = false;
                _ = LeaveSessionAsync(fallbackFailureMessage, returnToTownIfInCombatScene: true);
                return;
            }

            float backoff = _reconnectionPolicy.RecordDisconnect(roomCode);
            if (backoff < 0f)
            {
                _isReconnecting = false;
                _reconnectionPolicy.Reset();
                _ = LeaveSessionAsync(
                    $"No se pudo reconectar a la sala {roomCode} tras {CoopReconnectionPolicy.MaxAttempts} intentos. Regresando al Pueblo en modo Solo.",
                    returnToTownIfInCombatScene: true);
                return;
            }

            _isReconnecting = true;
            _reconnectCountdown = backoff;

            UnhookNetworkCallbacks();
            if (networkManager != null && networkManager.IsListening)
            {
                networkManager.Shutdown();
            }
            _activeLobby = null;

            string msg = $"Conexión perdida. Reintentando ({_reconnectionPolicy.AttemptCount}/{CoopReconnectionPolicy.MaxAttempts}) en {backoff:0.0}s...";
            SetState(CoopSessionState.Connecting, msg);
            EventBus.Publish(new CoopToastMessageEvent(msg));
        }

        private async Task<bool> ExecuteReconnectAttemptAsync()
        {
            if (!_isReconnecting || _leavingExplicitly || _isBusy) return false;

            string roomCode = _reconnectionPolicy.LastRoomCode;
            if (string.IsNullOrEmpty(roomCode))
            {
                _isReconnecting = false;
                await LeaveSessionAsync("Se perdió el código de sala. Regresando al modo Solo.", returnToTownIfInCombatScene: true);
                return false;
            }

            _isReconnecting = false;
            string playerName = !string.IsNullOrWhiteSpace(_reconnectPlayerName) ? _reconnectPlayerName : ResolvePlayerName(null);
            bool ok = false;
            try
            {
                ok = _reconnectAttemptOverrideForTests != null
                    ? await _reconnectAttemptOverrideForTests(roomCode, playerName)
                    : await JoinRoomByCodeAsync(roomCode, playerName);
            }
            catch
            {
                ok = false;
            }

            if (ok)
            {
                _reconnectionPolicy.RecordReconnectSuccess();
                _reconnectCountdown = 0f;
                EventBus.Publish(new CoopToastMessageEvent($"¡Reconectado a la sala {roomCode}!"));
                CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta?.Invoke();
                return true;
            }

            TryScheduleClientReconnect($"No se pudo reconectar a la sala {roomCode}. Regresando al modo Solo.");
            return false;
        }

        public void SetReconnectAttemptOverrideForTests(Func<string, string, Task<bool>> handler)
        {
            _reconnectAttemptOverrideForTests = handler;
        }

        public void TriggerTransientDisconnectForTests(string reason = null)
        {
            TryScheduleClientReconnect(string.IsNullOrWhiteSpace(reason) ? "Desconexión transitoria de prueba." : reason);
        }

        public Task<bool> ExecuteReconnectAttemptForTestsAsync()
        {
            return ExecuteReconnectAttemptAsync();
        }

        private async Task SendHeartbeatSafeAsync(string lobbyId)
        {
            try
            {
                await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);
            }
            catch
            {
                // Ignore transient heartbeat failures; poll handles room loss cleanly.
            }
        }

        private async Task PollActiveLobbySafeAsync(string lobbyId)
        {
            try
            {
                Lobby refreshed = await LobbyService.Instance.GetLobbyAsync(lobbyId);
                if (refreshed != null)
                {
                    _activeLobby = refreshed;
                    SyncSlotsFromLobby(refreshed);
                    if (IsInSession)
                    {
                        int count = Mathf.Max(ActivePlayerCount, networkManager != null && networkManager.IsServer ? networkManager.ConnectedClientsIds.Count : ActivePlayerCount);
                        CoopRuntimeBridge.SetSessionState(true, IsHost, count);
                        if (IsHost)
                        {
                            _spawnedCombatSync?.UpdateSyncedPlayerCount(count);
                            _spawnedSessionState?.SetPlayerCountAuthoritative(count);
                        }
                        PublishStateChanged();
                    }
                }
            }
            catch (LobbyServiceException ex) when (ex.Reason == LobbyExceptionReason.LobbyNotFound)
            {
                if (!IsHost && !_leavingExplicitly)
                {
                    await LeaveSessionAsync("La sala fue cerrada por el anfitrión. Modo Solo restaurado.", returnToTownIfInCombatScene: true);
                }
            }
            catch
            {
                // Ignore transient poll errors.
            }
        }

        private async Task CleanupLobbySafeAsync()
        {
            if (_activeLobby == null) return;
            string lobbyId = _activeLobby.Id;
            string hostId = _activeLobby.HostId;
            _activeLobby = null;

            try
            {
                if (AuthenticationService.Instance.IsSignedIn)
                {
                    string myId = AuthenticationService.Instance.PlayerId;
                    if (myId == hostId)
                    {
                        await LobbyService.Instance.DeleteLobbyAsync(lobbyId);
                    }
                    else
                    {
                        await LobbyService.Instance.RemovePlayerAsync(lobbyId, myId);
                    }
                }
            }
            catch
            {
                // Best-effort cleanup on disconnect.
            }
        }

        private void SyncSlotsFromLobby(Lobby lobby)
        {
            _playerSlots.Clear();
            if (lobby?.Players == null) return;

            string localId = AuthenticationService.Instance.IsSignedIn ? AuthenticationService.Instance.PlayerId : string.Empty;
            for (int i = 0; i < lobby.Players.Count && i < MaxPlayers; i++)
            {
                Unity.Services.Lobbies.Models.Player p = lobby.Players[i];
                string pName = p.Data != null && p.Data.TryGetValue(PlayerNameKey, out PlayerDataObject nameObj)
                    ? nameObj.Value
                    : $"Jugador {i + 1}";
                string pArch = p.Data != null && p.Data.TryGetValue(PlayerArchetypeKey, out PlayerDataObject archObj)
                    ? archObj.Value
                    : "Vanguard";
                string pTag = p.Data != null && p.Data.TryGetValue(PlayerTagKey, out PlayerDataObject tagObj)
                    ? tagObj.Value
                    : string.Empty;
                _playerSlots.Add(new CoopPlayerSlotInfo(p.Id, pName, pArch, p.Id == lobby.HostId, p.Id == localId, pTag));
            }
        }

        private static Unity.Services.Lobbies.Models.Player CreateLobbyPlayer(string displayName, string archetype)
        {
            string localTag = FriendsManager.Instance != null &&
                              !string.IsNullOrEmpty(FriendsManager.Instance.LocalPlayerTag) &&
                              FriendsManager.Instance.LocalPlayerTag != "Sin conectar"
                ? FriendsManager.Instance.LocalPlayerTag
                : string.Empty;

            return new Unity.Services.Lobbies.Models.Player
            {
                Data = new Dictionary<string, PlayerDataObject>
                {
                    { PlayerNameKey, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, displayName) },
                    { PlayerArchetypeKey, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, archetype) },
                    { PlayerTagKey, new PlayerDataObject(PlayerDataObject.VisibilityOptions.Member, localTag) }
                }
            };
        }

        private static RelayServerData BuildHostRelayServerData(Allocation alloc)
        {
            RelayServerEndpoint ep = SelectPreferredEndpoint(alloc.ServerEndpoints);
            return new RelayServerData(
                ep.Host,
                (ushort)ep.Port,
                alloc.AllocationIdBytes,
                alloc.ConnectionData,
                alloc.ConnectionData,
                alloc.Key,
                ep.Secure);
        }

        private static RelayServerData BuildClientRelayServerData(JoinAllocation alloc)
        {
            RelayServerEndpoint ep = SelectPreferredEndpoint(alloc.ServerEndpoints);
            return new RelayServerData(
                ep.Host,
                (ushort)ep.Port,
                alloc.AllocationIdBytes,
                alloc.ConnectionData,
                alloc.HostConnectionData,
                alloc.Key,
                ep.Secure);
        }

        private static RelayServerEndpoint SelectPreferredEndpoint(List<RelayServerEndpoint> endpoints)
        {
            RelayServerEndpoint fallback = null;
            if (endpoints != null)
            {
                for (int i = 0; i < endpoints.Count; i++)
                {
                    RelayServerEndpoint ep = endpoints[i];
                    if (ep == null) continue;
                    if (string.Equals(ep.ConnectionType, RelayServerEndpoint.ConnectionTypeDtls, StringComparison.OrdinalIgnoreCase))
                    {
                        return ep;
                    }
                    if (fallback == null && string.Equals(ep.ConnectionType, RelayServerEndpoint.ConnectionTypeUdp, StringComparison.OrdinalIgnoreCase))
                    {
                        fallback = ep;
                    }
                }
                if (fallback != null) return fallback;
                if (endpoints.Count > 0) return endpoints[0];
            }
            throw new InvalidOperationException("No se encontró endpoint válido en Relay Allocation.");
        }

        private void ResolveNetworkManager()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
            }
            if (networkManager == null)
            {
                networkManager = NetworkManager.Singleton;
            }
            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<NetworkManager>();
            }
        }

        private static string ResolvePlayerName(string overrideName)
        {
            if (!string.IsNullOrWhiteSpace(overrideName)) return overrideName.Trim();
            if (GameManager.Instance?.CurrentSaveData != null && !string.IsNullOrWhiteSpace(GameManager.Instance.CurrentSaveData.heroName))
            {
                return GameManager.Instance.CurrentSaveData.heroName;
            }
            return "Aventurero";
        }

        private static string ResolveLocalArchetype()
        {
            return GameManager.Instance?.CurrentSaveData != null
                ? GameManager.NormalizeArchetype(GameManager.Instance.CurrentSaveData.heroArchetype)
                : "Vanguard";
        }

        private void SetState(CoopSessionState newState, string message)
        {
            State = newState;
            StatusMessage = message ?? string.Empty;
            PublishStateChanged();
        }

        private void PublishStateChanged()
        {
            EventBus.Publish(new CoopSessionStateChangedEvent(State, StatusMessage, ActiveRoomCode, ActivePlayerCount));
            if (FriendsManager.Instance != null && FriendsManager.Instance.IsInitialized)
            {
                string worldName = FriendsManager.ResolveFriendlySceneName(
                    SceneManager.GetActiveScene().name,
                    CoopRuntimeBridge.ActiveWorldId);
                _ = FriendsManager.Instance.PublishCurrentPresenceAsync(
                    IsInSession,
                    ActiveRoomCode,
                    worldName,
                    ActivePlayerCount,
                    MaxPlayers);
            }
        }

        private async Task EnsureFriendsPresencePublishedAsync()
        {
            if (FriendsManager.Instance == null) return;
            await FriendsManager.Instance.EnsureInitializedAsync();
            if (FriendsManager.Instance.IsInitialized)
            {
                string worldName = FriendsManager.ResolveFriendlySceneName(
                    SceneManager.GetActiveScene().name,
                    CoopRuntimeBridge.ActiveWorldId);
                await FriendsManager.Instance.PublishCurrentPresenceAsync(
                    IsInSession,
                    ActiveRoomCode,
                    worldName,
                    ActivePlayerCount,
                    MaxPlayers);
            }
        }

        /// <summary>
        /// Deterministic helper for EditMode tests to validate room slots, room codes, and GDD §4.2 scaling without live UGS credentials.
        /// </summary>
        public void ApplySimulatedSessionStateForTests(bool asHost, string roomCode, string roomName, params CoopPlayerSlotInfo[] slots)
        {
            _playerSlots.Clear();
            if (slots != null)
            {
                for (int i = 0; i < slots.Length && i < MaxPlayers; i++)
                {
                    _playerSlots.Add(slots[i]);
                }
            }
            ActiveRoomCode = NormalizeRoomCode(roomCode);
            ActiveRoomName = roomName ?? "Test Room";
            State = asHost ? CoopSessionState.InRoomHost : CoopSessionState.InRoomClient;
            _reconnectionPolicy.Reset();
            if (!string.IsNullOrEmpty(ActiveRoomCode))
            {
                _reconnectionPolicy.SetActiveRoomCode(ActiveRoomCode);
            }
            _isReconnecting = false;
            _reconnectCountdown = 0f;
            CoopRuntimeBridge.SetSessionState(true, asHost, ActivePlayerCount);
            SetState(State, $"Sala simulada {ActiveRoomCode} ({ActivePlayerCount}/{MaxPlayers})");
        }

        public void ResetSessionStateForTests()
        {
            _playerSlots.Clear();
            _publicRooms.Clear();
            ActiveRoomCode = string.Empty;
            ActiveRoomName = string.Empty;
            _isReconnecting = false;
            _reconnectCountdown = 0f;
            _reconnectionPolicy.Reset();
            _reconnectAttemptOverrideForTests = null;
            CoopRuntimeBridge.ClearSession();
            SetState(CoopSessionState.OfflineSolo, "Modo Solo listo.");
        }
    }
}
