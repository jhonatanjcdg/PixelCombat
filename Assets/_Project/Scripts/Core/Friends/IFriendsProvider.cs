using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace PixelFrontier.Core
{
    public enum FriendPresenceStatus
    {
        Offline = 0,
        OnlineSolo = 1,
        OnlineCoop = 2
    }

    /// <summary>
    /// JSON-serializable activity payload published to UGS Friends Presence.
    /// Marked with [Preserve] for safe IL2CPP Android stripping.
    /// </summary>
    [Serializable]
    [Preserve]
    public sealed class FriendActivityPayload
    {
        [Preserve] public bool inCoop;
        [Preserve] public string lobbyCode = string.Empty;
        [Preserve] public string worldName = "Pueblo Central";
        [Preserve] public int playerCount = 1;
        [Preserve] public int maxPlayers = 4;

        [Preserve]
        public FriendActivityPayload()
        {
        }

        public FriendActivityPayload(bool inCoop, string lobbyCode, string worldName, int playerCount, int maxPlayers = 4)
        {
            this.inCoop = inCoop;
            this.lobbyCode = lobbyCode ?? string.Empty;
            this.worldName = string.IsNullOrWhiteSpace(worldName) ? "Pueblo Central" : worldName;
            this.playerCount = Mathf.Clamp(playerCount, 1, Mathf.Max(1, maxPlayers));
            this.maxPlayers = Mathf.Max(1, maxPlayers);
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this);
        }

        public static FriendActivityPayload FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new FriendActivityPayload();
            try
            {
                FriendActivityPayload parsed = JsonUtility.FromJson<FriendActivityPayload>(json);
                return parsed ?? new FriendActivityPayload();
            }
            catch
            {
                return new FriendActivityPayload();
            }
        }
    }

    public readonly struct FriendEntryInfo
    {
        public string MemberId { get; }
        public string PlayerTag { get; }
        public bool IsOnline { get; }
        public FriendActivityPayload Activity { get; }

        public FriendPresenceStatus Status
        {
            get
            {
                if (!IsOnline) return FriendPresenceStatus.Offline;
                return Activity != null && Activity.inCoop
                    ? FriendPresenceStatus.OnlineCoop
                    : FriendPresenceStatus.OnlineSolo;
            }
        }

        public bool CanJoinCoop =>
            Status == FriendPresenceStatus.OnlineCoop &&
            Activity != null &&
            !string.IsNullOrWhiteSpace(Activity.lobbyCode) &&
            Activity.playerCount < Activity.maxPlayers;

        public string StatusSummary
        {
            get
            {
                if (!IsOnline) return "Desconectado";
                string world = Activity != null && !string.IsNullOrWhiteSpace(Activity.worldName)
                    ? Activity.worldName
                    : "Pueblo Central";
                if (Activity != null && Activity.inCoop)
                {
                    return $"En Co-op · {world} ({Activity.playerCount}/{Activity.maxPlayers})";
                }
                return $"En línea (Solo) · {world}";
            }
        }

        public FriendEntryInfo(string memberId, string playerTag, bool isOnline, FriendActivityPayload activity)
        {
            MemberId = memberId ?? string.Empty;
            PlayerTag = string.IsNullOrWhiteSpace(playerTag) ? "Aventurero#0000" : playerTag;
            IsOnline = isOnline;
            Activity = activity ?? new FriendActivityPayload();
        }
    }

    public readonly struct FriendRequestInfo
    {
        public string MemberId { get; }
        public string PlayerTag { get; }
        public bool IsIncoming { get; }

        public FriendRequestInfo(string memberId, string playerTag, bool isIncoming)
        {
            MemberId = memberId ?? string.Empty;
            PlayerTag = string.IsNullOrWhiteSpace(playerTag) ? "Aventurero#0000" : playerTag;
            IsIncoming = isIncoming;
        }
    }

    public readonly struct FriendsOperationResult
    {
        public bool Success { get; }
        public string Message { get; }

        public FriendsOperationResult(bool success, string message)
        {
            Success = success;
            Message = message ?? string.Empty;
        }
    }

    public readonly struct FriendsChangedEvent : IGameEvent
    {
        public int FriendCount { get; }
        public int IncomingRequestCount { get; }
        public string StatusMessage { get; }

        public FriendsChangedEvent(int friendCount, int incomingRequestCount, string statusMessage)
        {
            FriendCount = friendCount;
            IncomingRequestCount = incomingRequestCount;
            StatusMessage = statusMessage ?? string.Empty;
        }
    }

    public interface IFriendsProvider
    {
        string ProviderName { get; }
        bool IsAvailable { get; }
        string LocalPlayerId { get; }
        string LocalPlayerTag { get; }

        IReadOnlyList<FriendEntryInfo> Friends { get; }
        IReadOnlyList<FriendRequestInfo> IncomingRequests { get; }
        IReadOnlyList<FriendRequestInfo> OutgoingRequests { get; }

        event Action OnDataChanged;

        Task<FriendsOperationResult> InitializeAsync();
        Task<FriendsOperationResult> RefreshAsync();
        Task<FriendsOperationResult> UpdatePlayerNameAsync(string newBaseName);
        Task<FriendsOperationResult> AddFriendByNameAsync(string friendTag);
        Task<FriendsOperationResult> AddFriendByIdAsync(string memberId, string displayTag = null);
        Task<FriendsOperationResult> AcceptIncomingRequestAsync(string memberId);
        Task<FriendsOperationResult> RejectIncomingRequestAsync(string memberId);
        Task<FriendsOperationResult> CancelOutgoingRequestAsync(string memberId);
        Task<FriendsOperationResult> RemoveFriendAsync(string memberId);
        Task<FriendsOperationResult> SetPresenceAsync(bool isOnline, FriendActivityPayload activity);
    }
}
