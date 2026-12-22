using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Displays clear feedback and immediate action buttons ("Ir al Pueblo" / "Menú Principal")
    /// whenever the player falls in combat, preventing confusion during post-death transition.
    /// Must live on an active parent (e.g. HUDCanvas) with <see cref="panelRoot"/> initially inactive.
    /// </summary>
    public sealed class DeathPanelUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private Button returnTownButton;
        [SerializeField] private TextMeshProUGUI returnTownButtonLabel;
        [SerializeField] private Button mainMenuButton;

        [Header("Scene Links (Optional)")]
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private TouchControls touchControls;
        [SerializeField] private HUDController hudController;

        private int _lastDisplayedSeconds = -1;
        private bool _navigatingAway;
        private bool _isTeamWipe;
        private RectTransform _deathCard;
        private Vector2 _lastOverlaySize;

        private void Awake()
        {
            if (returnTownButton != null) returnTownButton.onClick.AddListener(HandleReturnToTownClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            if (panelRoot != null && titleText != null && titleText.transform.parent is RectTransform card
                && card.parent == panelRoot.transform)
            {
                _deathCard = card;
                ModalVisualTheme.ApplyOverlay(panelRoot.transform, card);
            }
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (returnTownButton != null) returnTownButton.onClick.RemoveListener(HandleReturnToTownClicked);
            if (mainMenuButton != null) mainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerDiedEvent>(HandlePlayerDied);
            EventBus.Subscribe<CoopLocalPlayerRevivedEvent>(HandleCoopRevived);
            EventBus.Subscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
            if (playerStats != null && !playerStats.IsAlive && panelRoot != null && !panelRoot.activeSelf)
            {
                ShowDeathOverlay();
            }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerDiedEvent>(HandlePlayerDied);
            EventBus.Unsubscribe<CoopLocalPlayerRevivedEvent>(HandleCoopRevived);
            EventBus.Unsubscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
        }

        public void InitializeForTests(
            GameObject root,
            PlayerStats stats,
            Button townBtn = null,
            Button menuBtn = null,
            TouchControls controls = null,
            HUDController hud = null)
        {
            InitializeForTests(root, stats, controls, hud, null, null, townBtn, menuBtn, null);
        }

        public void InitializeForTests(
            GameObject root,
            PlayerStats stats,
            TouchControls controls,
            HUDController hud,
            TextMeshProUGUI title,
            TextMeshProUGUI msg,
            Button townBtn,
            Button menuBtn,
            TextMeshProUGUI townLbl)
        {
            panelRoot = root;
            playerStats = stats;
            touchControls = controls;
            hudController = hud;
            titleText = title;
            messageText = msg;
            returnTownButton = townBtn;
            mainMenuButton = menuBtn;
            returnTownButtonLabel = townLbl;

            EventBus.Unsubscribe<PlayerDiedEvent>(HandlePlayerDied);
            EventBus.Subscribe<PlayerDiedEvent>(HandlePlayerDied);

            if (returnTownButton != null)
            {
                returnTownButton.onClick.RemoveListener(HandleReturnToTownClicked);
                returnTownButton.onClick.AddListener(HandleReturnToTownClicked);
            }
            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveListener(HandleMainMenuClicked);
                mainMenuButton.onClick.AddListener(HandleMainMenuClicked);
            }
        }

        private void Update()
        {
            if (panelRoot == null || !panelRoot.activeSelf)
            {
                return;
            }

            if (_deathCard != null && panelRoot.transform is RectTransform overlay && overlay.rect.size != _lastOverlaySize)
            {
                UIStyleToolkit.ApplyMobileModalLayout(_deathCard);
                _lastOverlaySize = overlay.rect.size;
            }
            if (_navigatingAway) return;

            PlayerStats stats = ResolvePlayerStats();
            if (stats != null && stats.IsAlive)
            {
                CloseDeathOverlay();
                return;
            }

            UpdateCountdownMessage(stats);
        }

        private void HandlePlayerDied(PlayerDiedEvent evt)
        {
            if (SceneManager.GetActiveScene().name == "05_Survival" &&
                !CoopRuntimeBridge.IsCoopSessionActive &&
                SurvivalSessionManager.Instance != null)
            {
                ResolvePlayerStats()?.CancelAutoRespawnForManualSceneChange();
                SurvivalSessionManager.Instance.FinalizeRun(GameManager.Instance?.CurrentSaveData, out _);
                return;
            }
            ShowDeathOverlay();
        }

        private void HandleCoopRevived(CoopLocalPlayerRevivedEvent evt)
        {
            _isTeamWipe = false;
            _navigatingAway = false;
            CloseDeathOverlay();
        }

        private void HandleCoopTeamWipe(CoopTeamWipeEvent evt)
        {
            _isTeamWipe = true;
            _navigatingAway = true;
            OpenDeathOverlay();
            if (titleText != null) titleText.text = "¡EQUIPO DERROTADO!";
            if (returnTownButton != null) returnTownButton.gameObject.SetActive(false);
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(false);
            if (messageText != null)
            {
                messageText.text = !string.IsNullOrWhiteSpace(evt.Message)
                    ? evt.Message
                    : "¡Todo el equipo ha caído! Volviendo juntos al Pueblo (-15% oro de sesión)...";
            }
        }

        private void OpenDeathOverlay()
        {
            if (panelRoot == null) return;
            if (UIModalManager.Instance != null)
            {
                UIModalManager.Instance.OpenModal(panelRoot, nonDismissible: true);
                return;
            }
            touchControls?.ReleaseAllInputs();
            hudController?.CloseAllModalPanels();
            panelRoot.SetActive(true);
        }

        private void CloseDeathOverlay()
        {
            if (panelRoot == null) return;
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(panelRoot, force: true);
            else panelRoot.SetActive(false);
        }

        public void ShowDeathOverlay()
        {
            _navigatingAway = false;
            _isTeamWipe = false;
            _lastDisplayedSeconds = -1;

            OpenDeathOverlay();

            bool isCoop = CoopRuntimeBridge.IsCoopSessionActive;
            bool isTown = SceneManager.GetActiveScene().name == "02_TownHub";

            if (returnTownButton != null) returnTownButton.gameObject.SetActive(!isCoop);
            if (mainMenuButton != null) mainMenuButton.gameObject.SetActive(!isCoop);

            if (titleText != null)
            {
                titleText.text = isCoop ? "ESTÁS CAÍDO (MODO CO-OP)" : "HAS CAÍDO EN COMBATE";
            }
            if (returnTownButtonLabel != null)
            {
                returnTownButtonLabel.text = isTown ? "REVIVIR EN EL PUEBLO" : "IR AL PUEBLO AHORA";
            }

            UpdateCountdownMessage(ResolvePlayerStats(), forceRefresh: true);
        }

        private void UpdateCountdownMessage(PlayerStats stats, bool forceRefresh = false)
        {
            if (messageText == null || _isTeamWipe) return;

            int sec = stats != null ? Mathf.Max(0, Mathf.CeilToInt(stats.RemainingRespawnSeconds)) : 0;
            if (!forceRefresh && sec == _lastDisplayedSeconds)
            {
                return;
            }
            _lastDisplayedSeconds = sec;

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                string prompt = UIPlatformHints.FormatInteractPrompt("Un compañero puede acercarse y pulsar [E] Revivir.");
                messageText.text = sec > 0
                    ? $"{prompt}\nReaparición automática en el punto inicial en {sec} s..."
                    : "Reapareciendo en el punto inicial...";
                return;
            }

            bool isTown = SceneManager.GetActiveScene().name == "02_TownHub";
            if (isTown)
            {
                messageText.text = sec > 0
                    ? $"Reviviendo en el centro del Pueblo en {sec} s..."
                    : UIPlatformHints.FormatInteractPrompt("Pulsa Revivir para continuar.");
            }
            else
            {
                messageText.text = sec > 0
                    ? $"Penalización justa: -15% oro de la sesión (conservas tu equipo e ítems).\nVolviendo al Pueblo automáticamente en {sec} s..."
                    : UIPlatformHints.FormatInteractPrompt("Pulsa Ir al Pueblo o Menú Principal para continuar.");
            }
        }

        public void HandleReturnToTownClicked()
        {
            if (_navigatingAway) return;

            PlayerStats stats = ResolvePlayerStats();
            bool isTown = SceneManager.GetActiveScene().name == "02_TownHub";
            if (isTown && stats != null)
            {
                touchControls?.ReleaseAllInputs();
                stats.RespawnInTownNow();
                CloseDeathOverlay();
                return;
            }

            _navigatingAway = true;
            touchControls?.ReleaseAllInputs();
            CloseDeathOverlay();

            if (stats != null)
            {
                stats.TriggerReturnToTownOnDeath();
                return;
            }

            SaveDeadRunStateForTown();
            LoadSceneClean("02_TownHub");
        }

        public void HandleMainMenuClicked()
        {
            if (_navigatingAway) return;
            _navigatingAway = true;

            touchControls?.ReleaseAllInputs();

            PlayerStats stats = ResolvePlayerStats();
            stats?.CancelAutoRespawnForManualSceneChange();
            SaveDeadRunStateForTown();

            CloseDeathOverlay();
            LoadSceneClean("01_MainMenu");
        }

        private void SaveDeadRunStateForTown()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                string activeScene = SceneManager.GetActiveScene().name;
                if (activeScene == "03_Exploration" || activeScene == "04_Arena" || activeScene == "05_Survival")
                {
                    int penalty = Mathf.RoundToInt(WorldSelectionState.SessionGoldEarned * 0.15f);
                    if (penalty > 0)
                    {
                        save.gold = Mathf.Max(0, save.gold - penalty);
                    }
                    WorldSelectionState.SessionGoldEarned = 0;
                }

                InventoryManager.Instance?.SaveToPlayerData(save);
                EquipmentManager.Instance?.SaveToPlayerData(save);
                SmeltingSystem.Instance?.SaveToPlayerData(save);
                PetHatchery.Instance?.SaveToPlayerData(save);
                QuestManager.Instance?.SaveToPlayerData(save);
                FarmingSystem.Instance?.SaveToPlayerData(save);
                TownProgressionSystem.Instance?.SaveToPlayerData(save);
                ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
                save.lastSceneName = "02_TownHub";
                GameManager.Instance.SaveGame();
            }
        }

        private void LoadSceneClean(string sceneName)
        {
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(sceneName, useFade: true);
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private PlayerStats ResolvePlayerStats()
        {
            if (playerStats == null)
            {
                playerStats = FindAnyObjectByType<PlayerStats>();
            }
            return playerStats;
        }
    }
}
