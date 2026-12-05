using PixelFrontier.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    public sealed class TouchControls : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public const string ControlModePrefKey = "PF_ControlMode"; // 0 = D-Pad, 1 = Joystick Flotante

        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerInteractor playerInteractor;
        [SerializeField] private TouchHoldButton leftButton;
        [SerializeField] private TouchHoldButton rightButton;
        [SerializeField] private TouchHoldButton attackButton;
        [SerializeField] private TouchHoldButton jumpButton;
        [SerializeField] private UnityEngine.UI.Button interactButton;

        private bool _leftHeld;
        private bool _rightHeld;
        private bool _joystickActive;
        private int _joystickPointerId = -1;
        private float _joystickOriginX;
        private float _joystickMove;

        public bool IsFloatingJoystickMode => PlayerPrefs.GetInt(ControlModePrefKey, 0) == 1;

        private void Awake()
        {
            if (interactButton != null)
            {
                interactButton.onClick.AddListener(HandleInteractClicked);
            }
            ApplyControlModeVisuals();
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
            if (leftButton != null) leftButton.OnHoldChanged += HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged += HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged += HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged += HandleJumpChanged;
            ApplyControlModeVisuals();
        }

        private void OnDisable()
        {
            if (leftButton != null) leftButton.OnHoldChanged -= HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged -= HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged -= HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged -= HandleJumpChanged;

            _leftHeld = false;
            _rightHeld = false;
            _joystickActive = false;
            _joystickPointerId = -1;
            _joystickMove = 0f;
            if (playerController != null)
            {
                playerController.SetTouchMove(0f);
                playerController.SetTouchAttackHeld(false);
                playerController.SetTouchJumpHeld(false);
            }
        }

        public void ApplyControlModeVisuals()
        {
            // Both D-Pad (< / >) and Floating Joystick drag work on the left zone cleanly;
            // in Floating Joystick mode, touch drag anywhere on the lower-left screen drives movement smoothly.
            bool floating = IsFloatingJoystickMode;
            if (leftButton != null)
            {
                var cg = leftButton.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = floating ? 0.55f : 1f;
            }
            if (rightButton != null)
            {
                var cg = rightButton.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = floating ? 0.55f : 1f;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsFloatingJoystickMode) return;
            if (eventData.position.x > Screen.width * 0.5f) return;
            _joystickActive = true;
            _joystickPointerId = eventData.pointerId;
            _joystickOriginX = eventData.position.x;
            _joystickMove = 0f;
            PushHorizontalInput();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsFloatingJoystickMode || !_joystickActive || eventData.pointerId != _joystickPointerId) return;
            float deltaX = eventData.position.x - _joystickOriginX;
            _joystickMove = Mathf.Clamp(deltaX / 60f, -1f, 1f);
            if (Mathf.Abs(_joystickMove) < 0.15f) _joystickMove = 0f;
            PushHorizontalInput();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_joystickActive || eventData.pointerId != _joystickPointerId) return;
            _joystickActive = false;
            _joystickPointerId = -1;
            _joystickMove = 0f;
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

            float move = 0f;
            if (_leftHeld) move -= 1f;
            if (_rightHeld) move += 1f;
            if (Mathf.Approximately(move, 0f) && _joystickActive)
            {
                move = _joystickMove;
            }
            playerController.SetTouchMove(move);
        }
    }
}
