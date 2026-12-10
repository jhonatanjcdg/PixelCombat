using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Trim = PixelFrontier.UI.ModalVisualTheme.Trim;

namespace PixelFrontier.UI
{
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private PlayerCombat playerCombat;

        [Header("Vital Bars & Hero Portrait (v0.7.1: HP & MP only)")]
        [SerializeField] private UnityEngine.UI.Image heroPortraitImage;
        [SerializeField] private Sprite vanguardPortraitSprite;
        [SerializeField] private Sprite mysticPortraitSprite;
        [SerializeField] private UnityEngine.UI.Image hpTrailFillImage;
        [SerializeField] private UnityEngine.UI.Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpValueText;
        [SerializeField] private UnityEngine.UI.Image mpFillImage;
        [SerializeField] private TextMeshProUGUI mpValueText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI tokenCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        private float _targetHpFill = 1f;
        private float _hpTrailHoldTimer;

        [Header("Auto-Attack Toggle")]
        [SerializeField] private UnityEngine.UI.Button autoAttackButton;
        [SerializeField] private UnityEngine.UI.Image autoAttackBackground;
        [SerializeField] private TextMeshProUGUI autoAttackLabel;
        [SerializeField] private Color autoOffColor = new(0.18f, 0.21f, 0.28f, 0.92f);
        [SerializeField] private Color autoOnColor = new(0.16f, 0.62f, 0.34f, 0.95f);

        [Header("Session Resource Counters")]
        [SerializeField] private TextMeshProUGUI woodCountText;
        [SerializeField] private TextMeshProUGUI stoneCountText;
        [SerializeField] private TextMeshProUGUI gelatinCountText;

        [Header("Panels & Prompts (Phase 2)")]
        [SerializeField] private UnityEngine.UI.Button inventoryButton;
        [SerializeField] private UnityEngine.UI.Button pauseButton;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject interactButtonRoot;
        [SerializeField] private TextMeshProUGUI interactPromptText;

        [Header("Pause, Back Navigation & Extras (Phase 5A Final)")]
        [SerializeField] private PauseMenuUI pauseMenu;
        [SerializeField] private TouchControls touchControls;
        [SerializeField] private GameObject[] modalPanels;

        private InputAction _backAction;

        [Header("Mode Clock & Boss Bar (Phase 3)")]
        [SerializeField] private TextMeshProUGUI modeClockText;
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private TextMeshProUGUI bossNameText;
        [SerializeField] private UnityEngine.UI.Image bossHpFill;

        private void Awake()
        {
            if (autoAttackButton != null)
            {
                autoAttackButton.onClick.AddListener(HandleAutoAttackClicked);
            }
            if (inventoryButton != null)
            {
                inventoryButton.onClick.AddListener(ToggleInventoryPanel);
            }
            if (pauseButton != null)
            {
                pauseButton.onClick.AddListener(TogglePausePanel);
            }
            if (interactButtonRoot != null)
            {
                interactButtonRoot.SetActive(false);
            }

            _backAction = new InputAction("Back", InputActionType.Button);
            _backAction.AddBinding("<Keyboard>/escape");
        }

