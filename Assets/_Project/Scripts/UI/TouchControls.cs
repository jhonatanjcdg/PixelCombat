using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class TouchControls : MonoBehaviour
    {
        public const string ControlModePrefKey = TouchDirectionPad.ControlModePrefKey;

        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private TouchDirectionPad directionPad;
        [SerializeField] private TouchHoldButton leftButton;
        [SerializeField] private TouchHoldButton rightButton;
        [SerializeField] private TouchHoldButton attackButton;
        [SerializeField] private TouchHoldButton jumpButton;
        [SerializeField] private UnityEngine.UI.Button interactButton;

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
            SyncControlModeIfChanged();
        }

        private void OnDestroy()
        {
            if (interactButton != null)
            {
                interactButton.onClick.RemoveListener(HandleInteractClicked);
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
            SyncControlModeIfChanged();
        }

        private void OnDisable()
        {
            if (directionPad != null) directionPad.OnDirectionChanged -= HandlePadDirectionChanged;
            if (leftButton != null) leftButton.OnHoldChanged -= HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged -= HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged -= HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged -= HandleJumpChanged;
            EventBus.Unsubscribe<UiModalOpenedEvent>(HandleModalOpened);

            ReleaseAllInputs();
        }

        private void HandleModalOpened(UiModalOpenedEvent evt)
        {
            ReleaseAllInputs();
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
            SyncControlModeIfChanged();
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
