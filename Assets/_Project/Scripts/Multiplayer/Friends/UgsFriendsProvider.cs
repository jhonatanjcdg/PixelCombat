using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PixelFrontier.Core;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Friends;
using Unity.Services.Friends.Exceptions;
using Unity.Services.Friends.Models;
using Unity.Services.Friends.Notifications;
using UnityEngine;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Production Unity Gaming Services Friends provider (com.unity.services.friends 1.4.2).
    /// Handles Authentication PlayerName (Name#1234), Friend Requests, real-time Presence JSON,
    /// and graceful silent fallback when offline or without a linked Unity Cloud Project ID.
    /// </summary>
    public sealed class UgsFriendsProvider : IFriendsProvider
    {
        private readonly List<FriendEntryInfo> _friends = new();
        private readonly List<FriendRequestInfo> _incoming = new();
        private readonly List<FriendRequestInfo> _outgoing = new();

        private bool _isReady;
        private bool _eventsHooked;

        public string ProviderName => "UGS Friends";
        public bool IsAvailable => _isReady &&
                                   !string.IsNullOrWhiteSpace(Application.cloudProjectId) &&
                                   Application.internetReachability != NetworkReachability.NotReachable;
        public string LocalPlayerId { get; private set; } = string.Empty;
        public string LocalPlayerTag { get; private set; } = string.Empty;

        public IReadOnlyList<FriendEntryInfo> Friends => _friends;
        public IReadOnlyList<FriendRequestInfo> IncomingRequests => _incoming;
        public IReadOnlyList<FriendRequestInfo> OutgoingRequests => _outgoing;

        public event Action OnDataChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterWithCoreManager()
        {
            FriendsManager.RegisterDefaultProviderFactory(() => new UgsFriendsProvider());
        }

        public async Task<FriendsOperationResult> InitializeAsync()
        {
            if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
            {
                return new FriendsOperationResult(
                    false,
                    "Amigos requiere vincular un Unity Project ID en Project Settings > Services.");
            }
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                return new FriendsOperationResult(
                    false,
                    "Sin conexión a internet. La lista de amigos requiere estar en línea.");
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

                LocalPlayerId = AuthenticationService.Instance.PlayerId ?? string.Empty;
                string playerName = await AuthenticationService.Instance.GetPlayerNameAsync(autoGenerate: true);
                LocalPlayerTag = string.IsNullOrWhiteSpace(playerName) ? "Aventurero#0000" : playerName;

                await FriendsService.Instance.InitializeAsync();
                HookFriendsEvents();
                _isReady = true;
                RebuildCachesFromService();

                return new FriendsOperationResult(true, $"Conectado como {LocalPlayerTag}");
            }
            catch (FriendsServiceException ex)
            {
                _isReady = false;
                return new FriendsOperationResult(false, $"Servicio Amigos no disponible ({ex.ErrorCode}): activa Friends en Unity Dashboard.");
            }
            catch (AuthenticationException ex)
            {
                _isReady = false;
                return new FriendsOperationResult(false, $"Error de autenticación ({ex.ErrorCode}).");
            }
            catch (Exception ex)
            {
                _isReady = false;
                return new FriendsOperationResult(false, $"No se pudo inicializar Amigos: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> RefreshAsync()
        {
            if (!_isReady)
            {
                return await InitializeAsync();
            }

            try
            {
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, "Lista de amigos actualizada.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo actualizar amigos: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> UpdatePlayerNameAsync(string newBaseName)
        {
            if (!_isReady)
            {
                FriendsOperationResult init = await InitializeAsync();
                if (!init.Success) return init;
            }

            string sanitized = LocalMockFriendsProvider.SanitizeBaseName(newBaseName);
            if (string.IsNullOrEmpty(sanitized))
            {
                return new FriendsOperationResult(false, "Nombre inválido. Usa solo letras, números, '_' o '-' (sin espacios).");
            }

            try
            {
                string updated = await AuthenticationService.Instance.UpdatePlayerNameAsync(sanitized);
                LocalPlayerTag = !string.IsNullOrWhiteSpace(updated) ? updated : LocalPlayerTag;
                OnDataChanged?.Invoke();
                return new FriendsOperationResult(true, $"Tu Tag actualizado es: {LocalPlayerTag}");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo cambiar el nombre: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> AddFriendByNameAsync(string friendTag)
        {
            if (!_isReady)
            {
                FriendsOperationResult init = await InitializeAsync();
                if (!init.Success) return init;
            }

            string cleaned = (friendTag ?? string.Empty).Trim();
            if (!cleaned.Contains("#") || cleaned.Length < 4)
            {
                return new FriendsOperationResult(false, "Ingresa el Tag completo de tu amigo (ej: Jugador#1234).");
            }
            if (string.Equals(cleaned, LocalPlayerTag, StringComparison.OrdinalIgnoreCase))
            {
                return new FriendsOperationResult(false, "No puedes enviarte una solicitud a ti mismo.");
            }

            try
            {
                await FriendsService.Instance.AddFriendByNameAsync(cleaned);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, $"Solicitud enviada a {cleaned}.");
            }
            catch (FriendsServiceException ex)
            {
                return new FriendsOperationResult(false, $"No se pudo agregar a {cleaned} ({ex.ErrorCode}). Verifica el Tag exacto.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"Error enviando solicitud: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> AddFriendByIdAsync(string memberId, string displayTag = null)
        {
            if (!_isReady)
            {
                FriendsOperationResult init = await InitializeAsync();
                if (!init.Success) return init;
            }

            string id = (memberId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(id))
            {
                return !string.IsNullOrWhiteSpace(displayTag)
                    ? await AddFriendByNameAsync(displayTag)
                    : new FriendsOperationResult(false, "ID de jugador no disponible.");
            }
            if (string.Equals(id, LocalPlayerId, StringComparison.OrdinalIgnoreCase))
            {
                return new FriendsOperationResult(false, "No puedes agregarte a ti mismo.");
            }

            try
            {
                await FriendsService.Instance.AddFriendAsync(id);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                string label = !string.IsNullOrWhiteSpace(displayTag) ? displayTag : "compañero";
                return new FriendsOperationResult(true, $"Solicitud enviada a {label}.");
            }
            catch (FriendsServiceException ex)
            {
                if (!string.IsNullOrWhiteSpace(displayTag) && displayTag.Contains("#"))
                {
                    return await AddFriendByNameAsync(displayTag);
                }
                return new FriendsOperationResult(false, $"No se pudo enviar solicitud ({ex.ErrorCode}).");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"Error enviando solicitud: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> AcceptIncomingRequestAsync(string memberId)
        {
            if (!_isReady || string.IsNullOrWhiteSpace(memberId))
                return new FriendsOperationResult(false, "Solicitud no válida.");

            try
            {
                await FriendsService.Instance.AddFriendAsync(memberId);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, "Solicitud aceptada.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo aceptar la solicitud: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> RejectIncomingRequestAsync(string memberId)
        {
            if (!_isReady || string.IsNullOrWhiteSpace(memberId))
                return new FriendsOperationResult(false, "Solicitud no válida.");

            try
            {
                await FriendsService.Instance.DeleteIncomingFriendRequestAsync(memberId);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, "Solicitud rechazada.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo rechazar la solicitud: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> CancelOutgoingRequestAsync(string memberId)
        {
            if (!_isReady || string.IsNullOrWhiteSpace(memberId))
                return new FriendsOperationResult(false, "Solicitud no válida.");

            try
            {
                await FriendsService.Instance.DeleteOutgoingFriendRequestAsync(memberId);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, "Solicitud cancelada.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo cancelar la solicitud: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> RemoveFriendAsync(string memberId)
        {
            if (!_isReady || string.IsNullOrWhiteSpace(memberId))
                return new FriendsOperationResult(false, "Amigo no válido.");

            try
            {
                await FriendsService.Instance.DeleteFriendAsync(memberId);
                await FriendsService.Instance.ForceRelationshipsRefreshAsync();
                RebuildCachesFromService();
                return new FriendsOperationResult(true, "Amigo eliminado.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo eliminar amigo: {ex.Message}");
            }
        }

        public async Task<FriendsOperationResult> SetPresenceAsync(bool isOnline, FriendActivityPayload activity)
        {
            if (!_isReady) return new FriendsOperationResult(false, "Friends no inicializado.");

            try
            {
                Availability avail = isOnline ? Availability.Online : Availability.Offline;
                FriendActivityPayload safeActivity = activity ?? new FriendActivityPayload();
                await FriendsService.Instance.SetPresenceAsync(avail, safeActivity);
                return new FriendsOperationResult(true, "Presencia publicada.");
            }
            catch (Exception ex)
            {
                return new FriendsOperationResult(false, $"No se pudo publicar presencia: {ex.Message}");
            }
        }

        private void HookFriendsEvents()
        {
            if (_eventsHooked) return;
            _eventsHooked = true;
            FriendsService.Instance.RelationshipAdded += HandleRelationshipAdded;
            FriendsService.Instance.RelationshipDeleted += HandleRelationshipDeleted;
            FriendsService.Instance.PresenceUpdated += HandlePresenceUpdated;
        }

        private void HandleRelationshipAdded(IRelationshipAddedEvent evt) => RebuildCachesFromService();
        private void HandleRelationshipDeleted(IRelationshipDeletedEvent evt) => RebuildCachesFromService();
        private void HandlePresenceUpdated(IPresenceUpdatedEvent evt) => RebuildCachesFromService();

        private void RebuildCachesFromService()
        {
            _friends.Clear();
            _incoming.Clear();
            _outgoing.Clear();

            if (!_isReady) return;

            IReadOnlyList<Relationship> friends = FriendsService.Instance.Friends;
            if (friends != null)
            {
                for (int i = 0; i < friends.Count; i++)
                {
                    Member m = friends[i]?.Member;
                    if (m == null) continue;

                    string tag = m.Profile != null && !string.IsNullOrWhiteSpace(m.Profile.Name)
                        ? m.Profile.Name
                        : m.Id;

                    bool online = m.Presence != null &&
                                  m.Presence.Availability != Availability.Offline &&
                                  m.Presence.Availability != Availability.Invisible &&
                                  m.Presence.Availability != Availability.Unknown;

                    FriendActivityPayload payload = new();
                    if (m.Presence != null)
                    {
                        try
                        {
                            FriendActivityPayload parsed = m.Presence.GetActivity<FriendActivityPayload>();
                            if (parsed != null) payload = parsed;
                        }
                        catch
                        {
                            // Keep safe default payload if friend has empty/legacy activity
                        }
                    }

                    _friends.Add(new FriendEntryInfo(m.Id, tag, online, payload));
                }
            }

            // Sort: Green Co-op first, then Blue Solo, then Gray Offline
            _friends.Sort((a, b) =>
            {
                int cmp = ((int)b.Status).CompareTo((int)a.Status);
                return cmp != 0 ? cmp : string.Compare(a.PlayerTag, b.PlayerTag, StringComparison.OrdinalIgnoreCase);
            });

            IReadOnlyList<Relationship> incoming = FriendsService.Instance.IncomingFriendRequests;
            if (incoming != null)
            {
                for (int i = 0; i < incoming.Count; i++)
                {
                    Member m = incoming[i]?.Member;
                    if (m == null) continue;
                    string tag = m.Profile != null && !string.IsNullOrWhiteSpace(m.Profile.Name) ? m.Profile.Name : m.Id;
                    _incoming.Add(new FriendRequestInfo(m.Id, tag, isIncoming: true));
                }
            }

            IReadOnlyList<Relationship> outgoing = FriendsService.Instance.OutgoingFriendRequests;
            if (outgoing != null)
            {
                for (int i = 0; i < outgoing.Count; i++)
                {
                    Member m = outgoing[i]?.Member;
                    if (m == null) continue;
                    string tag = m.Profile != null && !string.IsNullOrWhiteSpace(m.Profile.Name) ? m.Profile.Name : m.Id;
                    _outgoing.Add(new FriendRequestInfo(m.Id, tag, isIncoming: false));
                }
            }

            OnDataChanged?.Invoke();
        }
    }
}
