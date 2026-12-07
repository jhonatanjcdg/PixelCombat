using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.UI
{
    public sealed class MainMenuUI : MonoBehaviour
    {
        public const string MusicVolumePrefKey = "PF_MusicVolume";
        public const string SfxVolumePrefKey = "PF_SfxVolume";
        public const string ControlModePrefKey = "PF_ControlMode"; // 0 = D-Pad, 1 = Joystick Flotante

        [Header("Main Buttons")]
        [SerializeField] private UnityEngine.UI.Button continueButton;
        [SerializeField] private TextMeshProUGUI continueInfoText;
        [SerializeField] private GameObject continueCurrencyStrip;
        [SerializeField] private TextMeshProUGUI continueGoldText;
        [SerializeField] private TextMeshProUGUI continueTokenText;
        [SerializeField] private UnityEngine.UI.Button newGameButton;
        [SerializeField] private UnityEngine.UI.Button coopButton;
        [SerializeField] private UnityEngine.UI.Button friendsButton;
        [SerializeField] private UnityEngine.UI.Button settingsButton;
        [SerializeField] private UnityEngine.UI.Button quitButton;

        [Header("Co-op & Friends Panels (Phase 5B)")]
        [SerializeField] private GameObject coopLobbyPanel;
        [SerializeField] private GameObject friendsPanel;

        [Header("New Game Archetype Panel")]
        [SerializeField] private GameObject newGamePanel;
        [SerializeField] private UnityEngine.UI.Button vanguardButton;
        [SerializeField] private UnityEngine.UI.Button mysticButton;
        [SerializeField] private UnityEngine.UI.Button closeNewGameButton;

        [Header("Settings Panel")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private UnityEngine.UI.Slider musicVolumeSlider;
        [SerializeField] private UnityEngine.UI.Slider sfxVolumeSlider;
        [SerializeField] private UnityEngine.UI.Button controlModeButton;
        [SerializeField] private TextMeshProUGUI controlModeLabel;
        [SerializeField] private UnityEngine.UI.Button closeSettingsButton;

        private void Awake()
        {
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinueClicked);
            if (newGameButton != null) newGameButton.onClick.AddListener(OpenNewGamePanel);
            if (coopButton != null) coopButton.onClick.AddListener(OpenCoopPanel);
            if (friendsButton != null) friendsButton.onClick.AddListener(OpenFriendsPanel);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettingsPanel);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);

            if (vanguardButton != null) vanguardButton.onClick.AddListener(() => StartNewGameWithArchetype("Vanguard"));
            if (mysticButton != null) mysticButton.onClick.AddListener(() => StartNewGameWithArchetype("Mystic"));
            if (closeNewGameButton != null) closeNewGameButton.onClick.AddListener(() => { if (newGamePanel != null) newGamePanel.SetActive(false); });

            if (closeSettingsButton != null) closeSettingsButton.onClick.AddListener(() => { if (settingsPanel != null) settingsPanel.SetActive(false); });
            if (controlModeButton != null) controlModeButton.onClick.AddListener(ToggleControlMode);

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(MusicVolumePrefKey, 0.7f));
                musicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(SfxVolumePrefKey, 0.85f));
                sfxVolumeSlider.onValueChanged.AddListener(HandleSfxVolumeChanged);
            }
        }

        private void Start()
        {
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);

            RefreshContinueButton();
            RefreshControlModeLabel();
        }

        private void OnDestroy()
        {
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (UIModalManager.Instance != null && UIModalManager.Instance.HasOpenModal)
                {
                    UIModalManager.Instance.CloseAllModals();
                    return;
                }
                if (friendsPanel != null && friendsPanel.activeSelf) friendsPanel.SetActive(false);
                else if (coopLobbyPanel != null && coopLobbyPanel.activeSelf) coopLobbyPanel.SetActive(false);
                else if (newGamePanel != null && newGamePanel.activeSelf) newGamePanel.SetActive(false);
                else if (settingsPanel != null && settingsPanel.activeSelf) settingsPanel.SetActive(false);
            }
        }

        public void RefreshContinueButton()
        {
            bool hasSave = GameManager.Instance != null && GameManager.Instance.HasExistingSave();
            if (continueButton != null)
            {
                continueButton.interactable = hasSave;
            }
            if (continueInfoText != null)
            {
                if (hasSave && GameManager.Instance.CurrentSaveData != null)
                {
                    PlayerSaveData d = GameManager.Instance.CurrentSaveData;
                    string arch = d.heroArchetype == "Mystic" ? "Mística" : "Vanguardia";
                    if (continueGoldText != null || continueTokenText != null)
                    {
                        continueInfoText.text = $"Partida: {arch} (Nv.{Mathf.Max(1, d.level)})";
                        if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(true);
                        if (continueGoldText != null) continueGoldText.text = d.gold.ToString();
                        if (continueTokenText != null) continueTokenText.text = d.survivalTokens.ToString();
                    }
                    else
                    {
                        continueInfoText.text = $"Partida guardada: {arch} (Nv.{Mathf.Max(1, d.level)})";
                    }
                }
                else
                {
                    continueInfoText.text = "Sin partida guardada";
                    if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(false);
                }
            }
        }

        public void StartNewGameWithArchetype(string archetype)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartNewGame(archetype);
                PlayerSaveData fresh = GameManager.Instance.CurrentSaveData;

                InventoryManager.Instance?.LoadFromPlayerData(fresh);
                if (EquipmentManager.Instance != null && InventoryManager.Instance != null)
                {
                    EquipmentManager.Instance.LoadFromPlayerData(fresh, InventoryManager.Instance.ItemDatabase);
                }
                SmeltingSystem.Instance?.LoadFromPlayerData(fresh);
                PetHatchery.Instance?.LoadFromPlayerData(fresh);
                QuestManager.Instance?.LoadFromPlayerData(fresh);
            }

            LoadTargetScene("02_TownHub");
        }

        private void HandleContinueClicked()
        {
            if (GameManager.Instance == null || !GameManager.Instance.HasExistingSave()) return;
            GameManager.Instance.LoadGame();
            string scene = SceneLoader.ResolveContinueScene(GameManager.Instance.CurrentSaveData);
            GameManager.Instance.SetState(scene == "02_TownHub" ? GameState.TownHub : GameState.Exploring);
            LoadTargetScene(scene);
        }

        private void OpenNewGamePanel()
        {
            if (UIModalManager.Instance != null && newGamePanel != null)
            {
                UIModalManager.Instance.OpenModal(newGamePanel);
                return;
            }
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (newGamePanel != null) newGamePanel.SetActive(true);
        }

        private void OpenCoopPanel()
        {
            if (UIModalManager.Instance != null && coopLobbyPanel != null)
            {
                UIModalManager.Instance.OpenModal(coopLobbyPanel);
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(true);
        }

        private void OpenFriendsPanel()
        {
            if (UIModalManager.Instance != null && friendsPanel != null)
            {
                UIModalManager.Instance.OpenModal(friendsPanel);
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(true);
        }

        private void OpenSettingsPanel()
        {
            if (UIModalManager.Instance != null && settingsPanel != null)
            {
                UIModalManager.Instance.OpenModal(settingsPanel);
                RefreshControlModeLabel();
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(true);
            RefreshControlModeLabel();
        }

        private void HandleMusicVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(MusicVolumePrefKey, Mathf.Clamp01(val));
            PlayerPrefs.Save();
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMusicVolume(val);
            }
        }

        private void HandleSfxVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(SfxVolumePrefKey, Mathf.Clamp01(val));
            PlayerPrefs.Save();
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetSfxVolume(val);
            }
        }

        private void ToggleControlMode()
        {
            int next = PlayerPrefs.GetInt(ControlModePrefKey, 0) == 0 ? 1 : 0;
            PlayerPrefs.SetInt(ControlModePrefKey, next);
            PlayerPrefs.Save();
            RefreshControlModeLabel();
        }

        private void RefreshControlModeLabel()
        {
            if (controlModeLabel == null) return;
            int mode = PlayerPrefs.GetInt(ControlModePrefKey, 0);
            controlModeLabel.text = mode == 0 ? "Controles: D-Pad Táctil" : "Controles: Joystick Flotante";
        }

        private static void LoadTargetScene(string sceneName)
        {
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(sceneName, useFade: true);
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private static void HandleQuitClicked()
        {
            Application.Quit();
        }
    }
}
