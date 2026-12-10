using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Unified horizontal touch directional pad supporting continuous thumb slide
    /// between Left and Right without lifting the finger, plus D-Pad and Floating Joystick visuals.
    /// </summary>
    public sealed class TouchDirectionPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const string ControlModePrefKey = "PF_ControlMode"; // 0 = D-Pad, 1 = Joystick Flotante

        [Header("Visual Elements")]
        [SerializeField] private RectTransform padArea;
        [SerializeField] private Image leftArrowImage;
        [SerializeField] private Image rightArrowImage;
        [SerializeField] private RectTransform joystickKnob;

        [Header("Colors & Ergonomics")]
        [SerializeField] private Color idleColor = new(0.14f, 0.17f, 0.23f, 0.80f);
        [SerializeField] private Color activeColor = new(0.28f, 0.56f, 0.92f, 0.96f);
        [SerializeField] [Range(0.02f, 0.45f)] private float deadzoneFraction = 0.16f;
        [SerializeField] private float floatingDragRangePx = 70f;
        [SerializeField] private bool releaseOnPointerExit;

        private int _activePointerId = int.MinValue;
        private float _floatingOriginLocalX;

        public float HorizontalAxis { get; private set; }
        public bool IsFloatingJoystickMode => PlayerPrefs.GetInt(ControlModePrefKey, 0) == 1;

        public event Action<float> OnDirectionChanged;

        private void Awake()
        {
            if (padArea == null)
            {
                padArea = transform as RectTransform;
            }
            ModalVisualTheme.ApplyHudFrame(leftArrowImage, ModalVisualTheme.Trim.Azure, action: true);
            ModalVisualTheme.ApplyHudFrame(rightArrowImage, ModalVisualTheme.Trim.Azure, action: true);
            idleColor = new Color(0.86f, 0.91f, 1f, idleColor.a);
            activeColor = new Color(0.77f, 0.91f, 1f, activeColor.a);
            ApplyVisualState(0f);
        }

        private void OnEnable()
        {
            RefreshControlMode();
        }

        private void OnDisable()
        {
            ResetDirection();
        }

        public void InitializeForTests(RectTransform rect, float deadzone = 0.16f)
        {
            padArea = rect;
            deadzoneFraction = Mathf.Clamp(deadzone, 0.02f, 0.45f);
            ResetDirection();
        }

        public void RefreshControlMode()
        {
            ApplyVisualState(HorizontalAxis);
        }

        public void ForceRelease()
        {
            ResetDirection();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _activePointerId = eventData.pointerId;
            if (IsFloatingJoystickMode && TryScreenToLocalX(eventData.position, eventData.pressEventCamera, out float localX))
            {
                _floatingOriginLocalX = localX;
            }
            UpdateFromScreenPosition(eventData.position, eventData.pressEventCamera);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_activePointerId != eventData.pointerId && _activePointerId != int.MinValue)
            {
                return;
            }
            UpdateFromScreenPosition(eventData.position, eventData.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_activePointerId == eventData.pointerId || _activePointerId == int.MinValue)
            {
                ResetDirection();
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (releaseOnPointerExit && (_activePointerId == eventData.pointerId || _activePointerId == int.MinValue))
            {
                ResetDirection();
            }
        }

        /// <summary>
        /// Evaluates a pointer position in screen coordinates (usable from Unity UI events and EditMode tests).
        /// </summary>
        public float EvaluateScreenPoint(Vector2 screenPoint, Camera eventCamera = null)
        {
            if (!TryScreenToLocalX(screenPoint, eventCamera, out float localX))
            {
                return 0f;
            }
            return EvaluateLocalX(localX);
        }

        /// <summary>
        /// Computes horizontal axis in [-1, 1] from pad-local X coordinate.
        /// Both D-Pad and Floating Joystick switch direction continuously across deadzone.
        /// </summary>
        public float EvaluateLocalX(float localX)
        {
            if (padArea == null)
            {
                return 0f;
            }

            Rect rect = padArea.rect;
            float halfWidth = Mathf.Max(1f, rect.width * 0.5f);

            if (IsFloatingJoystickMode)
            {
                float range = Mathf.Max(20f, floatingDragRangePx);
                float delta = localX - _floatingOriginLocalX;
                float norm = Mathf.Clamp(delta / range, -1f, 1f);
                return Mathf.Abs(norm) < deadzoneFraction ? 0f : norm;
            }

            float centerOffset = localX - rect.center.x;
            float normalized = Mathf.Clamp(centerOffset / halfWidth, -1f, 1f);
            if (Mathf.Abs(normalized) < deadzoneFraction)
            {
                return 0f;
            }
            return normalized < 0f ? -1f : 1f;
        }

        public void UpdateFromLocalXForTests(float localX, bool isInitialDown = false)
        {
            if (isInitialDown && IsFloatingJoystickMode)
            {
                _floatingOriginLocalX = localX;
            }
            SetHorizontalAxis(EvaluateLocalX(localX));
        }

        private void UpdateFromScreenPosition(Vector2 screenPos, Camera eventCamera)
        {
            if (!TryScreenToLocalX(screenPos, eventCamera, out float localX))
            {
                return;
            }
            SetHorizontalAxis(EvaluateLocalX(localX));
        }

        private bool TryScreenToLocalX(Vector2 screenPos, Camera eventCamera, out float localX)
        {
            localX = 0f;
            if (padArea == null) return false;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(padArea, screenPos, eventCamera, out Vector2 localPoint))
            {
                localX = localPoint.x;
                return true;
            }
            return false;
        }

        private void ResetDirection()
        {
            _activePointerId = int.MinValue;
            _floatingOriginLocalX = 0f;
            SetHorizontalAxis(0f);
        }

        private void SetHorizontalAxis(float value)
        {
            float clamped = Mathf.Clamp(value, -1f, 1f);
            bool changed = !Mathf.Approximately(HorizontalAxis, clamped);
            HorizontalAxis = clamped;
            ApplyVisualState(clamped);
            if (changed)
            {
                OnDirectionChanged?.Invoke(clamped);
            }
        }

        private void ApplyVisualState(float axis)
        {
            if (leftArrowImage != null)
            {
                leftArrowImage.color = axis < -0.05f ? activeColor : idleColor;
                float scale = axis < -0.05f ? 0.94f : 1f;
                leftArrowImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            if (rightArrowImage != null)
            {
                rightArrowImage.color = axis > 0.05f ? activeColor : idleColor;
                float scale = axis > 0.05f ? 0.94f : 1f;
                rightArrowImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }

            if (joystickKnob != null)
            {
                joystickKnob.gameObject.SetActive(IsFloatingJoystickMode);
                if (IsFloatingJoystickMode)
                {
                    joystickKnob.anchoredPosition = new Vector2(axis * 48f, 0f);
                }
            }
        }
    }
}
