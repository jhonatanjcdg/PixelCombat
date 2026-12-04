using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    public sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private Color normalColor = new(0.14f, 0.17f, 0.23f, 0.78f);
        [SerializeField] private Color pressedColor = new(0.28f, 0.42f, 0.62f, 0.92f);
        [SerializeField] private float pressedScale = 0.94f;
        [SerializeField] private bool releaseOnPointerExit;

        public bool IsHeld { get; private set; }
        public event Action<bool> OnHoldChanged;

        private void Awake()
        {
            if (backgroundImage == null)
            {
                backgroundImage = GetComponent<UnityEngine.UI.Image>();
            }
            ApplyVisualState(false);
        }

        private void OnDisable()
        {
            SetHeld(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            SetHeld(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetHeld(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (releaseOnPointerExit)
            {
                SetHeld(false);
            }
        }

        private void SetHeld(bool held)
        {
            if (IsHeld == held) return;

            IsHeld = held;
            ApplyVisualState(held);
            OnHoldChanged?.Invoke(held);
        }

        private void ApplyVisualState(bool held)
        {
            if (backgroundImage != null)
            {
                backgroundImage.color = held ? pressedColor : normalColor;
            }
            float s = held ? pressedScale : 1f;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
