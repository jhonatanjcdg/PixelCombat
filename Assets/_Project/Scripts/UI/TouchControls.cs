using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class TouchControls : MonoBehaviour
    {
        public const string ControlModePrefKey = TouchDirectionPad.ControlModePrefKey;
        public const string TouchScalePrefKey = "PF_TouchScale";
        public const string TouchOpacityPrefKey = "PF_TouchOpacity";
        public const string TouchLeftHandedPrefKey = "PF_TouchLeftHanded";
        public const string TouchOffsetYPrefKey = "PF_TouchOffsetY";

        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private TouchDirectionPad directionPad;
        [SerializeField] private TouchHoldButton leftButton;
        [SerializeField] private TouchHoldButton rightButton;
        [SerializeField] private TouchHoldButton attackButton;
        [SerializeField] private TouchHoldButton jumpButton;
        [SerializeField] private UnityEngine.UI.Button interactButton;
        [SerializeField] private UnityEngine.UI.Button skill1Button;
        [SerializeField] private UnityEngine.UI.Button skill2Button;
        [SerializeField] private UnityEngine.UI.Button dodgeButton;
        [SerializeField] private RectTransform leftClusterRoot;
        [SerializeField] private RectTransform rightClusterRoot;
        [SerializeField] private CanvasGroup controlsCanvasGroup;

        [Header("Commercial HUD Action Visuals")]
        [SerializeField] private Image dodgeCooldownOverlay;
        [SerializeField] private TextMeshProUGUI dodgeCooldownText;
        [SerializeField] private Image skill1IconImage;
        [SerializeField] private Image skill1CooldownOverlay;
        [SerializeField] private TextMeshProUGUI skill1MpCostText;
        [SerializeField] private Image skill2IconImage;
        [SerializeField] private Image skill2CooldownOverlay;
        [SerializeField] private TextMeshProUGUI skill2MpCostText;
        [SerializeField] private Sprite defaultAttackSwordIcon;
        [SerializeField] private Sprite skillIconHeavyStrike;
        [SerializeField] private Sprite skillIconMagicBurst;
        [SerializeField] private Sprite skillIconShield;
        [SerializeField] private Sprite skillIconHeal;
        [SerializeField] private Sprite skillIconDash;

        private bool _modalBlocked;
        private bool _coopLayout;
        private bool _leftHeld;
        private bool _rightHeld;
        private float _padAxis;
        private int _lastControlMode = -1;

        public bool IsFloatingJoystickMode => PlayerPrefs.GetInt(ControlModePrefKey, 0) == 1;

        private void Awake()
        {
            if (interactButton != null)
            {
                interactButton.onClick.AddListener(HandleInteractClicked);
            }
            if (skill1Button != null)
            {
                skill1Button.onClick.AddListener(HandleSkill1Clicked);
            }
            if (skill2Button != null)
            {
                skill2Button.onClick.AddListener(HandleSkill2Clicked);
            }
            if (dodgeButton != null)
            {
                dodgeButton.onClick.AddListener(HandleDodgeClicked);
            }
            if (playerCombat == null && playerController != null)
            {
                playerCombat = playerController.GetComponent<PlayerCombat>();
            }
            SyncControlModeIfChanged();
            ApplyLayoutPreferences();
        }

        private void OnDestroy()
        {
            if (interactButton != null)
            {
                interactButton.onClick.RemoveListener(HandleInteractClicked);
            }
            if (skill1Button != null)
            {
                skill1Button.onClick.RemoveListener(HandleSkill1Clicked);
            }
            if (skill2Button != null)
            {
                skill2Button.onClick.RemoveListener(HandleSkill2Clicked);
            }
            if (dodgeButton != null)
            {
                dodgeButton.onClick.RemoveListener(HandleDodgeClicked);
            }
        }

        private void OnEnable()
        {
            if (directionPad != null) directionPad.OnDirectionChanged += HandlePadDirectionChanged;
            if (leftButton != null) leftButton.OnHoldChanged += HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged += HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged += HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged += HandleJumpChanged;
            EventBus.Subscribe<UiModalOpenedEvent>(HandleModalOpened);
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryOrEquipmentChanged);
            EventBus.Subscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
            SyncControlModeIfChanged();
            RefreshAttackButtonIcon();
            RefreshCooldownsAndSkills();
        }

        private void OnDisable()
        {
            if (directionPad != null) directionPad.OnDirectionChanged -= HandlePadDirectionChanged;
            if (leftButton != null) leftButton.OnHoldChanged -= HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged -= HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged -= HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged -= HandleJumpChanged;
            EventBus.Unsubscribe<UiModalOpenedEvent>(HandleModalOpened);
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryOrEquipmentChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(HandleEquipmentChanged);

            ReleaseAllInputs();
        }

        private void Start()
        {
            RefreshAttackButtonIcon();
            RefreshCooldownsAndSkills();
        }

        private void HandleInventoryOrEquipmentChanged(InventoryChangedEvent _) => RefreshAttackButtonIcon();
        private void HandleEquipmentChanged(EquipmentChangedEvent _) => RefreshAttackButtonIcon();

        private void HandleModalOpened(UiModalOpenedEvent evt)
        {
            if (!_modalBlocked) ReleaseAllInputs();
        }

        public void RefreshControlMode()
        {
            _lastControlMode = PlayerPrefs.GetInt(ControlModePrefKey, 0);
            directionPad?.RefreshControlMode();
        }

        public void ReleaseAllInputs()
        {
            _leftHeld = false;
            _rightHeld = false;
            _padAxis = 0f;
            directionPad?.ForceRelease();
            leftButton?.ForceRelease();
            rightButton?.ForceRelease();
            attackButton?.ForceRelease();
            jumpButton?.ForceRelease();
            if (playerController != null)
            {
                playerController.ClearAllInputs();
            }
        }

        private void Update()
        {
            if (_coopLayout != CoopRuntimeBridge.IsCoopSessionActive) ApplyLayoutPreferences();
            SyncControlModeIfChanged();
            RefreshCooldownsAndSkills();
        }

        public void RefreshAttackButtonIcon()
        {
            if (attackButton == null) return;
            Sprite target = null;
            ItemDataSO hotbarItem = InventoryManager.Instance != null ? InventoryManager.Instance.GetActiveHotbarItem() : null;
            if (hotbarItem != null && hotbarItem.icon != null)
            {
                target = hotbarItem.icon;
            }
            else if (EquipmentManager.Instance != null)
            {
                ItemDataSO weapon = EquipmentManager.Instance.GetEquipped(EquipmentSlot.Weapon);
                if (weapon != null && weapon.icon != null) target = weapon.icon;
            }
            attackButton.SetDynamicIcon(target != null ? target : defaultAttackSwordIcon);
        }

        private void RefreshCooldownsAndSkills()
        {
            if (dodgeCooldownOverlay != null)
            {
                float rem = playerController != null ? playerController.DodgeCooldownRemaining : 0f;
                float fill = Mathf.Clamp01(rem / 1.6f);
                dodgeCooldownOverlay.fillAmount = fill;
                dodgeCooldownOverlay.enabled = fill > 0.01f;
                if (dodgeCooldownText != null)
                {
                    dodgeCooldownText.text = rem > 0.05f ? $"{rem:0.0}" : string.Empty;
                    dodgeCooldownText.enabled = rem > 0.05f;
                }
            }

            UpdateSkillSlotVisual(0, skill1IconImage, skill1CooldownOverlay, skill1MpCostText, skillIconHeavyStrike);
            UpdateSkillSlotVisual(1, skill2IconImage, skill2CooldownOverlay, skill2MpCostText, skillIconMagicBurst);
        }

        private void UpdateSkillSlotVisual(int slotIndex, Image iconImg, Image cdOverlay, TextMeshProUGUI mpText, Sprite fallbackIcon)
        {
            if (iconImg == null && cdOverlay == null && mpText == null) return;

            if (playerCombat == null && playerController != null)
            {
                playerCombat = playerController.GetComponent<PlayerCombat>();
            }
            PlayerSkillExecutor exec = playerCombat != null ? playerCombat.SkillExecutor : null;
            string skillId = exec != null ? exec.GetEquippedSkillId(slotIndex) : string.Empty;
            ClassSkillDefinition def = ClassSkillSystem.GetSkillById(skillId);

            if (def != null)
            {
                if (iconImg != null)
                {
                    iconImg.sprite = ResolveSkillIcon(def, fallbackIcon);
                    iconImg.color = Color.white;
                    iconImg.preserveAspect = true;
                    iconImg.enabled = iconImg.sprite != null;
                }

                if (cdOverlay != null && exec != null)
                {
                    float rem = exec.GetRemainingCooldown(def.SkillId);
                    float fill = def.CooldownSeconds > 0.01f ? Mathf.Clamp01(rem / def.CooldownSeconds) : 0f;
                    cdOverlay.fillAmount = fill;
                    cdOverlay.enabled = fill > 0.01f;
                }

                if (mpText != null)
                {
                    mpText.text = def.MpCost.ToString();
                    mpText.enabled = true;
                    PlayerStats stats = playerCombat != null ? playerCombat.GetComponent<PlayerStats>() : null;
                    bool enoughMp = stats == null || stats.CurrentMP >= def.MpCost;
                    mpText.color = enoughMp
                        ? new Color32(138, 224, 255, 255)
                        : new Color32(255, 128, 128, 255);
                }
            }
            else
            {
                if (iconImg != null)
                {
                    if (fallbackIcon != null) iconImg.sprite = fallbackIcon;
                    iconImg.color = new Color(1f, 1f, 1f, 0.70f);
                    iconImg.preserveAspect = true;
                    iconImg.enabled = iconImg.sprite != null;
                }
                if (cdOverlay != null)
                {
                    cdOverlay.fillAmount = 0f;
                    cdOverlay.enabled = false;
                }
                if (mpText != null)
                {
                    mpText.text = string.Empty;
                    mpText.enabled = false;
                }
            }
        }

        private Sprite ResolveSkillIcon(ClassSkillDefinition def, Sprite fallback)
        {
            return def.Kind switch
            {
                SkillExecutionKind.ShieldGuard or SkillExecutionKind.PerfectCounter => skillIconShield != null ? skillIconShield : fallback,
                SkillExecutionKind.HealWave => skillIconHeal != null ? skillIconHeal : fallback,
                SkillExecutionKind.DashStrike or SkillExecutionKind.ShortBlink => skillIconDash != null ? skillIconDash : fallback,
                SkillExecutionKind.Projectile => skillIconMagicBurst != null ? skillIconMagicBurst : fallback,
                _ => def.Element == ElementType.Physical
                    ? (skillIconHeavyStrike != null ? skillIconHeavyStrike : fallback)
                    : (skillIconMagicBurst != null ? skillIconMagicBurst : fallback)
            };
        }

        private void SyncControlModeIfChanged()
        {
            int currentMode = PlayerPrefs.GetInt(ControlModePrefKey, 0);
            if (currentMode != _lastControlMode)
            {
                _lastControlMode = currentMode;
                directionPad?.RefreshControlMode();
            }
        }

        private void HandlePadDirectionChanged(float axis)
        {
            _padAxis = axis;
            PushHorizontalInput();
        }

        private void HandleLeftChanged(bool held)
        {
            _leftHeld = held;
            PushHorizontalInput();
        }

        private void HandleRightChanged(bool held)
        {
            _rightHeld = held;
            PushHorizontalInput();
        }

        private void HandleAttackChanged(bool held)
        {
            if (playerController != null)
            {
                playerController.SetTouchAttackHeld(held);
            }
        }

        private void HandleJumpChanged(bool held)
        {
            if (playerController != null)
            {
                playerController.SetTouchJumpHeld(held);
            }
        }

        private void HandleInteractClicked()
        {
            if (playerInteractor != null)
            {
                playerInteractor.TriggerInteract();
            }
        }

        private void HandleSkill1Clicked() => TriggerSkillSlot(0);
        private void HandleSkill2Clicked() => TriggerSkillSlot(1);
        private void HandleDodgeClicked() => TriggerDodge();

        public bool TriggerSkillSlot(int slotIndex)
        {
            if (_modalBlocked) return false;
            if (playerCombat == null && playerController != null)
            {
                playerCombat = playerController.GetComponent<PlayerCombat>();
            }
            return playerCombat != null && playerCombat.SkillExecutor != null && playerCombat.SkillExecutor.TryCastEquippedSlot(slotIndex, out _);
        }

        public bool TriggerDodge()
        {
            return !_modalBlocked && playerController != null && playerController.TryDodge();
        }

        public void SetTouchScale(float scale)
        {
            PlayerPrefs.SetFloat(TouchScalePrefKey, Mathf.Clamp(scale, 0.7f, 1.45f));
            ApplyLayoutPreferences();
        }

        public void SetTouchOpacity(float opacity)
        {
            PlayerPrefs.SetFloat(TouchOpacityPrefKey, Mathf.Clamp(opacity, 0.25f, 1.0f));
            ApplyLayoutPreferences();
        }

        public void SetLeftHandedMode(bool leftHanded)
        {
            PlayerPrefs.SetInt(TouchLeftHandedPrefKey, leftHanded ? 1 : 0);
            ApplyLayoutPreferences();
        }

        public void SetModalBlocked(bool blocked)
        {
            if (blocked && !_modalBlocked) ReleaseAllInputs();
            _modalBlocked = blocked;
            if (controlsCanvasGroup == null) return;
            controlsCanvasGroup.alpha = blocked ? 0f : UIAccessibilitySettings.ControlsOpacity;
            controlsCanvasGroup.interactable = !blocked;
            controlsCanvasGroup.blocksRaycasts = !blocked;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && Application.isPlaying) ApplyLayoutPreferences();
        }

        public void ApplyLayoutPreferences()
        {
            float scale = UIAccessibilitySettings.ControlsScale;
            bool leftHanded = UIAccessibilitySettings.LeftHandedMode;
            float offsetY = UIAccessibilitySettings.ControlsOffsetY;
            _coopLayout = CoopRuntimeBridge.IsCoopSessionActive;
            SetModalBlocked(_modalBlocked);
            float bottom = 64f + offsetY;
            if (transform is RectTransform area && area.rect.width > 600f && rightClusterRoot != null)
            {
                // Reserve the centered hotbar and the HUD above both thumb zones.
                float availableWidth = (area.rect.width - 540f) * 0.5f - 32f;
                float topInset = _coopLayout ? 512f : 290f;
                float availableHeight = area.rect.height - topInset;
                float height = Mathf.Max(1f, rightClusterRoot.rect.height);
                scale = Mathf.Min(scale, availableWidth / Mathf.Max(1f, rightClusterRoot.rect.width));
                scale = Mathf.Min(scale, Mathf.Max(0.1f, (availableHeight - 4f) / height));
                bottom = Mathf.Clamp(bottom, 4f, Mathf.Max(4f, availableHeight - height * scale));
            }
            if (leftClusterRoot != null)
            {
                leftClusterRoot.localScale = new Vector3(scale, scale, 1f);
                leftClusterRoot.anchorMin = leftHanded ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
                leftClusterRoot.anchorMax = leftHanded ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
                leftClusterRoot.pivot = leftHanded ? new Vector2(1f, 0f) : Vector2.zero;
                leftClusterRoot.anchoredPosition = new Vector2(leftHanded ? -20f : 20f, bottom);
            }
            if (rightClusterRoot != null)
            {
                rightClusterRoot.localScale = new Vector3(scale, scale, 1f);
                rightClusterRoot.anchorMin = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
                rightClusterRoot.anchorMax = leftHanded ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
                rightClusterRoot.pivot = leftHanded ? Vector2.zero : new Vector2(1f, 0f);
                rightClusterRoot.anchoredPosition = new Vector2(leftHanded ? 20f : -20f, bottom);
            }
        }

        private void PushHorizontalInput()
        {
            if (playerController == null) return;

            float move = Mathf.Abs(_padAxis) > 0.05f ? _padAxis : 0f;
            if (Mathf.Approximately(move, 0f))
            {
                if (_leftHeld) move -= 1f;
                if (_rightHeld) move += 1f;
            }
            playerController.SetTouchMove(move);
        }
    }
}
