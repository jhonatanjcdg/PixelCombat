using System.Threading;
using System.Threading.Tasks;

namespace PixelFrontier.Core.CloudSave
{
    public enum CloudSyncState
    {
        Idle,
        OfflineUnavailable,
        Syncing,
        Synced,
        ConflictPending,
        Error
    }

    public readonly struct CloudSaveOpResult
    {
        public bool Success { get; }
        public string Message { get; }

        public CloudSaveOpResult(bool success, string message)
        {
            Success = success;
            Message = message ?? string.Empty;
        }
    }

    public readonly struct CloudSaveLoadResult
    {
        public bool Success { get; }
        public bool Found { get; }
        public PlayerSaveData Data { get; }
        public string Message { get; }

        public CloudSaveLoadResult(bool success, bool found, PlayerSaveData data, string message)
        {
            Success = success;
            Found = found;
            Data = data;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// Abstraction over cloud persistence backends (UGS Cloud Save, local mock, or offline fallback).
    /// </summary>
    public interface ICloudSaveProvider
    {
        string ProviderName { get; }
        bool IsAvailable { get; }
        string UnavailableReason { get; }

        Task<CloudSaveOpResult> UploadSaveAsync(string slotKey, PlayerSaveData data, CancellationToken cancellationToken = default);
        Task<CloudSaveLoadResult> DownloadSaveAsync(string slotKey, CancellationToken cancellationToken = default);
    }
}
