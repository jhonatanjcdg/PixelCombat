using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Persistent root coordinator that initializes core services, applies the saved graphics settings,
    /// manages <see cref="GameState"/>, and triggers autosaves on pause/quit.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Runtime Settings")]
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
                enabled = false;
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
            string normArch = NormalizeArchetype(archetype);
            CurrentSaveData.CreateOrOverwriteCharacterSlot(0, normArch == "Mystic" ? "Mística" : "Vanguardia", normArch, grantStarterTools: true);
            CurrentSaveData.lastSceneName = "02_TownHub";
            HasCommittedProgress = true;
            SetState(GameState.TownHub);
            SaveOperationResult res = SaveGame();
            EventBus.Publish(new SaveLoadedEvent(res.Success, false, true, activeSaveSlot, "New game started."));
            return res;
        }

        public SaveOperationResult CreateCharacterInSlot(int slotIndex, string heroName, string archetype)
        {
            SaveSystem ??= new SaveSystem();
            if (CurrentSaveData == null)
            {
                CurrentSaveData = PlayerSaveData.CreateDefault();
            }

            CurrentSaveData.EnsureCharacterSlotsInitialized(HasCommittedProgress);
            string normArch = NormalizeArchetype(archetype);
            string resolvedName = string.IsNullOrWhiteSpace(heroName)
                ? (normArch == "Mystic" ? $"Mística {slotIndex + 1}" : $"Héroe {slotIndex + 1}")
                : heroName.Trim();

            CurrentSaveData.CreateOrOverwriteCharacterSlot(slotIndex, resolvedName, normArch, grantStarterTools: true);
            CurrentSaveData.lastSceneName = "02_TownHub";
            HasCommittedProgress = true;
            SetState(GameState.TownHub);
            SaveOperationResult res = SaveGame();
            EventBus.Publish(new SaveLoadedEvent(res.Success, false, true, activeSaveSlot, "New game started."));
            return res;
        }

        public bool SelectCharacterSlot(int slotIndex)
        {
            if (CurrentSaveData == null) return false;
            CurrentSaveData.EnsureCharacterSlotsInitialized(HasCommittedProgress);
            if (!CurrentSaveData.SwitchActiveCharacterSlot(slotIndex)) return false;
            HasCommittedProgress = true;
            SaveGame();
            return true;
        }

        public bool DeleteCharacterSlot(int slotIndex)
        {
            if (CurrentSaveData == null) return false;
            CurrentSaveData.EnsureCharacterSlotsInitialized(HasCommittedProgress);
            if (!CurrentSaveData.DeleteCharacterSlot(slotIndex)) return false;
            HasCommittedProgress = CurrentSaveData.HasAnyCreatedCharacter();
            return SaveGame().Success;
        }

        public static string NormalizeArchetype(string archetype)
        {
            if (string.IsNullOrWhiteSpace(archetype)) return "Vanguard";
            return archetype.Trim().Equals("Mystic", System.StringComparison.OrdinalIgnoreCase) ||
                   archetype.Trim().Equals("Mística", System.StringComparison.OrdinalIgnoreCase)
                ? "Mystic"
                : "Vanguard";
        }

        public SaveOperationResult SaveGame(bool updateTimestamp = true)
        {
            if (SaveSystem == null)
            {
                SaveSystem = new SaveSystem();
            }

            if (CurrentSaveData == null)
            {
                CurrentSaveData = PlayerSaveData.CreateDefault();
            }

            CurrentSaveData.smelterUnlocked = true;
            CurrentSaveData.EnsureCharacterSlotsInitialized(HasCommittedProgress);
            if (CurrentSaveData.GetCharacterSlot(CurrentSaveData.activeCharacterSlot)?.isCreated == true)
            {
                CurrentSaveData.SyncRootToActiveCharacterSlot();
            }

            HasCommittedProgress = CurrentSaveData.HasAnyCreatedCharacter();
            SaveOperationResult result = SaveSystem.Save(CurrentSaveData, activeSaveSlot, updateTimestamp);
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
                CurrentSaveData.smelterUnlocked = true;
                // An existing save with explicitly empty slots can still hold shared town progress.
                bool legacy = CurrentSaveData.characterSlots == null || CurrentSaveData.characterSlots.Count == 0;
                CurrentSaveData.EnsureCharacterSlotsInitialized(markLegacySlot0Created: !result.CreatedNew && legacy);
                HasCommittedProgress = CurrentSaveData.HasAnyCreatedCharacter();
                if (CurrentSaveData.GetCharacterSlot(CurrentSaveData.activeCharacterSlot)?.isCreated == true)
                {
                    CurrentSaveData.SyncActiveCharacterSlotToRoot();
                }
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

        public SaveOperationResult ApplyExternalSaveData(PlayerSaveData data, bool updateTimestamp = true)
        {
            if (data == null)
            {
                return new SaveOperationResult(false, string.Empty, string.Empty, string.Empty, "Null external save data.");
            }

            CurrentSaveData = data;
            HasCommittedProgress = data.HasAnyCreatedCharacter();
            return SaveGame(updateTimestamp);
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
            GraphicsQualitySettings.ApplyToRuntime();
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
