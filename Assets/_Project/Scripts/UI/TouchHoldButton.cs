using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    public sealed class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private UnityEngine.UI.Image iconImage;
        [SerializeField] private Sprite defaultIconSprite;
        [SerializeField] private Color normalColor = new(0.14f, 0.17f, 0.23f, 0.80f);
        [SerializeField] private Color pressedColor = new(0.32f, 0.56f, 0.86f, 0.98f);
        [SerializeField] private float pressedScale = 0.92f;
        [SerializeField] private bool releaseOnPointerExit;

        public bool IsHeld { get; private set; }
        public event Action<bool> OnHoldChanged;

        private void Awake()
        {
            if (backgroundImage == null)
            {
                backgroundImage = GetComponent<UnityEngine.UI.Image>();
            }
            if (normalSprite == null)
            {
                ModalVisualTheme.ApplyHudFrame(backgroundImage,
                    name == "Btn_Attack" ? ModalVisualTheme.Trim.Ember : ModalVisualTheme.Trim.Azure, action: true);
            }
            else if (backgroundImage != null)
            {
                backgroundImage.sprite = normalSprite;
                backgroundImage.type = UnityEngine.UI.Image.Type.Simple;
                backgroundImage.color = Color.white;
            }

            if (iconImage != null)
            {
                var label = transform.Find("Label")?.GetComponent<TMPro.TMP_Text>();
                if (label != null) label.gameObject.SetActive(false);
                if (iconImage.sprite == null && defaultIconSprite != null)
                {
                    iconImage.sprite = defaultIconSprite;
                }
                iconImage.preserveAspect = true;
                iconImage.enabled = iconImage.sprite != null;
            }
            ApplyVisualState(false);
        }

        public void SetDynamicIcon(Sprite icon)
        {
            if (iconImage == null) return;
            Sprite target = icon != null ? icon : defaultIconSprite;
            iconImage.sprite = target;
            iconImage.preserveAspect = true;
            iconImage.enabled = target != null;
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

        public void ForceRelease()
        {
            SetHeld(false);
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
                if (normalSprite != null)
                {
                    backgroundImage.sprite = held && pressedSprite != null ? pressedSprite : normalSprite;
                    backgroundImage.color = Color.white;
                }
                else
                {
                    Color tint = held ? pressedColor : normalColor;
                    Color face = Color.Lerp(Color.white, tint, held ? 0.18f : 0.25f);
                    face.a = tint.a;
                    backgroundImage.color = face;
                }
            }
            float s = held ? pressedScale : 1f;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
