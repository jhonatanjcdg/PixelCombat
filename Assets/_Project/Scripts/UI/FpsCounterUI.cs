using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Discrete corner FPS counter toggled live from Pause/MainMenu settings via PF_ShowFps.
    /// Updates every 0.4s without per-frame allocations.
    /// </summary>
    public sealed class FpsCounterUI : MonoBehaviour
    {
        public const string ShowFpsPrefKey = "PF_ShowFps";

        [SerializeField] private TextMeshProUGUI fpsLabel;
        [SerializeField] private GameObject fpsRootOverride;
        [SerializeField] private float sampleInterval = 0.4f;

        private float _accumTime;
        private int _frameCount;
        private int _lastDisplayedFps = -1;

        public bool IsEnabled => PlayerPrefs.GetInt(ShowFpsPrefKey, 0) == 1;

        private void Awake()
        {
            if (fpsLabel == null) fpsLabel = GetComponentInChildren<TextMeshProUGUI>(true);
            RefreshVisibility();
        }

        private void OnEnable()
        {
            RefreshVisibility();
        }

        public void InitializeForTests(GameObject labelRoot)
        {
            fpsRootOverride = labelRoot;
            RefreshVisibility();
        }

        public void RefreshVisibility()
        {
            bool show = IsEnabled;
            GameObject target = fpsRootOverride != null ? fpsRootOverride : (fpsLabel != null ? fpsLabel.gameObject : null);
            if (target != null && target.activeSelf != show)
            {
                target.SetActive(show);
            }
            if (TryGetComponent<UnityEngine.UI.Image>(out var bg) && bg.enabled != show)
            {
                bg.enabled = show;
            }
            if (!show)
            {
                _accumTime = 0f;
                _frameCount = 0;
                _lastDisplayedFps = -1;
            }
        }

        public void SetEnabledPreference(bool enabled)
        {
            PlayerPrefs.SetInt(ShowFpsPrefKey, enabled ? 1 : 0);
            RefreshVisibility();
        }

        private void Update()
        {
            if (!IsEnabled || fpsLabel == null) return;

            _accumTime += Time.unscaledDeltaTime;
            _frameCount++;

            if (_accumTime >= sampleInterval)
            {
                int fps = Mathf.Clamp(Mathf.RoundToInt(_frameCount / Mathf.Max(0.001f, _accumTime)), 0, 999);
                if (fps != _lastDisplayedFps)
                {
                    _lastDisplayedFps = fps;
                    fpsLabel.SetText("{0} FPS", fps);
                }
                _accumTime = 0f;
                _frameCount = 0;
            }
        }
    }
}
