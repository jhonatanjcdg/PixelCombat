using PixelFrontier.Combat;
using PixelFrontier.Core;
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

        private void Awake()
        {
            if (autoAttackButton != null)
            {
                autoAttackButton.onClick.AddListener(HandleAutoAttackClicked);
            }
        }

        private void OnDestroy()
        {
            if (autoAttackButton != null)
            {
                autoAttackButton.onClick.RemoveListener(HandleAutoAttackClicked);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Subscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickupCollected);

            RefreshInitialCounters();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerVitalsChangedEvent>(HandleVitalsChanged);
            EventBus.Unsubscribe<AutoAttackToggledEvent>(HandleAutoAttackToggled);
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickupCollected);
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
            if (woodCountText != null) woodCountText.text = PickupItem.GetSessionCount("wood").ToString();
            if (stoneCountText != null) stoneCountText.text = PickupItem.GetSessionCount("stone").ToString();
            if (gelatinCountText != null) gelatinCountText.text = PickupItem.GetSessionCount("gelatin").ToString();
        }
    }
}
