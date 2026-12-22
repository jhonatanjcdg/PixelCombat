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

        private GameObject _accStripRoot;
        private TextMeshProUGUI _accUiScaleText;
        private TextMeshProUGUI _accTextScaleText;
        private TextMeshProUGUI _accTouchScaleText;
        private TextMeshProUGUI _accTouchOpacityText;
        private TextMeshProUGUI _accLeftHandText;
        private TextMeshProUGUI _accShakeText;
        private TextMeshProUGUI _accMinimapText;
        private TextMeshProUGUI _accSymbolsText;
        private TextMeshProUGUI _accOffsetText;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this);
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(resumeButton, kit?.play);
            IconUI.Action(saveButton, kit?.scroll);
            IconUI.Action(helpButton, kit?.search);
            IconUI.Action(returnTownButton, kit?.map);
            IconUI.Action(mainMenuButton, kit?.settings);
            IconUI.Action(quitButton, kit?.exit);
            IconUI.Action(controlModeButton, kit?.gear);
            IconUI.Action(autoAttackDefaultButton, kit?.sword);
            IconUI.Action(hapticsButton, kit?.dash);
            IconUI.Action(showFpsButton, kit?.spark);
            IconUI.Action(creativeCatalogButton, kit?.bag);
            EnsureAccessibilityControls();
            UIStyleToolkit.AlignAudioSlider(musicVolumeSlider);
            UIStyleToolkit.AlignAudioSlider(sfxVolumeSlider);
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
        }

        private void OnEnable()
        {
            if (helpPanel != null) helpPanel.SetActive(false);

            IsPaused = true;
            if (statusText != null) statusText.text = CoopRuntimeBridge.IsCoopSessionActive
                ? "Pausa local (cooperativo activo — el mundo sigue sincronizado)" : string.Empty;
            RefreshSceneSpecificButtons();
            RefreshSettingLabels();
        }

        private void OnDisable()
        {
            IsPaused = false;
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
            if (UIModalManager.Instance != null) UIModalManager.Instance.OpenModal(gameObject);
            else
            {
                touchControls?.ReleaseAllInputs();
                gameObject.SetActive(true);
                UIModalManager.SetStandalonePause(true);
            }
            IsPaused = gameObject.activeSelf;
        }

        public void ResumeGame()
        {
            if (helpPanel != null) helpPanel.SetActive(false);
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else
            {
                gameObject.SetActive(false);
                UIModalManager.SetStandalonePause(false);
            }
            IsPaused = false;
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
            UIAccessibilitySettings.HapticsEnabled = next;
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
            if (helpPanel == null) return;
            UIStyleToolkit.ApplyModalTheme(helpPanel.transform);
            helpPanel.SetActive(true);
        }

        public void CloseHelpPanel()
        {
            if (helpPanel != null) helpPanel.SetActive(false);
        }

        public void OpenCreativeCatalog()
        {
            if (!CreativeItemsUI.IsCreativeModeAllowed)
            {
                SetStatus("Catálogo creativo deshabilitado en versión de publicación.");
                return;
            }
            if (creativeCatalogPanel == null) return;
            if (UIModalManager.Instance != null)
            {
                UIModalManager.Instance.OpenModal(creativeCatalogPanel);
            }
            else
            {
                ResumeGame();
                creativeCatalogPanel.SetActive(true);
            }
        }

        public SaveOperationResult SaveAllSystemsNow(string overrideLastSceneName = null)
        {
            if (GameManager.Instance == null)
            {
                SetStatus("Partida no disponible.");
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
                PixelFrontier.World.FarmingSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.World.TownProgressionSystem.Instance?.SaveToPlayerData(save);
                ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
            }

            SaveOperationResult res = GameManager.Instance.SaveGame();
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            SetStatus(res.Success
                ? $"Partida guardada ({stamp})."
                : "No se pudo guardar la partida. Comprueba el espacio disponible.");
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
            ResumeGame();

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

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                // v0.7.1 Independent Co-op Return: returning to 02_TownHub teleports ONLY the local player
                // without dragging or disconnecting teammates! Only leaving to MainMenu closes Co-op.
                if (sceneName == "01_MainMenu")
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
            ResumeGame();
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
            if (creativeCatalogButton != null)
            {
                creativeCatalogButton.gameObject.SetActive(CreativeItemsUI.IsCreativeModeAllowed);
            }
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
                controlModeLabel.text = floating ? "Controles: palanca flotante" : "Controles: cruceta deslizable";
            }
            if (autoAttackDefaultLabel != null)
            {
                bool auto = PlayerPrefs.GetInt(PlayerCombat.DefaultAutoAttackPrefKey, 0) == 1;
                autoAttackDefaultLabel.text = auto ? "Auto-Ataque: SÍ" : "Auto-Ataque: NO";
            }
            if (hapticsLabel != null)
            {
                bool hap = PlayerPrefs.GetInt(GameFeelManager.HapticsPrefKey, 1) == 1 && UIAccessibilitySettings.HapticsEnabled;
                hapticsLabel.text = hap ? "Vibración: SÍ" : "Vibración: NO";
            }
            if (showFpsLabel != null)
            {
                bool fps = PlayerPrefs.GetInt(FpsCounterUI.ShowFpsPrefKey, 0) == 1;
                showFpsLabel.text = fps ? "Mostrar FPS: SÍ" : "Mostrar FPS: NO";
            }
            RefreshAccessibilityStripLabels();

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

        private void EnsureAccessibilityControls()
        {
            if (_accStripRoot != null || resumeButton == null) return;

            var area = transform.Find("AccessibilityQuickStrip") as RectTransform;
            if (area == null) return;
            _accStripRoot = area.gameObject;
            var grid = _accStripRoot.GetComponent<GridLayoutGroup>();
            if (grid == null) grid = _accStripRoot.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(278f, 42f);
            grid.spacing = new Vector2(10f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            _accUiScaleText = CreatePauseAccBtn(_accStripRoot.transform, "UiScale", () =>
            {
                UIAccessibilitySettings.UiScale = UIAccessibilitySettings.UiScale >= 1.20f ? 0.85f : UIAccessibilitySettings.UiScale + 0.15f;
                RefreshSettingLabels();
            });
            _accTextScaleText = CreatePauseAccBtn(_accStripRoot.transform, "TextScale", () =>
            {
                UIAccessibilitySettings.TextScale = UIAccessibilitySettings.TextScale >= 1.30f ? 0.90f : UIAccessibilitySettings.TextScale + 0.15f;
                RefreshSettingLabels();
            });
            _accTouchScaleText = CreatePauseAccBtn(_accStripRoot.transform, "TouchScale", () =>
            {
                UIAccessibilitySettings.ControlsScale = UIAccessibilitySettings.ControlsScale >= 1.35f ? 0.80f : UIAccessibilitySettings.ControlsScale + 0.15f;
                RefreshSettingLabels();
            });
            _accTouchOpacityText = CreatePauseAccBtn(_accStripRoot.transform, "TouchOpacity", () =>
            {
                UIAccessibilitySettings.ControlsOpacity = UIAccessibilitySettings.ControlsOpacity <= 0.45f ? 1.0f : UIAccessibilitySettings.ControlsOpacity - 0.20f;
                RefreshSettingLabels();
            });
            _accLeftHandText = CreatePauseAccBtn(_accStripRoot.transform, "LeftHand", () =>
            {
                UIAccessibilitySettings.LeftHandedMode = !UIAccessibilitySettings.LeftHandedMode;
                RefreshSettingLabels();
            });
            _accShakeText = CreatePauseAccBtn(_accStripRoot.transform, "Shake", () =>
            {
                UIAccessibilitySettings.ScreenShakeEnabled = !UIAccessibilitySettings.ScreenShakeEnabled;
                RefreshSettingLabels();
            });
            _accMinimapText = CreatePauseAccBtn(_accStripRoot.transform, "Minimap", () =>
            {
                UIAccessibilitySettings.MinimapVisible = !UIAccessibilitySettings.MinimapVisible;
                RefreshSettingLabels();
            });
            _accSymbolsText = CreatePauseAccBtn(_accStripRoot.transform, "Symbols", () =>
            {
                UIAccessibilitySettings.ColorblindSymbolsEnabled = !UIAccessibilitySettings.ColorblindSymbolsEnabled;
                RefreshSettingLabels();
            });
            _accOffsetText = CreatePauseAccBtn(area, "OffsetY", () =>
            {
                UIAccessibilitySettings.CycleControlsOffset();
                RefreshAccessibilityStripLabels();
            });
            UIStyleToolkit.ApplyModalTheme(_accStripRoot.transform);
            UIStyleToolkit.AttachClickFeedback(_accStripRoot.transform);
            RefreshAccessibilityStripLabels();
        }

        private static TextMeshProUGUI CreatePauseAccBtn(Transform parent, string name, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Acc_{name}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = UIStyleToolkit.WoodCardBg;
            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(4f, 2f);
            lrt.offsetMax = new Vector2(-4f, -2f);
            var tmp = lblGo.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 17f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = UIStyleToolkit.ParchmentBright;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void RefreshAccessibilityStripLabels()
        {
            if (_accUiScaleText != null) _accUiScaleText.text = $"UI: {Mathf.RoundToInt(UIAccessibilitySettings.UiScale * 100f)}%";
            if (_accTextScaleText != null) _accTextScaleText.text = $"Texto: {Mathf.RoundToInt(UIAccessibilitySettings.TextScale * 100f)}%";
            if (_accTouchScaleText != null) _accTouchScaleText.text = $"Botones: {Mathf.RoundToInt(UIAccessibilitySettings.ControlsScale * 100f)}%";
            if (_accTouchOpacityText != null) _accTouchOpacityText.text = $"Opacidad: {Mathf.RoundToInt(UIAccessibilitySettings.ControlsOpacity * 100f)}%";
            if (_accLeftHandText != null) _accLeftHandText.text = UIAccessibilitySettings.LeftHandedMode ? "Zurdo: SÍ" : "Zurdo: NO";
            if (_accShakeText != null) _accShakeText.text = UIAccessibilitySettings.ScreenShakeEnabled ? "Sacudida: SÍ" : "Sacudida: NO";
            if (_accMinimapText != null) _accMinimapText.text = UIAccessibilitySettings.MinimapVisible ? "Mapa: SÍ" : "Mapa: NO";
            if (_accOffsetText != null) _accOffsetText.text = $"Altura táctil: {UIAccessibilitySettings.ControlsOffsetY:+0;-0;0}";
            if (_accSymbolsText != null) _accSymbolsText.text = UIAccessibilitySettings.ColorblindSymbolsEnabled ? "Símbolos: SÍ" : "Símbolos: NO";
        }
    }
}
