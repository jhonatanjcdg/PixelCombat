using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Adjusts <see cref="targetContainer"/> anchors to match <see cref="Screen.safeArea"/>
    /// for Android notches, punch-hole cameras, and gesture bars.
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private RectTransform targetContainer;

        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;

        private void Awake()
        {
            if (targetContainer == null)
            {
                targetContainer = transform as RectTransform;
            }
            ApplySafeAreaIfChanged();
        }

        private void OnEnable()
        {
            ApplySafeAreaIfChanged();
        }

        private void Update()
        {
            ApplySafeAreaIfChanged();
        }

        public void ApplySafeAreaIfChanged()
        {
            if (targetContainer == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            ScreenOrientation orientation = Screen.orientation;

            if (safeArea == _lastSafeArea &&
                screenSize == _lastScreenSize &&
                orientation == _lastOrientation)
            {
                return;
            }

            _lastSafeArea = safeArea;
            _lastScreenSize = screenSize;
            _lastOrientation = orientation;

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;

            anchorMin.x /= screenSize.x;
            anchorMin.y /= screenSize.y;
            anchorMax.x /= screenSize.x;
            anchorMax.y /= screenSize.y;

            targetContainer.anchorMin = anchorMin;
            targetContainer.anchorMax = anchorMax;
            targetContainer.offsetMin = Vector2.zero;
            targetContainer.offsetMax = Vector2.zero;
        }
    }
}
