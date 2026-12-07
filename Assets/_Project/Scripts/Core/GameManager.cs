using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Persistent root coordinator that initializes core services, applies Android 60 FPS settings,
    /// manages <see cref="GameState"/>, and triggers autosaves on pause/quit.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Runtime Settings")]
        [SerializeField] private int targetFrameRate = 60;
        [SerializeField] private string activeSaveSlot = SaveSystem.DefaultSlotName;

        public GameState CurrentState { get; private set; } = GameState.Boot;
        public SaveSystem SaveSystem { get; private set; }
        public PlayerSaveData CurrentSaveData { get; private set; }
        public string ActiveSaveSlot => activeSaveSlot;
        public bool HasCommittedProgress { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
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
                ApplyPlatformPerformanceSettings();
            }

            InitializeServices();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeServices(string customSaveDirectory = null)
        {
            if (Instance == null) Instance = this;
            SaveSystem = new SaveSystem(customSaveDirectory);
            LoadGame();
        }

        public void SetState(GameState newState)
        {
            if (CurrentState == newState) return;

            GameState previous = CurrentState;
            CurrentState = newState;
            EventBus.Publish(new GameStateChangedEvent(previous, newState));
        }

        public bool HasExistingSave()
        {
            SaveSystem ??= new SaveSystem();
            return SaveSystem.HasSave(activeSaveSlot);
        }

        public SaveOperationResult StartNewGame(string archetype = "Vanguard")
        {
            SaveSystem ??= new SaveSystem();
            CurrentSaveData = PlayerSaveData.CreateDefault();
            CurrentSaveData.heroArchetype = NormalizeArchetype(archetype);
            CurrentSaveData.lastSceneName = "02_TownHub";
            HasCommittedProgress = true;
            SetState(GameState.TownHub);
            return SaveGame();
        }

        public static string NormalizeArchetype(string archetype)
        {
            if (string.IsNullOrWhiteSpace(archetype)) return "Vanguard";
            return archetype.Trim().Equals("Mystic", System.StringComparison.OrdinalIgnoreCase) ||
                   archetype.Trim().Equals("Mística", System.StringComparison.OrdinalIgnoreCase)
                ? "Mystic"
                : "Vanguard";
        }

        public SaveOperationResult SaveGame()
        {
            if (SaveSystem == null)
            {
                SaveSystem = new SaveSystem();
            }

            if (CurrentSaveData == null)
            {
                CurrentSaveData = PlayerSaveData.CreateDefault();
            }

            HasCommittedProgress = true;
            SaveOperationResult result = SaveSystem.Save(CurrentSaveData, activeSaveSlot);
            EventBus.Publish(new SaveCompletedEvent(
                result.Success,
                activeSaveSlot,
                CurrentSaveData.lastSavedUtcUnixMs,
                result.ErrorMessage ?? "Saved successfully."));

            if (!result.Success)
            {
                Debug.LogError($"[GameManager] Save failed: {result.ErrorMessage}");
            }

            return result;
        }

        public SaveLoadResult LoadGame()
        {
            if (SaveSystem == null)
            {
                SaveSystem = new SaveSystem();
            }

            SaveLoadResult result = SaveSystem.Load(activeSaveSlot);
            if (result.Success && result.Data != null)
            {
                CurrentSaveData = result.Data;
                HasCommittedProgress = !result.CreatedNew;
            }
            else if (CurrentSaveData == null)
            {
                CurrentSaveData = PlayerSaveData.CreateDefault();
                HasCommittedProgress = false;
            }

            EventBus.Publish(new SaveLoadedEvent(
                result.Success,
                result.LoadedFromBackup,
                result.CreatedNew,
                activeSaveSlot,
                result.ErrorMessage ?? "Loaded successfully."));

            if (!result.Success)
            {
                Debug.LogError($"[GameManager] Load failed: {result.ErrorMessage}");
            }

            return result;
        }

        public SaveOperationResult ApplyExternalSaveData(PlayerSaveData data)
        {
            if (data == null)
            {
                return new SaveOperationResult(false, string.Empty, string.Empty, string.Empty, "Null external save data.");
            }

            CurrentSaveData = data;
            HasCommittedProgress = true;
            return SaveGame();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && HasCommittedProgress && SaveSystem != null && CurrentSaveData != null)
            {
                SaveGame();
            }
        }

        private void OnApplicationQuit()
        {
            if (HasCommittedProgress && SaveSystem != null && CurrentSaveData != null)
            {
                SaveGame();
            }
        }

        private void ApplyPlatformPerformanceSettings()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFrameRate;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

#if UNITY_EDITOR
        [ContextMenu("Test Save: Increment Gold & Save")]
        private void EditorTestIncrementGoldAndSave()
        {
            if (SaveSystem == null)
            {
                InitializeServices();
            }

            CurrentSaveData ??= PlayerSaveData.CreateDefault();
            CurrentSaveData.gold += 100;

            SaveOperationResult result = SaveGame();
            if (result.Success)
            {
                Debug.Log($"[GameManager] Test Save OK | Gold={CurrentSaveData.gold} | Primary={result.PrimaryPath} | Backup={result.BackupPath} | SHA256={result.Checksum}");
            }
        }

        [ContextMenu("Test Save: Reload From Disk")]
        private void EditorTestReloadFromDisk()
        {
            if (SaveSystem == null)
            {
                SaveSystem = new SaveSystem();
            }

            SaveLoadResult result = LoadGame();
            Debug.Log($"[GameManager] Test Load | Success={result.Success} | FromBackup={result.LoadedFromBackup} | CreatedNew={result.CreatedNew} | Gold={CurrentSaveData?.gold ?? 0} | Level={CurrentSaveData?.level ?? 0} | Source={result.SourcePath}");
        }

        [ContextMenu("Test Save: Log Save Paths")]
        private void EditorTestLogSavePaths()
        {
            SaveSystem ??= new SaveSystem();
            Debug.Log($"[GameManager] Save Paths | Primary={SaveSystem.GetPrimaryPath(activeSaveSlot)} | Backup={SaveSystem.GetBackupPath(activeSaveSlot)}");
        }
#endif
    }
}