        private void OnDestroy()
        {
            if (autoAttackButton != null)
            {
                autoAttackButton.onClick.RemoveListener(HandleAutoAttackClicked);
            }
            if (inventoryButton != null)
            {
                inventoryButton.onClick.RemoveListener(ToggleInventoryPanel);
            }
            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveListener(TogglePausePanel);
            }
            _backAction?.Dispose();
        }

        private void OnEnable()
        {
            _backAction?.Enable();
            EventBus.Subscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Subscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Subscribe<EconomyChangedEvent>(HandleEconomyChanged);
            EventBus.Subscribe<InteractPromptChangedEvent>(HandleInteractPromptChanged);
            EventBus.Subscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Subscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
            EventBus.Subscribe<DayNightChangedEvent>(HandleDayNightChanged);

            RefreshInitialCounters();
            RefreshHeroPortrait();
            RefreshCurrencyCounters();
        }

        private void OnDisable()
        {
            _backAction?.Disable();
            EventBus.Unsubscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Unsubscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Unsubscribe<EconomyChangedEvent>(HandleEconomyChanged);
            EventBus.Unsubscribe<InteractPromptChangedEvent>(HandleInteractPromptChanged);
            EventBus.Unsubscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Unsubscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
            EventBus.Unsubscribe<DayNightChangedEvent>(HandleDayNightChanged);
        }

        private void Update()
        {
            if (_backAction != null && _backAction.WasPressedThisFrame())
            {
                HandleBackInput();
            }

            if (hpTrailFillImage != null)
            {
                if (_hpTrailHoldTimer > 0f)
                {
                    _hpTrailHoldTimer -= Time.unscaledDeltaTime;
                }
                else if (hpTrailFillImage.fillAmount > _targetHpFill)
                {
                    hpTrailFillImage.fillAmount = Mathf.MoveTowards(hpTrailFillImage.fillAmount, _targetHpFill, 0.55f * Time.unscaledDeltaTime);
                }
                else if (hpTrailFillImage.fillAmount < _targetHpFill)
                {
                    hpTrailFillImage.fillAmount = _targetHpFill;
                }
            }
        }

        public void InitializeForTests(PauseMenuUI pause, GameObject pauseRoot, TouchControls controls, GameObject[] modals)
        {
            pauseMenu = pause;
            pausePanel = pauseRoot;
            touchControls = controls;
            modalPanels = modals;
        }

        public bool HandleBackInput()
        {
            if (pausePanel != null && pausePanel.activeSelf)
            {
                if (pauseMenu != null)
                {
                    pauseMenu.HandleBackPressed();
                }
                else
                {
                    Time.timeScale = 1f;
                    pausePanel.SetActive(false);
                }
                touchControls?.ReleaseAllInputs();
                return true;
            }

            if (HasAnyOpenModal())
            {
                CloseAllModalPanels();
                touchControls?.ReleaseAllInputs();
                return true;
            }

            TogglePausePanel();
            return true;
        }

        public bool HasAnyOpenModal()
        {
            if (UIModalManager.Instance != null && UIModalManager.Instance.HasOpenModal) return true;
            if (inventoryPanel != null && inventoryPanel.activeSelf) return true;
            if (modalPanels != null)
            {
                for (int i = 0; i < modalPanels.Length; i++)
                {
                    if (modalPanels[i] != null && modalPanels[i].activeSelf)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public void CloseAllModalPanels()
        {
            UIModalManager.Instance?.CloseAllModals();
            if (inventoryPanel != null && inventoryPanel.activeSelf) inventoryPanel.SetActive(false);
            if (modalPanels != null)
            {
                for (int i = 0; i < modalPanels.Length; i++)
                {
                    if (modalPanels[i] != null && modalPanels[i].activeSelf)
                    {
                        modalPanels[i].SetActive(false);
                    }
                }
            }
        }

        private void Start()
        {
            StyleGameplayHud();
            if (playerCombat != null)
            {
                UpdateAutoAttackVisual(playerCombat.IsAutoAttackEnabled);
            }
        }

        private void StyleGameplayHud()
        {
            if (hpFillImage != null) hpFillImage.color = new Color32(233, 77, 101, 255);
            if (mpFillImage != null) mpFillImage.color = new Color32(79, 163, 249, 255);
            StyleHudNumber(hpValueText, Color.white);
            StyleHudNumber(mpValueText, Color.white);
            StyleHudNumber(goldCountText, new Color32(255, 221, 144, 255));
            StyleHudNumber(tokenCountText, new Color32(141, 242, 221, 255));
            StyleHudNumber(gemCountText, new Color32(232, 176, 253, 255));
            StyleHudNumber(woodCountText, Color.white);
            StyleHudNumber(stoneCountText, Color.white);
            StyleHudNumber(gelatinCountText, Color.white);
            if (modeClockText != null && modeClockText.name == "TownClockLabel")
            {
                RectTransform label = modeClockText.rectTransform;
                var badge = new GameObject("TownClockBacking", typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)badge.transform;
                rect.SetParent(label.parent, false);
                rect.SetSiblingIndex(label.GetSiblingIndex());
                rect.anchorMin = label.anchorMin;
                rect.anchorMax = label.anchorMax;
                rect.pivot = label.pivot;
                rect.anchoredPosition = label.anchoredPosition + Vector2.up * 4f;
                rect.sizeDelta = new Vector2(284f, label.sizeDelta.y + 8f);
                var backing = badge.GetComponent<Image>();
                backing.raycastTarget = false;
                ModalVisualTheme.ApplyHudFrame(backing, Trim.Brass);
                modeClockText.color = new Color32(255, 226, 164, 255);
            }
            if (interactPromptText != null)
            {
                interactPromptText.color = new Color32(249, 242, 213, 255);
                interactPromptText.fontStyle |= FontStyles.Bold;
            }

            foreach (Image image in GetComponentsInChildren<Image>(true))
            {
                switch (image.name)
                {
                    case "VitalsPanel":
                    case "HudGoldChip":
                    case "HudTokenChip":
                    case "HudGemChip":
                    case "TopRightPanel":
                    case "ResourceCounters":
                        ModalVisualTheme.ApplyHudFrame(image, Trim.Brass);
                        break;
                    case "CoopButton":
                    case "FriendsButton":
                        ModalVisualTheme.ApplyHudFrame(image, Trim.Azure, action: true);
                        break;
                    case "QuestsButton":
                    case "InteractButton":
                        ModalVisualTheme.ApplyHudFrame(image, Trim.Jade, action: true);
                        break;
                    case "InventoryButton":
                    case "PauseButton":
                        ModalVisualTheme.ApplyHudFrame(image, Trim.Brass, action: true);
                        break;
                }
            }
        }

        private static void StyleHudNumber(TMP_Text label, Color color)
        {
            if (label == null) return;
            label.color = color;
            label.fontStyle |= FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMax = Mathf.Max(label.fontSize, label.fontSizeMax) * 1.15f;
            label.fontSizeMin = Mathf.Min(label.fontSize, label.fontSizeMax) * 0.75f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void HandleAutoAttackClicked()
        {
            if (playerCombat != null)
            {
                playerCombat.ToggleAutoAttack();
            }
        }

        private void HandleVitalsChanged(PlayerVitalsChangedEvent evt)
        {
            float hpRatio = evt.MaxHP > 0 ? Mathf.Clamp01((float)evt.CurrentHP / evt.MaxHP) : 0f;
            if (hpRatio < _targetHpFill - 0.001f)
            {
                _hpTrailHoldTimer = 0.28f;
            }
            else if (hpTrailFillImage != null && hpRatio > hpTrailFillImage.fillAmount)
            {
                hpTrailFillImage.fillAmount = hpRatio;
            }
            _targetHpFill = hpRatio;

            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = hpRatio;
            }
            if (hpValueText != null)
            {
                hpValueText.text = $"{evt.CurrentHP}/{evt.MaxHP}";
            }

            if (mpFillImage != null)
            {
                mpFillImage.fillAmount = evt.MaxMP > 0 ? Mathf.Clamp01((float)evt.CurrentMP / evt.MaxMP) : 0f;
            }
            if (mpValueText != null)
            {
                mpValueText.text = $"{evt.CurrentMP}/{evt.MaxMP}";
            }
        }

        private void HandleEconomyChanged(EconomyChangedEvent evt)
        {
            RefreshCurrencyCounters();
        }

        private void RefreshHeroPortrait()
        {
            if (heroPortraitImage == null) return;
            string arch = GameManager.Instance?.CurrentSaveData?.heroArchetype ?? "Vanguard";
            Sprite sp = arch == "Mystic" && mysticPortraitSprite != null
                ? mysticPortraitSprite
                : vanguardPortraitSprite;
            if (sp != null)
            {
                heroPortraitImage.sprite = sp;
                heroPortraitImage.preserveAspect = true;
                heroPortraitImage.enabled = true;
            }
        }

        private void RefreshCurrencyCounters()
        {
            PlayerSaveData save = GameManager.Instance?.CurrentSaveData;
            if (goldCountText != null) goldCountText.text = (save != null ? save.gold : 0).ToString();
            if (tokenCountText != null) tokenCountText.text = (save != null ? save.survivalTokens : 0).ToString();
            if (gemCountText != null) gemCountText.text = (save != null ? save.gems : 0).ToString();
        }

        private void HandleAutoAttackToggled(AutoAttackToggledEvent evt)
        {
            UpdateAutoAttackVisual(evt.IsEnabled);
        }

        private void HandlePickupCollected(PickupCollectedEvent evt)
        {
            switch (evt.ItemId)
            {
                case "wood":
                    if (woodCountText != null) woodCountText.text = evt.NewTotal.ToString();
                    break;
                case "stone":
                    if (stoneCountText != null) stoneCountText.text = evt.NewTotal.ToString();
                    break;
                case "gelatin":
                    if (gelatinCountText != null) gelatinCountText.text = evt.NewTotal.ToString();
                    break;
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            RefreshInitialCounters();
            RefreshCurrencyCounters();
        }

        private void HandleInteractPromptChanged(InteractPromptChangedEvent evt)
        {
            if (interactButtonRoot != null)
            {
                interactButtonRoot.SetActive(evt.IsVisible);
            }
            if (interactPromptText != null)
            {
                interactPromptText.text = evt.PromptText;
            }
        }

        private void HandleArenaTimerChanged(ArenaTimerChangedEvent evt)
        {
            if (modeClockText == null) return;
            if (evt.Victory)
            {
                modeClockText.text = "ARENA COMPLETADA";
                return;
            }
            if (evt.BossSpawned)
            {
                modeClockText.text = "JEFE EN ARENA";
                return;
            }

            int totalSec = Mathf.CeilToInt(evt.RemainingSeconds);
            int min = totalSec / 60;
            int sec = totalSec % 60;
            modeClockText.text = $"ARENA {min:00}:{sec:00}";
        }

        private void HandleBossHealthChanged(BossHealthChangedEvent evt)
        {
            if (bossBarRoot != null)
            {
                bossBarRoot.SetActive(evt.IsActive);
            }
            if (bossNameText != null)
            {
                bossNameText.text = evt.BossName;
            }
            if (bossHpFill != null)
            {
                bossHpFill.fillAmount = evt.MaxHP > 0 ? Mathf.Clamp01((float)evt.CurrentHP / evt.MaxHP) : 0f;
            }
        }

        private void HandleDayNightChanged(DayNightChangedEvent evt)
        {
            if (modeClockText == null) return;
            int totalSec = Mathf.CeilToInt(evt.RemainingSeconds);
            int min = totalSec / 60;
            int sec = totalSec % 60;
            string phase = evt.IsNight ? "NOCHE" : "DÍA";
            modeClockText.text = $"Día {evt.DayNumber} · {phase} {min:00}:{sec:00}";
            RefreshCurrencyCounters();
        }

        private void ToggleInventoryPanel()
        {
            if (inventoryPanel != null)
            {
                if (UIModalManager.Instance != null)
                {
                    UIModalManager.Instance.ToggleModal(inventoryPanel);
                    return;
                }

                bool open = !inventoryPanel.activeSelf;
                inventoryPanel.SetActive(open);
                if (open)
                {
                    touchControls?.ReleaseAllInputs();
                    EventBus.Publish(new UiModalOpenedEvent());
                }
            }
        }

        private void TogglePausePanel()
        {
            if (pausePanel != null)
            {
                bool open = !pausePanel.activeSelf;
                touchControls?.ReleaseAllInputs();
                if (open)
                {
                    if (pauseMenu != null) pauseMenu.OpenPause();
                    else pausePanel.SetActive(true);
                    EventBus.Publish(new UiModalOpenedEvent());
                }
                else
                {
                    if (pauseMenu != null) pauseMenu.ResumeGame();
                    else pausePanel.SetActive(false);
                }
            }
        }

        private void UpdateAutoAttackVisual(bool enabled)
        {
            if (autoAttackBackground != null)
            {
                ModalVisualTheme.ApplyHudFrame(autoAttackBackground, enabled ? Trim.Jade : Trim.Azure, action: true);
                // Color remains a tint so combat mode is also distinguishable from adjacent buttons.
                autoAttackBackground.color = Color.Lerp(Color.white, enabled ? autoOnColor : autoOffColor, 0.18f);
            }
            if (autoAttackLabel != null)
            {
                autoAttackLabel.text = enabled ? "AUTO: ON" : "AUTO: OFF";
            }
        }

        private void RefreshInitialCounters()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                if (woodCountText != null) woodCountText.text = inv.GetItemCount("wood").ToString();
                if (stoneCountText != null) stoneCountText.text = inv.GetItemCount("stone").ToString();
                if (gelatinCountText != null) gelatinCountText.text = inv.GetItemCount("gelatin").ToString();
                return;
            }

            if (woodCountText != null) woodCountText.text = PickupItem.GetSessionCount("wood").ToString();
            if (stoneCountText != null) stoneCountText.text = PickupItem.GetSessionCount("stone").ToString();
            if (gelatinCountText != null) gelatinCountText.text = PickupItem.GetSessionCount("gelatin").ToString();
        }
    }
}
