using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Exponential backoff reconnection policy for Co-op sessions (Phase 9).
    /// Prevents infinite retry loops and guarantees clean fallback to solo/town without data loss.
    /// </summary>
    public sealed class CoopReconnectionPolicy
    {
        public const int MaxAttempts = 4;

        public string LastRoomCode { get; private set; } = string.Empty;
        public int AttemptCount { get; private set; }
        public bool CanRetry => !string.IsNullOrEmpty(LastRoomCode) && AttemptCount < MaxAttempts;

        public static float ComputeBackoffSeconds(int attempt)
        {
            int idx = Mathf.Clamp(attempt, 1, MaxAttempts) - 1;
            return 1.5f * Mathf.Pow(2f, idx); // 1.5s, 3s, 6s, 12s
        }

        public void SetActiveRoomCode(string roomCode)
        {
            if (!string.IsNullOrEmpty(roomCode)) LastRoomCode = roomCode;
        }

        public float RecordDisconnect(string roomCode)
        {
            if (!string.IsNullOrEmpty(roomCode)) LastRoomCode = roomCode;
            AttemptCount++;
            return CanRetry ? ComputeBackoffSeconds(AttemptCount) : -1f;
        }

        public void RecordReconnectSuccess()
        {
            AttemptCount = 0;
        }

        public void Reset()
        {
            LastRoomCode = string.Empty;
            AttemptCount = 0;
        }
    }
}
