using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.World;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Player References")]
        [SerializeField] private PlayerCombat playerCombat;

        [Header("Vital Bars")]
        [SerializeField] private UnityEngine.UI.Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpValueText;
        [SerializeField] private UnityEngine.UI.Image mpFillImage;
        [SerializeField] private TextMeshProUGUI mpValueText;
        [SerializeField] private UnityEngine.UI.Image spFillImage;
        [SerializeField] private TextMeshProUGUI spValueText;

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
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Subscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Subscribe<InteractPromptChangedEvent>(HandleInteractPromptChanged);
            EventBus.Subscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Subscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
            EventBus.Subscribe<DayNightChangedEvent>(HandleDayNightChanged);

            RefreshInitialCounters();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Unsubscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Unsubscribe<InteractPromptChangedEvent>(HandleInteractPromptChanged);
            EventBus.Unsubscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Unsubscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
            EventBus.Unsubscribe<DayNightChangedEvent>(HandleDayNightChanged);
        }

        private void Start()
        {
            if (playerCombat != null)
            {
                UpdateAutoAttackVisual(playerCombat.IsAutoAttackEnabled);
            }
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
            if (hpFillImage != null)
            {
                hpFillImage.fillAmount = evt.MaxHP > 0 ? Mathf.Clamp01((float)evt.CurrentHP / evt.MaxHP) : 0f;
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

            if (spFillImage != null)
            {
                spFillImage.fillAmount = evt.MaxSP > 0f ? Mathf.Clamp01(evt.CurrentSP / evt.MaxSP) : 0f;
            }
            if (spValueText != null)
            {
                spValueText.text = $"{Mathf.FloorToInt(evt.CurrentSP)}/{Mathf.RoundToInt(evt.MaxSP)}";
            }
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
            modeClockText.text = $"Día {evt.DayNumber} · {phase} {min:00}:{sec:00} | Tokens: {evt.SurvivalTokens}";
        }

        private void ToggleInventoryPanel()
        {
            if (inventoryPanel != null)
            {
                inventoryPanel.SetActive(!inventoryPanel.activeSelf);
            }
        }

        private void TogglePausePanel()
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(!pausePanel.activeSelf);
            }
        }

        private void UpdateAutoAttackVisual(bool enabled)
        {
            if (autoAttackBackground != null)
            {
                autoAttackBackground.color = enabled ? autoOnColor : autoOffColor;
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
