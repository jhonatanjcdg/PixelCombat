using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PixelFrontier.Core.CloudSave
{
    public readonly struct CloudSyncStatusChangedEvent : IGameEvent
    {
        public CloudSyncState State { get; }
        public string Message { get; }
        public string ProviderName { get; }

        public CloudSyncStatusChangedEvent(CloudSyncState state, string message, string providerName)
        {
            State = state;
            Message = message ?? string.Empty;
            ProviderName = providerName ?? string.Empty;
        }
    }

    public readonly struct CloudSyncConflictEvent : IGameEvent
    {
        public PlayerSaveData LocalSave { get; }
        public PlayerSaveData CloudSave { get; }
        public CloudConflictReport Report { get; }

        public CloudSyncConflictEvent(PlayerSaveData localSave, PlayerSaveData cloudSave, CloudConflictReport report)
        {
            LocalSave = localSave;
            CloudSave = cloudSave;
            Report = report;
        }
    }

    /// <summary>
    /// Coordinates synchronization between local <see cref="SaveSystem"/> and an <see cref="ICloudSaveProvider"/>.
    /// Completely safe offline: when no Project ID or network is present, falls back gracefully with zero errors.
    /// </summary>
    public sealed class CloudSaveManager : MonoBehaviour
    {
        public const string DefaultCloudSlotKey = "pf_save_slot_0";

        public static CloudSaveManager Instance { get; private set; }

        private static ICloudSaveProvider _registeredExternalProvider;

        private ICloudSaveProvider _provider;
        private bool _isSyncing;

        public CloudSyncState CurrentState { get; private set; } = CloudSyncState.Idle;
        public string StatusMessage { get; private set; } = "Nube: Lista";
        public string LastSyncDisplayTime { get; private set; } = string.Empty;
        public ICloudSaveProvider ActiveProvider => EnsureProvider();
        public PlayerSaveData PendingLocalSave { get; private set; }
        public PlayerSaveData PendingCloudSave { get; private set; }
        public CloudConflictReport PendingConflictReport { get; private set; }
        public bool HasPendingConflict => CurrentState == CloudSyncState.ConflictPending && PendingLocalSave != null && PendingCloudSave != null;

        /// <summary>
        /// Optional hook registered by gameplay layer so live managers flush into PlayerSaveData before cloud upload.
        /// </summary>
        public static Action<PlayerSaveData> OnCaptureLiveManagersToSave;

        /// <summary>
        /// Optional hook registered by gameplay layer so live managers reload after downloading a cloud save.
        /// </summary>
        public static Action<PlayerSaveData> OnApplyDownloadedSaveToManagers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _registeredExternalProvider = null;
            OnCaptureLiveManagersToSave = null;
            OnApplyDownloadedSaveToManagers = null;
        }

        public static void RegisterExternalProvider(ICloudSaveProvider provider)
        {
            _registeredExternalProvider = provider;
            if (Instance != null && provider != null)
            {
                Instance.SetProvider(provider);
            }
        }

        public static CloudSaveManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("CloudSaveManager");
            var mgr = go.AddComponent<CloudSaveManager>();
            return mgr;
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

            EnsureProvider();
            RefreshInitialStatus();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetProvider(ICloudSaveProvider provider)
        {
            _provider = provider;
            RefreshInitialStatus();
        }

        private ICloudSaveProvider EnsureProvider()
        {
            if (_provider != null) return _provider;
            if (_registeredExternalProvider != null)
            {
                _provider = _registeredExternalProvider;
                return _provider;
            }

            bool hasProjectId = !string.IsNullOrWhiteSpace(Application.cloudProjectId);
            string reason = hasProjectId
                ? "Proveedor UGS no inicializado (modo offline)."
                : "Sin Unity Project ID vinculado (guardado local activo).";
            _provider = new LocalMockCloudSaveProvider(isAvailable: false, unavailableReason: reason);
            return _provider;
        }

        private void RefreshInitialStatus()
        {
            ICloudSaveProvider p = EnsureProvider();
            if (!p.IsAvailable)
            {
                SetStatus(CloudSyncState.OfflineUnavailable, string.IsNullOrEmpty(p.UnavailableReason) ? "Nube no disponible (Offline)" : p.UnavailableReason);
            }
            else
            {
                SetStatus(CloudSyncState.Idle, $"Nube lista ({p.ProviderName})");
            }
        }

        public async Task<CloudConflictReport> SyncNowAsync(CancellationToken cancellationToken = default)
        {
            if (_isSyncing)
            {
                return new CloudConflictReport(CloudConflictDecision.NoChange, 0, 0, 0, 0, "Sincronización en curso...");
            }

            ICloudSaveProvider provider = EnsureProvider();
            if (!provider.IsAvailable)
            {
                string msg = string.IsNullOrEmpty(provider.UnavailableReason)
                    ? "Nube no disponible (Offline). Tu partida local está a salvo."
                    : provider.UnavailableReason;
                SetStatus(CloudSyncState.OfflineUnavailable, msg);
                return new CloudConflictReport(CloudConflictDecision.NoChange, 0, 0, 0, 0, msg);
            }

            _isSyncing = true;
            ClearPendingConflict();
            SetStatus(CloudSyncState.Syncing, "Sincronizando con la nube...");

            try
            {
                PlayerSaveData local = CaptureLocalSaveSnapshot();
                CloudSaveLoadResult download = await provider.DownloadSaveAsync(DefaultCloudSlotKey, cancellationToken);
                if (!download.Success)
                {
                    SetStatus(CloudSyncState.OfflineUnavailable, download.Message);
                    return new CloudConflictReport(CloudConflictDecision.NoChange, 0, 0, 0, 0, download.Message);
                }

                PlayerSaveData cloud = download.Found ? download.Data : null;
                // Compare legacy single-hero data using the same slot representation as a local load.
                cloud?.EnsureCharacterSlotsInitialized();
                CloudConflictReport report = CloudSaveConflictResolver.Resolve(local, cloud);

                switch (report.Decision)
                {
                    case CloudConflictDecision.NoChange:
                        MarkSynced("Nube sincronizada (sin cambios).");
                        break;

                    case CloudConflictDecision.UseLocal:
                        CloudSaveOpResult upload = await UploadLocalAsync(provider, local, cloud, cancellationToken);
                        if (upload.Success) MarkSynced("Progreso local subido a la nube.");
                        else SetStatus(CloudSyncState.Error, upload.Message);
                        break;

                    case CloudConflictDecision.UseCloud:
                        CloudSaveOpResult applied = ApplyCloudSaveLocally(cloud);
                        if (applied.Success) MarkSynced("Progreso descargado desde la nube.");
                        else SetStatus(CloudSyncState.Error, applied.Message);
                        break;

                    case CloudConflictDecision.ManualConflict:
                        PendingLocalSave = local;
                        PendingCloudSave = cloud;
                        PendingConflictReport = report;
                        SetStatus(CloudSyncState.ConflictPending, report.Reason);
                        EventBus.Publish(new CloudSyncConflictEvent(local, cloud, report));
                        break;
                }

                return report;
            }
            catch (Exception ex)
            {
                string err = $"Error de sincronización: {ex.Message}";
                SetStatus(CloudSyncState.Error, err);
                return new CloudConflictReport(CloudConflictDecision.NoChange, 0, 0, 0, 0, err);
            }
            finally
            {
                _isSyncing = false;
            }
        }

        public async Task<CloudSaveOpResult> ResolvePendingConflictAsync(bool keepLocal, CancellationToken cancellationToken = default)
        {
            if (_isSyncing) return new CloudSaveOpResult(false, "Sincronización en curso...");
            if (!HasPendingConflict) return new CloudSaveOpResult(false, "No hay conflictos pendientes.");

            _isSyncing = true;
            try
            {
                SetStatus(CloudSyncState.Syncing, "Resolviendo conflicto...");
                CloudSaveOpResult result = keepLocal
                    ? await UploadLocalAsync(EnsureProvider(), PendingLocalSave, PendingCloudSave, cancellationToken)
                    : ApplyCloudSaveLocally(PendingCloudSave);

                if (result.Success)
                {
                    ClearPendingConflict();
                    MarkSynced(keepLocal
                        ? "Conflicto resuelto: se conservó la partida local."
                        : "Conflicto resuelto: se aplicó la partida de la nube.");
                }
                else
                {
                    SetStatus(CloudSyncState.ConflictPending, result.Message);
                }
                return result;
            }
            catch (Exception ex)
            {
                SetStatus(CloudSyncState.ConflictPending, ex.Message);
                return new CloudSaveOpResult(false, ex.Message);
            }
            finally
            {
                _isSyncing = false;
            }
        }

        private static async Task<CloudSaveOpResult> UploadLocalAsync(ICloudSaveProvider provider,
            PlayerSaveData local, PlayerSaveData cloud, CancellationToken cancellationToken)
        {
            local.cloudRevision = Mathf.Max(local.cloudRevision, cloud != null ? cloud.cloudRevision : 0) + 1;
            local.lastSyncedCloudRevision = local.cloudRevision;
            CloudSaveOpResult upload = await provider.UploadSaveAsync(DefaultCloudSlotKey, local, cancellationToken);
            if (!upload.Success) return upload;

            // Never replace a newer save made while the provider was awaiting the network.
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentSaveData?.lastSavedUtcUnixMs != local.lastSavedUtcUnixMs)
            {
                return new CloudSaveOpResult(false, "La partida local cambió. Vuelve a sincronizar.");
            }
            SaveOperationResult saved = gm.ApplyExternalSaveData(local, updateTimestamp: false);
            return saved.Success ? upload : new CloudSaveOpResult(false, saved.ErrorMessage);
        }

        private PlayerSaveData CaptureLocalSaveSnapshot()
        {
            if (GameManager.Instance == null)
            {
                return null;
            }

            if (GameManager.Instance.CurrentSaveData == null)
            {
                GameManager.Instance.LoadGame();
            }

            PlayerSaveData current = GameManager.Instance.CurrentSaveData;
            if (current == null)
            {
                return null;
            }

            // Clone in memory WITHOUT calling SaveGame() so lastSavedUtcUnixMs is never overwritten before conflict comparison.
            string json = JsonUtility.ToJson(current);
            PlayerSaveData snapshot = JsonUtility.FromJson<PlayerSaveData>(json);
            if (snapshot == null)
            {
                return current;
            }

            OnCaptureLiveManagersToSave?.Invoke(snapshot);
            snapshot.EnsureCharacterSlotsInitialized(GameManager.Instance.HasCommittedProgress);
            if (snapshot.GetCharacterSlot(snapshot.activeCharacterSlot)?.isCreated == true)
            {
                snapshot.SyncRootToActiveCharacterSlot();
            }

            return snapshot;
        }

        private CloudSaveOpResult ApplyCloudSaveLocally(PlayerSaveData cloud)
        {
            if (cloud == null || GameManager.Instance == null)
                return new CloudSaveOpResult(false, "Partida no disponible.");

            GameManager.Instance.SaveSystem?.CreatePreCloudBackup(GameManager.Instance.ActiveSaveSlot);

            string json = JsonUtility.ToJson(cloud);
            PlayerSaveData clone = JsonUtility.FromJson<PlayerSaveData>(json);
            clone.lastSyncedCloudRevision = clone.cloudRevision;
            SaveOperationResult saved = GameManager.Instance.ApplyExternalSaveData(clone, updateTimestamp: false);
            if (!saved.Success) return new CloudSaveOpResult(false, saved.ErrorMessage);
            OnApplyDownloadedSaveToManagers?.Invoke(clone);
            return new CloudSaveOpResult(true, "Partida de la nube aplicada.");
        }

        private void ClearPendingConflict()
        {
            PendingLocalSave = null;
            PendingCloudSave = null;
            PendingConflictReport = default;
        }

        private void MarkSynced(string detail)
        {
            LastSyncDisplayTime = DateTime.Now.ToString("HH:mm:ss");
            SetStatus(CloudSyncState.Synced, $"{detail} ({LastSyncDisplayTime})");
        }

        private void SetStatus(CloudSyncState state, string message)
        {
            CurrentState = state;
            StatusMessage = message ?? string.Empty;
            string providerName = _provider != null ? _provider.ProviderName : "Offline";
            EventBus.Publish(new CloudSyncStatusChangedEvent(state, StatusMessage, providerName));
        }
    }
}
