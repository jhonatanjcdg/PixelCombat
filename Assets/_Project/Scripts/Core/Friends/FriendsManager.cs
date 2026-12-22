using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Persistent coordinator for Friend List, incoming/outgoing requests, real-time Presence JSON,
    /// and 1-click Join to friends' Co-op rooms.
    /// Completely safe offline and injectable with LocalMockFriendsProvider for EditMode tests.
    /// </summary>
    public sealed class FriendsManager : MonoBehaviour
    {
        public static FriendsManager Instance { get; private set; }

        private static Func<IFriendsProvider> _defaultProviderFactory;

        /// <summary>
        /// Wired by CoopSessionManager so FriendsManager can trigger 1-click room joins without tight coupling.
        /// Signature: (lobbyCode, localDisplayName) -> Task&lt;bool&gt;.
        /// </summary>
        public static Func<string, string, Task<bool>> OnJoinRoomByCodeRequested;

        private IFriendsProvider _provider;
        private bool _initialized;
        private bool _isInitializing;
        private string _lastStatusMessage = "Lista de amigos lista.";
        private bool _cachedInCoop;
        private string _cachedLobbyCode = string.Empty;
        private string _cachedWorldName = "Menú Principal";
        private int _cachedPlayerCount = 1;

        public IFriendsProvider Provider => _provider;
        public bool IsInitialized => _initialized;
        public bool IsAvailable => _provider != null && _provider.IsAvailable;
        public string LocalPlayerTag => _provider != null && !string.IsNullOrEmpty(_provider.LocalPlayerTag)
            ? _provider.LocalPlayerTag
            : "Sin conectar";
        public string LastStatusMessage => _lastStatusMessage;
        public IReadOnlyList<FriendEntryInfo> Friends => _provider != null ? _provider.Friends : Array.Empty<FriendEntryInfo>();
        public IReadOnlyList<FriendRequestInfo> IncomingRequests => _provider != null ? _provider.IncomingRequests : Array.Empty<FriendRequestInfo>();
        public IReadOnlyList<FriendRequestInfo> OutgoingRequests => _provider != null ? _provider.OutgoingRequests : Array.Empty<FriendRequestInfo>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnJoinRoomByCodeRequested = null;
        }

        public static void RegisterDefaultProviderFactory(Func<IFriendsProvider> factory)
        {
            _defaultProviderFactory = factory;
        }

        public static FriendsManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            FriendsManager existing = FindAnyObjectByType<FriendsManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("FriendsManager");
            return go.AddComponent<FriendsManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }

            if (_provider == null)
            {
                SetProvider(_defaultProviderFactory != null
                    ? _defaultProviderFactory()
                    : new LocalMockFriendsProvider(isAvailable: false));
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EventBus.Subscribe<CoopWorldStateSyncedEvent>(HandleWorldStateSynced);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            EventBus.Unsubscribe<CoopWorldStateSyncedEvent>(HandleWorldStateSynced);
        }

        private void OnDestroy()
        {
            if (_provider != null) _provider.OnDataChanged -= HandleProviderDataChanged;
            if (Instance == this) Instance = null;
        }

        public void SetProvider(IFriendsProvider provider)
        {
            if (_provider != null) _provider.OnDataChanged -= HandleProviderDataChanged;
            _provider = provider ?? new LocalMockFriendsProvider(isAvailable: false);
            _provider.OnDataChanged += HandleProviderDataChanged;
            _initialized = false;
            PublishChanged(_lastStatusMessage);
        }

        public async Task<FriendsOperationResult> EnsureInitializedAsync()
        {
            if (_provider == null)
            {
                SetProvider(new LocalMockFriendsProvider(isAvailable: false));
            }

            if (_initialized && _provider.IsAvailable)
            {
                return new FriendsOperationResult(true, $"Conectado como {LocalPlayerTag}");
            }

            if (_isInitializing)
            {
                return new FriendsOperationResult(false, "Inicializando lista de amigos...");
            }

            _isInitializing = true;
            try
            {
                FriendsOperationResult res = await _provider.InitializeAsync();
                _initialized = res.Success;
                _lastStatusMessage = res.Message;
                if (_initialized)
                {
                    await PublishCurrentPresenceAsync(_cachedInCoop, _cachedLobbyCode, _cachedWorldName, _cachedPlayerCount, CoopDifficultyScaler.MaxPlayers);
                }
                PublishChanged(res.Message);
                return res;
            }
            finally
            {
                _isInitializing = false;
            }
        }

        public async Task<FriendsOperationResult> RefreshAsync()
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.RefreshAsync();
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> UpdatePlayerNameAsync(string newBaseName)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.UpdatePlayerNameAsync(newBaseName);
            _lastStatusMessage = res.Message;
            if (res.Success && GameManager.Instance?.CurrentSaveData != null)
            {
                string sanitized = LocalMockFriendsProvider.SanitizeBaseName(newBaseName);
                if (!string.IsNullOrEmpty(sanitized))
                {
                    GameManager.Instance.CurrentSaveData.heroName = sanitized;
                    GameManager.Instance.SaveGame();
                }
            }
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> AddFriendByNameAsync(string friendTag)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.AddFriendByNameAsync(friendTag);
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> SendFriendRequestFromRoomAsync(string memberId, string playerTag = null)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = !string.IsNullOrWhiteSpace(memberId)
                ? await _provider.AddFriendByIdAsync(memberId, playerTag)
                : await _provider.AddFriendByNameAsync(playerTag);

            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            if (res.Success)
            {
                EventBus.Publish(new CoopToastMessageEvent(res.Message));
            }
            return res;
        }

        public bool IsAlreadyFriendOrPending(string memberId, string playerTag = null)
        {
            if (_provider == null) return false;

            if (!string.IsNullOrEmpty(memberId) &&
                string.Equals(memberId, _provider.LocalPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(playerTag) &&
                string.Equals(playerTag, _provider.LocalPlayerTag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            IReadOnlyList<FriendEntryInfo> list = _provider.Friends;
            for (int i = 0; i < list.Count; i++)
            {
                if ((!string.IsNullOrEmpty(memberId) && string.Equals(list[i].MemberId, memberId, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(playerTag) && string.Equals(list[i].PlayerTag, playerTag, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            IReadOnlyList<FriendRequestInfo> inc = _provider.IncomingRequests;
            for (int i = 0; i < inc.Count; i++)
            {
                if ((!string.IsNullOrEmpty(memberId) && string.Equals(inc[i].MemberId, memberId, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(playerTag) && string.Equals(inc[i].PlayerTag, playerTag, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            IReadOnlyList<FriendRequestInfo> outg = _provider.OutgoingRequests;
            for (int i = 0; i < outg.Count; i++)
            {
                if ((!string.IsNullOrEmpty(memberId) && string.Equals(outg[i].MemberId, memberId, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(playerTag) && string.Equals(outg[i].PlayerTag, playerTag, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        public async Task<FriendsOperationResult> AcceptIncomingRequestAsync(string memberId)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.AcceptIncomingRequestAsync(memberId);
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> RejectIncomingRequestAsync(string memberId)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.RejectIncomingRequestAsync(memberId);
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> CancelOutgoingRequestAsync(string memberId)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.CancelOutgoingRequestAsync(memberId);
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> RemoveFriendAsync(string memberId)
        {
            FriendsOperationResult init = await EnsureInitializedAsync();
            if (!init.Success) return init;

            FriendsOperationResult res = await _provider.RemoveFriendAsync(memberId);
            _lastStatusMessage = res.Message;
            PublishChanged(res.Message);
            return res;
        }

        public async Task<FriendsOperationResult> PublishCurrentPresenceAsync(
            bool inCoop,
            string lobbyCode,
            string worldName,
            int playerCount,
            int maxPlayers = 4)
        {
            _cachedInCoop = inCoop;
            _cachedLobbyCode = inCoop ? (lobbyCode ?? string.Empty) : string.Empty;
            _cachedWorldName = string.IsNullOrWhiteSpace(worldName) ? ResolveFriendlySceneName(SceneManager.GetActiveScene().name) : worldName;
            _cachedPlayerCount = Mathf.Clamp(playerCount, 1, Mathf.Max(1, maxPlayers));

            if (_provider == null || !_provider.IsAvailable || !_initialized)
            {
                return new FriendsOperationResult(false, "Presencia en espera de conexión.");
            }

            var payload = new FriendActivityPayload(_cachedInCoop, _cachedLobbyCode, _cachedWorldName, _cachedPlayerCount, maxPlayers);
            return await _provider.SetPresenceAsync(isOnline: true, payload);
        }

        public async Task<FriendsOperationResult> JoinFriendCoopAsync(FriendEntryInfo friend)
        {
            if (!friend.CanJoinCoop || friend.Activity == null || string.IsNullOrWhiteSpace(friend.Activity.lobbyCode))
            {
                return new FriendsOperationResult(false, $"{friend.PlayerTag} no está en una sala Co-op con espacio disponible.");
            }

            if (OnJoinRoomByCodeRequested == null)
            {
                return new FriendsOperationResult(false, "Servicio Co-op no disponible para unirse.");
            }

            string localName = GameManager.Instance?.CurrentSaveData != null && !string.IsNullOrWhiteSpace(GameManager.Instance.CurrentSaveData.heroName)
                ? GameManager.Instance.CurrentSaveData.heroName
                : ExtractBaseName(LocalPlayerTag);

            _lastStatusMessage = $"Uniéndose a la sala de {friend.PlayerTag} ({friend.Activity.lobbyCode})...";
            PublishChanged(_lastStatusMessage);

            bool ok = await OnJoinRoomByCodeRequested(friend.Activity.lobbyCode, localName);
            string msg = ok
                ? $"Conectado a la partida de {friend.PlayerTag}."
                : $"No se pudo unir a la sala de {friend.PlayerTag}.";
            _lastStatusMessage = msg;
            PublishChanged(msg);
            return new FriendsOperationResult(ok, msg);
        }

        public static string ResolveFriendlySceneName(string sceneName, string worldId = null)
        {
            if (!string.IsNullOrWhiteSpace(worldId))
            {
                return worldId switch
                {
                    "world_grasslands_exp" => "Praderas (Exploración)",
                    "world_mushroom_exp" => "Bosque Hongos",
                    "world_snow_exp" => "Tundra Nevada",
                    "world_ruins_exp" => "Ruinas Antiguas",
                    "world_inferno_exp" => "Caverna Infernal",
                    "world_darklands_exp" => "Tierras Oscuras",
                    "world_grasslands_arena" => "Arena de Jefes",
                    "world_grasslands_survival" => "Supervivencia",
                    _ => worldId
                };
            }

            return sceneName switch
            {
                "01_MainMenu" => "Menú Principal",
                "02_TownHub" => "Pueblo Central",
                "03_Exploration" => "Exploración",
                "04_Arena" => "Arena de Jefes",
                "05_Survival" => "Supervivencia",
                _ => "Pixel Frontier"
            };
        }

        public static string ExtractBaseName(string playerTag)
        {
            if (string.IsNullOrWhiteSpace(playerTag)) return "Aventurero";
            int hash = playerTag.IndexOf('#');
            return hash > 0 ? playerTag.Substring(0, hash) : playerTag;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Application.isPlaying) return;
            string worldName = ResolveFriendlySceneName(scene.name, CoopRuntimeBridge.ActiveWorldId);
            _cachedWorldName = worldName;
            if (_initialized && _provider != null && _provider.IsAvailable)
            {
                _ = PublishCurrentPresenceAsync(_cachedInCoop, _cachedLobbyCode, worldName, _cachedPlayerCount, CoopDifficultyScaler.MaxPlayers);
            }
        }

        private void HandleWorldStateSynced(CoopWorldStateSyncedEvent evt)
        {
            string worldName = ResolveFriendlySceneName(evt.SceneName, evt.WorldId);
            _cachedWorldName = worldName;
            if (_initialized && _provider != null && _provider.IsAvailable)
            {
                _ = PublishCurrentPresenceAsync(_cachedInCoop, _cachedLobbyCode, worldName, _cachedPlayerCount, CoopDifficultyScaler.MaxPlayers);
            }
        }

        private void HandleProviderDataChanged()
        {
            PublishChanged(_lastStatusMessage);
        }

        private void PublishChanged(string msg)
        {
            EventBus.Publish(new FriendsChangedEvent(Friends.Count, IncomingRequests.Count, msg));
        }
    }
}
