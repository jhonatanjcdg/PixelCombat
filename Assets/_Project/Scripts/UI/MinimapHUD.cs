using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Configurable 16-bit side-scroller minimap bar for Android HUD (Phase 6).
    /// Shows normalized horizontal positions of Player, Enemies, Boss, and Interactables/Portals.
    /// </summary>
    public sealed class MinimapHUD : MonoBehaviour
    {
        private const int MaxMarkers = 16;

        [SerializeField] private GameObject mapBodyRoot;
        [SerializeField] private RectTransform trackArea;
        [SerializeField] private UnityEngine.UI.Button toggleButton;
        [SerializeField] private TextMeshProUGUI toggleLabel;
        [SerializeField] private Image toggleButtonBackground;
        [SerializeField] private Image toggleButtonIcon;
        [SerializeField] private Sprite toggleOnBgSprite;
        [SerializeField] private Sprite toggleOffBgSprite;
        [SerializeField] private Sprite mapTrackFrameSprite;
        [SerializeField] private float defaultHalfSpan = 65f;

        private readonly List<RectTransform> _markerPool = new();
        private readonly List<Image> _markerIcons = new();
        private float _refreshTimer;
        private bool _isVisible = true;
        private bool _adventure;

        public void UseAdventureMap()
        {
            _adventure = true;
            foreach (var marker in _markerPool) marker.gameObject.SetActive(false);
        }

        public bool IsMapVisible => _isVisible;

        private void Awake()
        {
            BuildUiIfNeeded();
            if (toggleButton != null)
            {
                toggleButton.onClick.AddListener(ToggleMinimap);
            }
            SetVisible(UIAccessibilitySettings.MinimapVisible);
        }

        private void OnEnable()
        {
            UIAccessibilitySettings.OnSettingsChanged += HandleSettingsChanged;
            ApplySceneVisibility(SceneManager.GetActiveScene().name);
        }

        private void OnDisable()
        {
            UIAccessibilitySettings.OnSettingsChanged -= HandleSettingsChanged;
        }

        private void OnDestroy()
        {
            if (toggleButton != null)
            {
                toggleButton.onClick.RemoveListener(ToggleMinimap);
            }
        }

        private void HandleSettingsChanged()
        {
            SetVisible(UIAccessibilitySettings.MinimapVisible);
        }

        public void ApplySceneVisibility(string sceneName)
        {
            bool allow = sceneName != "01_MainMenu" && sceneName != "00_Boot";
            gameObject.SetActive(allow);
            if (allow)
            {
                SetVisible(UIAccessibilitySettings.MinimapVisible);
            }
        }

        public void ToggleMinimap()
        {
            UIAccessibilitySettings.MinimapVisible = !UIAccessibilitySettings.MinimapVisible;
            SetVisible(UIAccessibilitySettings.MinimapVisible);
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            if (mapBodyRoot != null) mapBodyRoot.SetActive(visible);
            if (toggleButtonBackground != null && toggleOnBgSprite != null && toggleOffBgSprite != null)
            {
                toggleButtonBackground.sprite = visible ? toggleOnBgSprite : toggleOffBgSprite;
                toggleButtonBackground.type = Image.Type.Simple;
                toggleButtonBackground.color = Color.white;
                if (toggleButtonIcon != null)
                {
                    toggleButtonIcon.color = visible ? Color.white : new Color(0.75f, 0.80f, 0.88f, 0.86f);
                }
                if (toggleLabel != null) toggleLabel.gameObject.SetActive(false);
            }
            else if (toggleLabel != null)
            {
                toggleLabel.text = visible ? "MAPA [ON]" : "MAPA [OFF]";
            }
        }

        public static float ComputeNormalizedMarkerX(float worldX, float minX, float maxX)
        {
            if (maxX <= minX + 0.001f) return 0.5f;
            return Mathf.Clamp01((worldX - minX) / (maxX - minX));
        }

        private void Update()
        {
            if (_adventure || !_isVisible || !Application.isPlaying) return;
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer > 0f) return;
            _refreshTimer = 0.18f;
            RefreshMarkers();
        }

        public void RefreshMarkers()
        {
            if (_adventure || trackArea == null) return;
            float trackW = trackArea.rect.width;
            if (trackW <= 4f) trackW = 210f;

            Transform player = EntityRegistry.GetPlayerTransform();
            float centerX = player != null ? player.position.x : 0f;
            float minX = centerX - defaultHalfSpan;
            float maxX = centerX + defaultHalfSpan;

            int used = 0;
            var kit = UIStyleToolkit.GetKit();

            // 1. Player marker
            if (player != null)
            {
                PlaceMarker(ref used, 0.5f, trackW, kit?.star, 17f);
            }

            // 2. Active enemies & boss (zero-alloc via EntityRegistry)
            var regEnemies = EntityRegistry.Enemies;
            for (int i = 0; i < regEnemies.Count && used < MaxMarkers; i++)
            {
                if (regEnemies[i] == null || !regEnemies[i].gameObject.activeInHierarchy) continue;
                float nx = ComputeNormalizedMarkerX(regEnemies[i].transform.position.x, minX, maxX);
                PlaceMarker(ref used, nx, trackW, kit?.sword, 14f);
            }

            var bosses = EntityRegistry.Bosses;
            for (int i = 0; i < bosses.Count && used < MaxMarkers; i++)
            {
                if (bosses[i] == null || !bosses[i].gameObject.activeInHierarchy) continue;
                float nx = ComputeNormalizedMarkerX(bosses[i].transform.position.x, minX, maxX);
                PlaceMarker(ref used, nx, trackW, kit?.boss, 17f);
            }

            // 3. Chests / Portals
            var chests = EntityRegistry.Chests;
            for (int i = 0; i < chests.Count && used < MaxMarkers; i++)
            {
                if (chests[i] == null || !chests[i].gameObject.activeInHierarchy) continue;
                float nx = ComputeNormalizedMarkerX(chests[i].transform.position.x, minX, maxX);
                PlaceMarker(ref used, nx, trackW, kit?.chest, 13f);
            }

            for (int i = used; i < _markerPool.Count; i++)
            {
                if (_markerPool[i] != null) _markerPool[i].gameObject.SetActive(false);
            }
        }

        private void PlaceMarker(ref int index, float normX, float width, Sprite sprite, float size)
        {
            if (index >= _markerPool.Count) return;
            RectTransform rt = _markerPool[index];
            Image icon = _markerIcons[index];
            index++;

            rt.gameObject.SetActive(true);
            rt.anchoredPosition = new Vector2((normX - 0.5f) * (width - 14f), 0f);
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            rt.sizeDelta = new Vector2(size, size);
        }

        private void BuildUiIfNeeded()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt != null && mapBodyRoot == null)
            {
                HUDController.PositionWidget(rootRt, true);

                var toggleGo = new GameObject("MinimapToggleBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                toggleGo.transform.SetParent(transform, false);
                var tRt = toggleGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(1f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(1f, 1f);
                tRt.anchoredPosition = Vector2.zero;
                tRt.sizeDelta = new Vector2(136f, 44f);
                toggleGo.GetComponent<UnityEngine.UI.Image>().color = new Color32(29, 26, 42, 220);
                toggleButton = toggleGo.GetComponent<UnityEngine.UI.Button>();

                var tLblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                tLblGo.transform.SetParent(toggleGo.transform, false);
                var tlRt = tLblGo.GetComponent<RectTransform>();
                tlRt.anchorMin = Vector2.zero;
                tlRt.anchorMax = Vector2.one;
                tlRt.offsetMin = Vector2.zero;
                tlRt.offsetMax = Vector2.zero;
                toggleLabel = tLblGo.GetComponent<TextMeshProUGUI>();
                toggleLabel.fontSize = 18f;
                toggleLabel.enableAutoSizing = true;
                toggleLabel.fontSizeMin = 12f;
                toggleLabel.fontSizeMax = 18f;
                toggleLabel.textWrappingMode = TextWrappingModes.NoWrap;
                toggleLabel.alignment = TextAlignmentOptions.Center;
                toggleLabel.color = UIStyleToolkit.GoldHeaderText;
                toggleLabel.raycastTarget = false;

                mapBodyRoot = new GameObject("MinimapTrack", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                mapBodyRoot.transform.SetParent(transform, false);
                trackArea = mapBodyRoot.GetComponent<RectTransform>();
                trackArea.anchorMin = new Vector2(0f, 0f);
                trackArea.anchorMax = new Vector2(1f, 0f);
                trackArea.pivot = new Vector2(0.5f, 0f);
                trackArea.anchoredPosition = Vector2.zero;
                trackArea.sizeDelta = new Vector2(0f, 28f);
                var trackImg = mapBodyRoot.GetComponent<UnityEngine.UI.Image>();
                if (mapTrackFrameSprite != null)
                {
                    trackImg.sprite = mapTrackFrameSprite;
                    trackImg.type = Image.Type.Sliced;
                    trackImg.pixelsPerUnitMultiplier = 3.125f;
                    trackImg.color = Color.white;
                }
                else
                {
                    trackImg.color = new Color32(19, 25, 41, 215);
                }
            }
            else if (mapBodyRoot != null && mapTrackFrameSprite != null && mapBodyRoot.TryGetComponent<Image>(out var existingTrackImg))
            {
                existingTrackImg.sprite = mapTrackFrameSprite;
                existingTrackImg.type = Image.Type.Sliced;
                existingTrackImg.pixelsPerUnitMultiplier = 3.125f;
                existingTrackImg.color = Color.white;
            }

            if (trackArea != null && _markerPool.Count == 0)
            {
                for (int i = 0; i < MaxMarkers; i++)
                {
                    var mGo = new GameObject($"Marker_{i}", typeof(RectTransform), typeof(Image));
                    mGo.transform.SetParent(trackArea, false);
                    var mRt = mGo.GetComponent<RectTransform>();
                    mRt.anchorMin = new Vector2(0.5f, 0.5f);
                    mRt.anchorMax = new Vector2(0.5f, 0.5f);
                    mRt.sizeDelta = new Vector2(18f, 18f);
                    var icon = mGo.GetComponent<Image>();
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    mGo.SetActive(false);
                    _markerPool.Add(mRt);
                    _markerIcons.Add(icon);
                }
            }
        }
    }
}
