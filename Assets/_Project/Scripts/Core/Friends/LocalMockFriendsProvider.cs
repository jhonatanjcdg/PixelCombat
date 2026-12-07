using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Deterministic in-memory IFriendsProvider used for EditMode automated tests
    /// and graceful offline fallback when UGS Friends is unavailable.
    /// </summary>
    public sealed class LocalMockFriendsProvider : IFriendsProvider
    {
        private readonly List<FriendEntryInfo> _friends = new();
        private readonly List<FriendRequestInfo> _incoming = new();
        private readonly List<FriendRequestInfo> _outgoing = new();
        private readonly bool _available;
        private int _nextMockId = 100;

        public string ProviderName => _available ? "LocalMockFriends" : "OfflineFriends";
        public bool IsAvailable => _available;
        public string LocalPlayerId { get; private set; } = "local_player_01";
        public string LocalPlayerTag { get; private set; } = "Aventurero#1001";
        public FriendActivityPayload LastPublishedActivity { get; private set; } = new();
        public string LastPublishedActivityJson => LastPublishedActivity != null ? LastPublishedActivity.ToJson() : string.Empty;

        public IReadOnlyList<FriendEntryInfo> Friends => _friends;
        public IReadOnlyList<FriendRequestInfo> IncomingRequests => _incoming;
        public IReadOnlyList<FriendRequestInfo> OutgoingRequests => _outgoing;

        public event Action OnDataChanged;

        public LocalMockFriendsProvider(bool isAvailable = true, string initialTag = "Aventurero#1001")
        {
            _available = isAvailable;
            if (!string.IsNullOrWhiteSpace(initialTag)) LocalPlayerTag = initialTag;
        }

        public Task<FriendsOperationResult> InitializeAsync()
        {
            if (!_available)
            {
                return Task.FromResult(new FriendsOperationResult(
                    false,
                    "Lista de Amigos requiere conexión a internet y Unity Gaming Services activo."));
            }
            return Task.FromResult(new FriendsOperationResult(true, $"Conectado como {LocalPlayerTag}"));
        }

        public Task<FriendsOperationResult> RefreshAsync()
        {
            if (!_available)
            {
                return Task.FromResult(new FriendsOperationResult(false, "Sin conexión para actualizar amigos."));
            }
            OnDataChanged?.Invoke();
            return Task.FromResult(new FriendsOperationResult(true, "Lista de amigos actualizada."));
        }

        public Task<FriendsOperationResult> UpdatePlayerNameAsync(string newBaseName)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Servicios de amigos no disponibles."));
            string sanitized = SanitizeBaseName(newBaseName);
            if (string.IsNullOrEmpty(sanitized))
            {
                return Task.FromResult(new FriendsOperationResult(false, "Nombre inválido. Usa solo letras, números o guion bajo."));
            }

            string suffix = LocalPlayerTag.Contains("#") ? LocalPlayerTag.Substring(LocalPlayerTag.IndexOf('#')) : "#1001";
            LocalPlayerTag = sanitized + suffix;
            OnDataChanged?.Invoke();
            return Task.FromResult(new FriendsOperationResult(true, $"Tu Tag ahora es {LocalPlayerTag}"));
        }

        public Task<FriendsOperationResult> AddFriendByNameAsync(string friendTag)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            string cleaned = (friendTag ?? string.Empty).Trim();
            if (!cleaned.Contains("#") || cleaned.Length < 4)
            {
                return Task.FromResult(new FriendsOperationResult(false, "Ingresa el Tag completo (ej: Nombre#1234)."));
            }
            if (string.Equals(cleaned, LocalPlayerTag, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new FriendsOperationResult(false, "No puedes agregarte a ti mismo."));
            }

            for (int i = 0; i < _friends.Count; i++)
            {
                if (string.Equals(_friends[i].PlayerTag, cleaned, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(new FriendsOperationResult(false, $"{cleaned} ya está en tu lista de amigos."));
                }
            }

            // If there is already an incoming request from this tag, accept it directly!
            for (int i = 0; i < _incoming.Count; i++)
            {
                if (string.Equals(_incoming[i].PlayerTag, cleaned, StringComparison.OrdinalIgnoreCase))
                {
                    return AcceptIncomingRequestAsync(_incoming[i].MemberId);
                }
            }

            string id = $"mock_{_nextMockId++}";
            _outgoing.Add(new FriendRequestInfo(id, cleaned, isIncoming: false));
            OnDataChanged?.Invoke();
            return Task.FromResult(new FriendsOperationResult(true, $"Solicitud enviada a {cleaned}."));
        }

        public Task<FriendsOperationResult> AddFriendByIdAsync(string memberId, string displayTag = null)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            string id = (memberId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id))
            {
                return !string.IsNullOrWhiteSpace(displayTag)
                    ? AddFriendByNameAsync(displayTag)
                    : Task.FromResult(new FriendsOperationResult(false, "Jugador no válido."));
            }
            if (string.Equals(id, LocalPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new FriendsOperationResult(false, "No puedes agregarte a ti mismo."));
            }

            for (int i = 0; i < _friends.Count; i++)
            {
                if (string.Equals(_friends[i].MemberId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(new FriendsOperationResult(false, "Ya está en tu lista de amigos."));
                }
            }
            for (int i = 0; i < _incoming.Count; i++)
            {
                if (string.Equals(_incoming[i].MemberId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return AcceptIncomingRequestAsync(id);
                }
            }
            for (int i = 0; i < _outgoing.Count; i++)
            {
                if (string.Equals(_outgoing[i].MemberId, id, StringComparison.OrdinalIgnoreCase))
                {
                    return Task.FromResult(new FriendsOperationResult(false, "Ya enviaste solicitud a este jugador."));
                }
            }

            string tag = !string.IsNullOrWhiteSpace(displayTag) ? displayTag.Trim() : id;
            _outgoing.Add(new FriendRequestInfo(id, tag, isIncoming: false));
            OnDataChanged?.Invoke();
            return Task.FromResult(new FriendsOperationResult(true, $"Solicitud enviada a {tag}."));
        }

        public Task<FriendsOperationResult> AcceptIncomingRequestAsync(string memberId)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            for (int i = 0; i < _incoming.Count; i++)
            {
                if (_incoming[i].MemberId == memberId)
                {
                    FriendRequestInfo req = _incoming[i];
                    _incoming.RemoveAt(i);
                    _friends.Add(new FriendEntryInfo(req.MemberId, req.PlayerTag, isOnline: true, new FriendActivityPayload()));
                    OnDataChanged?.Invoke();
                    return Task.FromResult(new FriendsOperationResult(true, $"Ahora eres amigo de {req.PlayerTag}."));
                }
            }
            return Task.FromResult(new FriendsOperationResult(false, "Solicitud no encontrada."));
        }

        public Task<FriendsOperationResult> RejectIncomingRequestAsync(string memberId)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            for (int i = 0; i < _incoming.Count; i++)
            {
                if (_incoming[i].MemberId == memberId)
                {
                    string tag = _incoming[i].PlayerTag;
                    _incoming.RemoveAt(i);
                    OnDataChanged?.Invoke();
                    return Task.FromResult(new FriendsOperationResult(true, $"Solicitud de {tag} rechazada."));
                }
            }
            return Task.FromResult(new FriendsOperationResult(false, "Solicitud no encontrada."));
        }

        public Task<FriendsOperationResult> CancelOutgoingRequestAsync(string memberId)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            for (int i = 0; i < _outgoing.Count; i++)
            {
                if (_outgoing[i].MemberId == memberId)
                {
                    string tag = _outgoing[i].PlayerTag;
                    _outgoing.RemoveAt(i);
                    OnDataChanged?.Invoke();
                    return Task.FromResult(new FriendsOperationResult(true, $"Solicitud a {tag} cancelada."));
                }
            }
            return Task.FromResult(new FriendsOperationResult(false, "Solicitud no encontrada."));
        }

        public Task<FriendsOperationResult> RemoveFriendAsync(string memberId)
        {
            if (!_available) return Task.FromResult(new FriendsOperationResult(false, "Sin conexión."));
            for (int i = 0; i < _friends.Count; i++)
            {
                if (_friends[i].MemberId == memberId)
                {
                    string tag = _friends[i].PlayerTag;
                    _friends.RemoveAt(i);
                    OnDataChanged?.Invoke();
                    return Task.FromResult(new FriendsOperationResult(true, $"{tag} eliminado de amigos."));
                }
            }
            return Task.FromResult(new FriendsOperationResult(false, "Amigo no encontrado."));
        }

        public Task<FriendsOperationResult> SetPresenceAsync(bool isOnline, FriendActivityPayload activity)
        {
            LastPublishedActivity = activity ?? new FriendActivityPayload();
            return Task.FromResult(new FriendsOperationResult(true, "Presencia actualizada."));
        }

        // --- Deterministic Helpers for Automated Tests ---

        public void SimulateIncomingRequest(string memberId, string playerTag)
        {
            _incoming.Add(new FriendRequestInfo(memberId, playerTag, isIncoming: true));
            OnDataChanged?.Invoke();
        }

        public void SimulateOutgoingAcceptedByRemote(string playerTag, bool isOnline = true, FriendActivityPayload activity = null)
        {
            for (int i = 0; i < _outgoing.Count; i++)
            {
                if (string.Equals(_outgoing[i].PlayerTag, playerTag, StringComparison.OrdinalIgnoreCase))
                {
                    FriendRequestInfo req = _outgoing[i];
                    _outgoing.RemoveAt(i);
                    _friends.Add(new FriendEntryInfo(req.MemberId, req.PlayerTag, isOnline, activity ?? new FriendActivityPayload()));
                    OnDataChanged?.Invoke();
                    return;
                }
            }
        }

        public void SimulateFriendPresenceUpdate(string memberId, bool isOnline, FriendActivityPayload activity)
        {
            for (int i = 0; i < _friends.Count; i++)
            {
                if (_friends[i].MemberId == memberId)
                {
                    _friends[i] = new FriendEntryInfo(memberId, _friends[i].PlayerTag, isOnline, activity);
                    OnDataChanged?.Invoke();
                    return;
                }
            }
        }

        public static string SanitizeBaseName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var chars = new char[Math.Min(raw.Trim().Length, 24)];
            int len = 0;
            foreach (char c in raw.Trim())
            {
                if (len >= chars.Length) break;
                if (char.IsLetterOrDigit(c) || c == '_' || c == '-')
                {
                    chars[len++] = c;
                }
            }
            return new string(chars, 0, len);
        }
    }
}
