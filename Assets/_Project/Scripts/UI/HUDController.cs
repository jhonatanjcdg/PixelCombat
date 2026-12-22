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
        [SerializeField] private UnityEngine.UI.Image xpFillImage;
        [SerializeField] private TextMeshProUGUI levelBadgeText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI tokenCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        private float _targetHpFill = 1f;
        private float _hpTrailHoldTimer;

        [Header("Auto-Attack Toggle")]
        [SerializeField] private UnityEngine.UI.Button autoAttackButton;
        [SerializeField] private UnityEngine.UI.Image autoAttackBackground;
        [SerializeField] private UnityEngine.UI.Image autoAttackIconImage;
        [SerializeField] private Sprite autoAttackOnBgSprite;
        [SerializeField] private Sprite autoAttackOffBgSprite;
        [SerializeField] private Sprite autoAttackOnIconSprite;
        [SerializeField] private Sprite autoAttackOffIconSprite;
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
        [SerializeField] private GameObject questNotificationBadge;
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

        [Header("Phase 6 Android HUD (Minimap & Quest Tracker)")]
        [SerializeField] private MinimapHUD minimapHud;
        [SerializeField] private QuestTrackerHUD questTrackerHud;

        public MinimapHUD Minimap => minimapHud;
        public QuestTrackerHUD QuestTracker => questTrackerHud;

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
            EventBus.Subscribe<PlayerXpChangedEvent>(HandleXpChanged);
            EventBus.Subscribe<PlayerLevelUpEvent>(HandleLevelUp);
            EventBus.Subscribe<QuestsUpdatedEvent>(HandleQuestsUpdated);

            EnsureDiscreteXpBar();
            EnsurePhase6HudWidgets();
            ApplyModeVisibility(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            UIAccessibilitySettings.OnSettingsChanged += HandleAccessibilityChanged;
            RefreshInitialCounters();
            RefreshHeroPortrait();
            RefreshCurrencyCounters();
            RefreshXpDisplay();
            RefreshQuestBadge();
        }

        private void OnDisable()
        {
            UIAccessibilitySettings.OnSettingsChanged -= HandleAccessibilityChanged;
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
            EventBus.Unsubscribe<PlayerXpChangedEvent>(HandleXpChanged);
            EventBus.Unsubscribe<PlayerLevelUpEvent>(HandleLevelUp);
            EventBus.Unsubscribe<QuestsUpdatedEvent>(HandleQuestsUpdated);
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
                    if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(pausePanel);
                    else pausePanel.SetActive(false);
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
            if (UIModalManager.Instance != null) return UIModalManager.Instance.HasOpenModal;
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
            if (UIModalManager.Instance != null)
            {
                UIModalManager.Instance.CloseAllModals();
                return;
            }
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
            UIAccessibilitySettings.ApplyAllToScene();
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
            if (interactPromptText != null)
            {
                interactPromptText.color = new Color32(249, 242, 213, 255);
                interactPromptText.fontStyle |= FontStyles.Bold;
            }

            foreach (Image image in GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null) continue;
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
                    case "Btn_Skill1":
                    case "Btn_Skill2":
                    case "CoopButton":
                    case "FriendsButton":
                        ModalVisualTheme.ApplyHudFrame(image, Trim.Azure, action: true);
                        break;
                    case "Btn_Dodge":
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
            UIAccessibilitySettings.RestoreTextMetrics(label);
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

        private void EnsureDiscreteXpBar()
        {
            if (xpFillImage != null || mpFillImage == null) return;
            Transform parent = mpFillImage.transform.parent;
            if (parent == null) return;

            var bgGo = new GameObject("XPBarBackground", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            var bgRect = (RectTransform)bgGo.transform;
            RectTransform mpRect = mpFillImage.rectTransform;
            bgRect.anchorMin = new Vector2(mpRect.anchorMin.x, Mathf.Max(0f, mpRect.anchorMin.y - 0.08f));
            bgRect.anchorMax = new Vector2(mpRect.anchorMax.x, mpRect.anchorMin.y);
            bgRect.offsetMin = new Vector2(mpRect.offsetMin.x, -7f);
            bgRect.offsetMax = new Vector2(mpRect.offsetMax.x, -2f);
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.10f, 0.14f, 0.78f);

            var fillGo = new GameObject("XPBarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgGo.transform, false);
            var fillRect = (RectTransform)fillGo.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            xpFillImage = fillGo.GetComponent<Image>();
            xpFillImage.type = Image.Type.Filled;
            xpFillImage.fillMethod = Image.FillMethod.Horizontal;
            xpFillImage.color = new Color(0.32f, 0.86f, 0.62f, 0.95f);
            xpFillImage.fillAmount = 0f;
        }

        private void HandleXpChanged(PlayerXpChangedEvent evt)
        {
            if (xpFillImage != null)
            {
                xpFillImage.fillAmount = evt.XpToNext > 0 ? Mathf.Clamp01((float)evt.CurrentXp / evt.XpToNext) : 1f;
            }
            if (levelBadgeText != null)
            {
                levelBadgeText.text = $"Nv.{evt.Level}";
            }
        }

        private void HandleLevelUp(PlayerLevelUpEvent evt)
        {
            if (levelBadgeText != null)
            {
                levelBadgeText.text = $"Nv.{evt.NewLevel}";
            }
            RefreshXpDisplay();
        }

        private void RefreshXpDisplay()
        {
            PlayerSaveData save = GameManager.Instance?.CurrentSaveData;
            if (save == null) return;
            int level = Mathf.Max(1, save.level);
            int req = PlayerProgression.GetXpRequiredForNextLevel(level);
            if (xpFillImage != null)
            {
                xpFillImage.fillAmount = req > 0 ? Mathf.Clamp01((float)save.experience / req) : 1f;
            }
            if (levelBadgeText != null)
            {
                levelBadgeText.text = $"Nv.{level}";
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
            RefreshQuestBadge();
        }

        private void HandleQuestsUpdated(QuestsUpdatedEvent evt)
        {
            RefreshQuestBadge();
        }

        private void RefreshQuestBadge()
        {
            if (questNotificationBadge == null) return;
            var qm = PixelFrontier.Quests.QuestManager.Instance;
            if (qm == null)
            {
                questNotificationBadge.SetActive(false);
                return;
            }
            var current = qm.GetCurrentQuest();
            bool ready = current != null && qm.AreObjectivesReady(current, InventoryManager.Instance);
            questNotificationBadge.SetActive(ready);
        }

        private void HandleInteractPromptChanged(InteractPromptChangedEvent evt)
        {
            if (interactButtonRoot != null)
            {
                interactButtonRoot.SetActive(evt.IsVisible);
            }
            if (interactPromptText != null)
            {
                interactPromptText.text = UIPlatformHints.FormatInteractPrompt(evt.PromptText);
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
            if (pausePanel == null) return;
            if (UIModalManager.Instance != null) UIModalManager.Instance.ToggleModal(pausePanel);
            else if (pauseMenu == null) pausePanel.SetActive(!pausePanel.activeSelf);
            else if (pausePanel.activeSelf) pauseMenu.ResumeGame();
            else pauseMenu.OpenPause();
        }

        private void UpdateAutoAttackVisual(bool enabled)
        {
            if (autoAttackBackground != null)
            {
                if (autoAttackOnBgSprite != null && autoAttackOffBgSprite != null)
                {
                    autoAttackBackground.sprite = enabled ? autoAttackOnBgSprite : autoAttackOffBgSprite;
                    autoAttackBackground.type = Image.Type.Simple;
                    autoAttackBackground.color = Color.white;
                }
                else
                {
                    ModalVisualTheme.ApplyHudFrame(autoAttackBackground, enabled ? Trim.Jade : Trim.Azure, action: true);
                    // Color remains a tint so combat mode is also distinguishable from adjacent buttons.
                    autoAttackBackground.color = Color.Lerp(Color.white, enabled ? autoOnColor : autoOffColor, 0.18f);
                }
            }
            if (autoAttackIconImage != null && autoAttackOnIconSprite != null && autoAttackOffIconSprite != null)
            {
                autoAttackIconImage.sprite = enabled ? autoAttackOnIconSprite : autoAttackOffIconSprite;
                autoAttackIconImage.color = enabled ? Color.white : new Color(0.78f, 0.82f, 0.90f, 0.90f);
                autoAttackIconImage.preserveAspect = true;
            }
            if (autoAttackLabel != null)
            {
                if (autoAttackIconImage != null && autoAttackOnIconSprite != null)
                {
                    autoAttackLabel.gameObject.SetActive(false);
                }
                else
                {
                    autoAttackLabel.text = enabled ? "AUTO: SÍ" : "AUTO: NO";
                }
            }
        }

        private void HandleAccessibilityChanged()
        {
            RefreshXpDisplay();
            questTrackerHud?.Refresh();
            if (minimapHud != null) minimapHud.SetVisible(UIAccessibilitySettings.MinimapVisible);
        }

        private void EnsurePhase6HudWidgets()
        {
            Transform parent = transform.Find("SafeAreaRoot") ?? transform;
            if (minimapHud == null)
            {
                minimapHud = GetComponentInChildren<MinimapHUD>(true);
                if (minimapHud == null && Application.isPlaying)
                {
                    var mapGo = new GameObject("MinimapHUD", typeof(RectTransform));
                    mapGo.transform.SetParent(parent, false);
                    minimapHud = mapGo.AddComponent<MinimapHUD>();
                }
            }
            if (questTrackerHud == null)
            {
                questTrackerHud = GetComponentInChildren<QuestTrackerHUD>(true);
                if (questTrackerHud == null && Application.isPlaying)
                {
                    var qGo = new GameObject("QuestTrackerHUD", typeof(RectTransform));
                    qGo.transform.SetParent(parent, false);
                    questTrackerHud = qGo.AddComponent<QuestTrackerHUD>();
                }
            }
            if (minimapHud != null) PositionWidget(minimapHud.transform as RectTransform, true);
            if (questTrackerHud != null) PositionWidget(questTrackerHud.transform as RectTransform, false);
        }

        public static void PositionWidget(RectTransform widget, bool map)
        {
            if (widget == null) return;
            widget.anchorMin = widget.anchorMax = widget.pivot = new Vector2(map ? 1f : 0f, 1f);
            widget.anchoredPosition = map ? new Vector2(-16f, -88f) : new Vector2(16f, -162f);
            widget.sizeDelta = map ? new Vector2(280f, 32f) : new Vector2(336f, 58f);
        }

        public void ApplyModeVisibility(string sceneName)
        {
            bool isTown = sceneName == "02_TownHub";
            bool isArena = sceneName == "04_Arena";
            bool isSurvival = sceneName == "05_Survival";
            bool isCombatScene = !isTown && sceneName != "01_MainMenu" && sceneName != "00_Boot";

            if (autoAttackButton != null)
            {
                autoAttackButton.gameObject.SetActive(isCombatScene);
            }
            if (modeClockText != null)
            {
                modeClockText.gameObject.SetActive(isArena || isSurvival);
            }
            if (bossBarRoot != null && isTown)
            {
                bossBarRoot.SetActive(false);
            }

            SetCounterRowActive(woodCountText, false);
            SetCounterRowActive(stoneCountText, false);
            SetCounterRowActive(gelatinCountText, false);
            Transform rc = transform.Find("SafeAreaRoot/TopRightPanel/ResourceCounters");
            if (rc != null && rc.gameObject.activeSelf) rc.gameObject.SetActive(false);

            if (minimapHud != null) minimapHud.ApplySceneVisibility(sceneName);
            if (questTrackerHud != null) questTrackerHud.gameObject.SetActive(sceneName != "01_MainMenu" && sceneName != "00_Boot");
        }

        private static void SetCounterRowActive(TextMeshProUGUI label, bool active)
        {
            if (label == null) return;
            GameObject target = label.transform.parent != null && label.transform.parent.name.Contains("Chip")
                ? label.transform.parent.gameObject
                : label.gameObject;
            if (target.activeSelf != active) target.SetActive(active);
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
