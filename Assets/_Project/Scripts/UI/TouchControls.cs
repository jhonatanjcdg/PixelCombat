using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class TouchControls : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private TouchHoldButton leftButton;
        [SerializeField] private TouchHoldButton rightButton;
        [SerializeField] private TouchHoldButton attackButton;
        [SerializeField] private TouchHoldButton jumpButton;

        private bool _leftHeld;
        private bool _rightHeld;

        private void OnEnable()
        {
            if (leftButton != null) leftButton.OnHoldChanged += HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged += HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged += HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged += HandleJumpChanged;
        }

        private void OnDisable()
        {
            if (leftButton != null) leftButton.OnHoldChanged -= HandleLeftChanged;
            if (rightButton != null) rightButton.OnHoldChanged -= HandleRightChanged;
            if (attackButton != null) attackButton.OnHoldChanged -= HandleAttackChanged;
            if (jumpButton != null) jumpButton.OnHoldChanged -= HandleJumpChanged;

            _leftHeld = false;
            _rightHeld = false;
            if (playerController != null)
            {
                playerController.SetTouchMove(0f);
                playerController.SetTouchAttackHeld(false);
                playerController.SetTouchJumpHeld(false);
            }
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

        private void PushHorizontalInput()
        {
            if (playerController == null) return;

            float move = 0f;
            if (_leftHeld) move -= 1f;
            if (_rightHeld) move += 1f;
            playerController.SetTouchMove(move);
        }
    }
}
