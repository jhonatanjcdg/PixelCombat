using System;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Full Pause Menu for gameplay scenes (02_TownHub..05_Survival):
    /// Resume, Manual Save + timestamp, Live Settings (Audio, Controls, Default Auto-Attack, Haptics, FPS),
    /// 1-page Quick Guide, Return to Town (outside Town), Main Menu, and Quit.
    /// </summary>
    public sealed class PauseMenuUI : MonoBehaviour
    {
        [Header("Core Actions")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button saveButton;
        [SerializeField] private Button helpButton;
        [SerializeField] private Button returnTownButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private TextMeshProUGUI statusText;

        [Header("Live Settings")]
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Button controlModeButton;
        [SerializeField] private TextMeshProUGUI controlModeLabel;
        [SerializeField] private Button autoAttackDefaultButton;
        [SerializeField] private TextMeshProUGUI autoAttackDefaultLabel;
        [SerializeField] private Button hapticsButton;
        [SerializeField] private TextMeshProUGUI hapticsLabel;
        [SerializeField] private Button showFpsButton;
        [SerializeField] private TextMeshProUGUI showFpsLabel;

        [Header("Quick Guide & Creative Catalog")]
        [SerializeField] private GameObject helpPanel;
        [SerializeField] private Button closeHelpButton;
        [SerializeField] private Button creativeCatalogButton;
        [SerializeField] private GameObject creativeCatalogPanel;

        [Header("Scene Links (Optional)")]
        [SerializeField] private TouchControls touchControls;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private FpsCounterUI fpsCounter;

        public bool IsPaused { get; private set; }
        public string LastActionMessage { get; private set; } = string.Empty;

        private void Awake()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(ResumeGame);
            if (closeButton != null) closeButton.onClick.AddListener(ResumeGame);
            if (saveButton != null) saveButton.onClick.AddListener(HandleSaveClicked);
            if (helpButton != null) helpButton.onClick.AddListener(OpenHelpPanel);
            if (closeHelpButton != null) closeHelpButton.onClick.AddListener(CloseHelpPanel);
            if (creativeCatalogButton != null) creativeCatalogButton.onClick.AddListener(OpenCreativeCatalog);
            if (returnTownButton != null) returnTownButton.onClick.AddListener(HandleReturnToTownClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);

            if (controlModeButton != null) controlModeButton.onClick.AddListener(ToggleControlMode);
            if (autoAttackDefaultButton != null) autoAttackDefaultButton.onClick.AddListener(ToggleAutoAttackDefault);
            if (hapticsButton != null) hapticsButton.onClick.AddListener(ToggleHaptics);
            if (showFpsButton != null) showFpsButton.onClick.AddListener(ToggleShowFps);

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(AudioManager.MusicVolumePrefKey, 0.7f));
                musicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.85f));
                sfxVolumeSlider.onValueChanged.AddListener(HandleSfxVolumeChanged);
            }
        }

        private void OnDestroy()
        {
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
        }

        private void OnEnable()
        {
            if (helpPanel != null) helpPanel.SetActive(false);

            IsPaused = true;
            CoopRuntimeBridge.IsLocalInputPaused = true;

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                // Keep NGO & Relay ticks alive in Co-op so pausing never causes a timeout disconnect!
                if (Time.timeScale == 0f) Time.timeScale = 1f;
                if (statusText != null) statusText.text = "Pausa local (Co-op activo — el mundo sigue sincronizado)";
            }
            else
            {
                if (statusText != null) statusText.text = string.Empty;
                if (Application.isPlaying)
                {
                    Time.timeScale = 0f;
                }
            }

            touchControls?.ReleaseAllInputs();
            RefreshSceneSpecificButtons();
            RefreshSettingLabels();
        }

        private void OnDisable()
        {
            IsPaused = false;
            CoopRuntimeBridge.IsLocalInputPaused = false;
            if (Application.isPlaying && Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
        }

        public void InitializeForTests(
            TouchControls controls = null,
            PlayerCombat combat = null,
            FpsCounterUI fps = null,
            GameObject helpSubpanel = null,
            Button townButton = null)
        {
            touchControls = controls;
            playerCombat = combat;
            fpsCounter = fps;
            if (helpSubpanel != null) helpPanel = helpSubpanel;
            if (townButton != null) returnTownButton = townButton;
            RefreshSettingLabels();
        }

        public void OpenPause()
        {
            touchControls?.ReleaseAllInputs();
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            if (!IsPaused)
            {
                OnEnable();
            }
        }

        public void ResumeGame()
        {
            if (helpPanel != null) helpPanel.SetActive(false);
            IsPaused = false;
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Time.timeScale = 1f;
            touchControls?.ReleaseAllInputs();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Handles Android Back / Escape while pause menu is active.
        /// Closes Quick Guide subpanel first, otherwise resumes gameplay.
        /// </summary>
        public void HandleBackPressed()
        {
            if (helpPanel != null && helpPanel.activeSelf)
            {
                CloseHelpPanel();
                return;
            }
            ResumeGame();
        }

        public void ToggleControlMode()
        {
            int next = PlayerPrefs.GetInt(TouchDirectionPad.ControlModePrefKey, 0) == 0 ? 1 : 0;
            PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, next);
            touchControls?.RefreshControlMode();
            RefreshSettingLabels();
        }

        public void ToggleAutoAttackDefault()
        {
            bool next = PlayerPrefs.GetInt(PlayerCombat.DefaultAutoAttackPrefKey, 0) != 1;
            PlayerPrefs.SetInt(PlayerCombat.DefaultAutoAttackPrefKey, next ? 1 : 0);
            playerCombat?.SetAutoAttack(next);
            RefreshSettingLabels();
        }

        public void ToggleHaptics()
        {
            bool next = PlayerPrefs.GetInt(GameFeelManager.HapticsPrefKey, 1) != 1;
            PlayerPrefs.SetInt(GameFeelManager.HapticsPrefKey, next ? 1 : 0);
            RefreshSettingLabels();
        }

        public void ToggleShowFps()
        {
            bool next = PlayerPrefs.GetInt(FpsCounterUI.ShowFpsPrefKey, 0) != 1;
            PlayerPrefs.SetInt(FpsCounterUI.ShowFpsPrefKey, next ? 1 : 0);
            if (fpsCounter != null)
            {
                fpsCounter.SetEnabledPreference(next);
            }
            RefreshSettingLabels();
        }

        public void OpenHelpPanel()
        {
            if (helpPanel != null) helpPanel.SetActive(true);
        }

        public void CloseHelpPanel()
        {
            if (helpPanel != null) helpPanel.SetActive(false);
        }

        public void OpenCreativeCatalog()
        {
            if (creativeCatalogPanel == null) return;
            ResumeGame();
            if (UIModalManager.Instance != null)
            {
                UIModalManager.Instance.OpenModal(creativeCatalogPanel);
            }
            else
            {
                creativeCatalogPanel.SetActive(true);
            }
        }

        public SaveOperationResult SaveAllSystemsNow(string overrideLastSceneName = null)
        {
            if (GameManager.Instance == null)
            {
                SetStatus("GameManager no disponible.");
                return new SaveOperationResult(false, string.Empty, string.Empty, string.Empty, "Missing GameManager");
            }

            PlayerSaveData save = GameManager.Instance.CurrentSaveData;
            if (save != null)
            {
                string targetLastScene = !string.IsNullOrEmpty(overrideLastSceneName)
                    ? overrideLastSceneName
                    : SceneManager.GetActiveScene().name;
                if (!string.IsNullOrEmpty(targetLastScene) && targetLastScene != "00_Boot" && targetLastScene != "01_MainMenu")
                {
                    save.lastSceneName = targetLastScene;
                }
                InventoryManager.Instance?.SaveToPlayerData(save);
                EquipmentManager.Instance?.SaveToPlayerData(save);
                SmeltingSystem.Instance?.SaveToPlayerData(save);
                PetHatchery.Instance?.SaveToPlayerData(save);
                QuestManager.Instance?.SaveToPlayerData(save);
            }

            SaveOperationResult res = GameManager.Instance.SaveGame();
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            SetStatus(res.Success
                ? $"Partida guardada ({stamp})."
                : $"Error al guardar: {res.ErrorMessage}");
            return res;
        }

        private void HandleSaveClicked()
        {
            SaveAllSystemsNow();
        }

        private void HandleReturnToTownClicked()
        {
            SaveAndLoadScene("02_TownHub");
        }

        private void HandleMainMenuClicked()
        {
            SaveAndLoadScene("01_MainMenu");
        }

        private void SaveAndLoadScene(string sceneName)
        {
            if (helpPanel != null) helpPanel.SetActive(false);
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Time.timeScale = 1f;
            touchControls?.ReleaseAllInputs();

            PlayerStats stats = playerCombat != null
                ? playerCombat.GetComponent<PlayerStats>()
                : FindAnyObjectByType<PlayerStats>();
            bool wasDead = stats != null && !stats.IsAlive;
            if (wasDead)
            {
                stats.CancelAutoRespawnForManualSceneChange();
                string activeScene = SceneManager.GetActiveScene().name;
                if ((activeScene == "03_Exploration" || activeScene == "04_Arena" || activeScene == "05_Survival") &&
                    GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    int penalty = Mathf.RoundToInt(PixelFrontier.World.WorldSelectionState.SessionGoldEarned * 0.15f);
                    if (penalty > 0)
                    {
                        GameManager.Instance.CurrentSaveData.gold = Mathf.Max(0, GameManager.Instance.CurrentSaveData.gold - penalty);
                    }
                    PixelFrontier.World.WorldSelectionState.SessionGoldEarned = 0;
                }
            }

            string overrideLastScene = (wasDead || sceneName == "02_TownHub") ? "02_TownHub" : null;
            SaveAllSystemsNow(overrideLastScene);
            gameObject.SetActive(false);

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                if (sceneName == "02_TownHub")
                {
                    if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostRequestPortalTransition != null &&
                        CoopRuntimeBridge.OnHostRequestPortalTransition(string.Empty, 0, "02_TownHub"))
                    {
                        return;
                    }
                    if (CoopRuntimeBridge.IsCoopClient && CoopRuntimeBridge.OnClientLeaveCoopAndReturnSolo != null &&
                        CoopRuntimeBridge.OnClientLeaveCoopAndReturnSolo())
                    {
                        return;
                    }
                }
                else if (sceneName == "01_MainMenu")
                {
                    CoopRuntimeBridge.OnLeaveCoopSessionSilent?.Invoke();
                }
            }

            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(sceneName, useFade: true);
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private void HandleQuitClicked()
        {
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Time.timeScale = 1f;
            touchControls?.ReleaseAllInputs();
            SaveAllSystemsNow();
            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                CoopRuntimeBridge.OnLeaveCoopSessionSilent?.Invoke();
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleMusicVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(AudioManager.MusicVolumePrefKey, val);
            AudioManager.Instance?.SetMusicVolume(val);
        }

        private void HandleSfxVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, val);
            AudioManager.Instance?.SetSfxVolume(val);
        }

        private void RefreshSceneSpecificButtons()
        {
            if (returnTownButton == null) return;
            string activeScene = SceneManager.GetActiveScene().name;
            bool showReturnTown = activeScene != "02_TownHub" && activeScene != "01_MainMenu" && activeScene != "00_Boot";
            returnTownButton.gameObject.SetActive(showReturnTown);
        }

        private void RefreshSettingLabels()
        {
            if (controlModeLabel != null)
            {
                bool floating = PlayerPrefs.GetInt(TouchDirectionPad.ControlModePrefKey, 0) == 1;
                controlModeLabel.text = floating ? "Controles: Joystick Flotante" : "Controles: D-Pad Deslizable";
            }
            if (autoAttackDefaultLabel != null)
            {
                bool auto = PlayerPrefs.GetInt(PlayerCombat.DefaultAutoAttackPrefKey, 0) == 1;
                autoAttackDefaultLabel.text = auto ? "Auto-Attack Base: ON" : "Auto-Attack Base: OFF";
            }
            if (hapticsLabel != null)
            {
                bool hap = PlayerPrefs.GetInt(GameFeelManager.HapticsPrefKey, 1) == 1;
                hapticsLabel.text = hap ? "Vibración Táctil: ON" : "Vibración Táctil: OFF";
            }
            if (showFpsLabel != null)
            {
                bool fps = PlayerPrefs.GetInt(FpsCounterUI.ShowFpsPrefKey, 0) == 1;
                showFpsLabel.text = fps ? "Mostrar FPS: ON" : "Mostrar FPS: OFF";
            }

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(AudioManager.MusicVolumePrefKey, 0.7f));
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.85f));
            }
        }

        private void SetStatus(string msg)
        {
            LastActionMessage = msg;
            if (statusText != null) statusText.text = msg;
        }
    }
}
