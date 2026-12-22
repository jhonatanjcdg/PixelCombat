using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Compact real-time HUD Quest Tracker (Phase 6):
    /// shows active quest title, live progress, non-color completion icon,
    /// directional arrow toward the nearest relevant target, and tap-to-open QuestUI.
    /// </summary>
    public sealed class QuestTrackerHUD : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI trackerText;
        [SerializeField] private UnityEngine.UI.Button openQuestButton;
        [SerializeField] private GameObject questModalOverride;
        [SerializeField] private Sprite frameSprite;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TextMeshProUGUI collapseIndicatorText;
        [SerializeField] private UnityEngine.UI.Button collapseButton;
        [SerializeField] private Vector2 expandedSize = new(336f, 58f);
        [SerializeField] private Vector2 collapsedSize = new(184f, 30f);

        private float _dirRefreshTimer;
        private string _cachedDirArrow = "•";
        private bool _isCollapsed;

        private void Awake()
        {
            BuildUiIfNeeded();
            if (collapseButton != null)
            {
                collapseButton.onClick.AddListener(ToggleCollapsed);
            }
            else if (openQuestButton != null)
            {
                openQuestButton.onClick.AddListener(ToggleCollapsed);
            }
            ApplyCollapseState();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<QuestsUpdatedEvent>(OnAnyProgressEvent);
            EventBus.Subscribe<InventoryChangedEvent>(OnAnyProgressEvent);
            EventBus.Subscribe<PickupCollectedEvent>(OnAnyProgressEvent);
            EventBus.Subscribe<ResourceHarvestedEvent>(OnAnyProgressEvent);
            UIAccessibilitySettings.OnSettingsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<QuestsUpdatedEvent>(OnAnyProgressEvent);
            EventBus.Unsubscribe<InventoryChangedEvent>(OnAnyProgressEvent);
            EventBus.Unsubscribe<PickupCollectedEvent>(OnAnyProgressEvent);
            EventBus.Unsubscribe<ResourceHarvestedEvent>(OnAnyProgressEvent);
            UIAccessibilitySettings.OnSettingsChanged -= Refresh;
        }

        private void OnDestroy()
        {
            if (collapseButton != null)
            {
                collapseButton.onClick.RemoveListener(ToggleCollapsed);
            }
            else if (openQuestButton != null)
            {
                openQuestButton.onClick.RemoveListener(ToggleCollapsed);
            }
        }

        public void ToggleCollapsed()
        {
            _isCollapsed = !_isCollapsed;
            ApplyCollapseState();
            Refresh();
        }

        private void ApplyCollapseState()
        {
            if (transform is RectTransform rt)
            {
                rt.sizeDelta = _isCollapsed ? collapsedSize : expandedSize;
            }
            if (collapseIndicatorText != null)
            {
                collapseIndicatorText.text = _isCollapsed ? ">" : "v";
            }
        }

        private void OnAnyProgressEvent<T>(T _) => Refresh();

        private void Update()
        {
            if (!Application.isPlaying) return;
            _dirRefreshTimer -= Time.unscaledDeltaTime;
            if (_dirRefreshTimer > 0f) return;
            _dirRefreshTimer = 0.35f;
            UpdateDirectionAndRefresh();
        }

        public static string ComputeDirectionIndicator(float playerX, float targetX, float tolerance = 1.5f)
        {
            float dx = targetX - playerX;
            if (Mathf.Abs(dx) <= tolerance) return "•";
            return dx < 0f ? "<" : ">";
        }

        public void Refresh()
        {
            if (trackerText == null) return;
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "01_MainMenu" || sceneName == "00_Boot")
            {
                gameObject.SetActive(false);
                return;
            }

            QuestManager qm = QuestManager.Instance;
            if (qm == null)
            {
                trackerText.text = "Misión: Explora el Pueblo";
                return;
            }

            QuestDataSO current = qm.GetCurrentQuest();
            if (current == null)
            {
                trackerText.text = _isCollapsed
                    ? "<color=#7EF0A8>OK</color> Misiones"
                    : "<color=#7EF0A8>[OK] Todas las misiones completadas</color>";
                return;
            }

            bool ready = qm.AreObjectivesReady(current, InventoryManager.Instance);
            string statusIcon = ready ? "<color=#7EF0A8>[OK]</color>" : "<color=#FFD84D>•</color>";
            if (_isCollapsed)
            {
                trackerText.text = $"{statusIcon} <b>{current.title}</b> {_cachedDirArrow}";
                return;
            }
            string prog = qm.GetProgressSummary(current, InventoryManager.Instance);
            trackerText.text = $"{statusIcon} <b>{current.title}</b> {_cachedDirArrow}\n<size=90%>{prog}</size>";
        }

        private void UpdateDirectionAndRefresh()
        {
            GameObject player = GameObject.FindWithTag("Player");
            QuestManager qm = QuestManager.Instance;
            if (player == null || qm == null)
            {
                _cachedDirArrow = "•";
                return;
            }

            QuestDataSO current = qm.GetCurrentQuest();
            if (current == null)
            {
                _cachedDirArrow = "OK";
                return;
            }

            float px = player.transform.position.x;
            if (qm.AreObjectivesReady(current, InventoryManager.Instance))
            {
                var npc = FindAnyObjectByType<NPCInteractable>();
                _cachedDirArrow = npc != null ? ComputeDirectionIndicator(px, npc.transform.position.x) : "•";
            }
            else if (current.objectiveType == QuestObjectiveType.GelatinHunt)
            {
                var enemy = FindAnyObjectByType<EnemyAI>();
                _cachedDirArrow = enemy != null ? ComputeDirectionIndicator(px, enemy.transform.position.x) : ">";
            }
            else
            {
                var node = FindAnyObjectByType<ResourceNode>();
                _cachedDirArrow = node != null ? ComputeDirectionIndicator(px, node.transform.position.x) : ">";
            }

            Refresh();
        }

        private void HandleOpenQuestClicked()
        {
            GameObject target = questModalOverride;
            if (target == null)
            {
                var qUi = FindAnyObjectByType<QuestUI>(FindObjectsInactive.Include);
                if (qUi != null) target = qUi.gameObject;
            }
            if (target == null) return;

            if (UIModalManager.Instance != null)
            {
                UIModalManager.Instance.OpenModal(target);
            }
            else
            {
                target.SetActive(true);
            }
        }

        private void BuildUiIfNeeded()
        {
            if (backgroundImage == null) backgroundImage = gameObject.GetComponent<UnityEngine.UI.Image>();
            if (backgroundImage != null && frameSprite != null)
            {
                backgroundImage.sprite = frameSprite;
                backgroundImage.type = UnityEngine.UI.Image.Type.Sliced;
                backgroundImage.pixelsPerUnitMultiplier = 3.125f;
                backgroundImage.color = Color.white;
            }
            if (trackerText != null) return;

            var rt = GetComponent<RectTransform>();
            HUDController.PositionWidget(rt, false);

            var bg = backgroundImage != null ? backgroundImage : gameObject.AddComponent<UnityEngine.UI.Image>();
            backgroundImage = bg;
            if (frameSprite != null)
            {
                bg.sprite = frameSprite;
                bg.type = UnityEngine.UI.Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 3.125f;
                bg.color = Color.white;
            }
            else
            {
                bg.color = new Color32(29, 26, 42, 218);
            }

            openQuestButton = gameObject.GetComponent<UnityEngine.UI.Button>();
            if (openQuestButton == null) openQuestButton = gameObject.AddComponent<UnityEngine.UI.Button>();
            openQuestButton.targetGraphic = bg;

            var txtGo = new GameObject("TrackerText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(transform, false);
            var tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(12f, 4f);
            tRt.offsetMax = new Vector2(-26f, -4f);
            trackerText = txtGo.GetComponent<TextMeshProUGUI>();
            trackerText.fontSize = 13f;
            trackerText.enableAutoSizing = true;
            trackerText.fontSizeMin = 10f;
            trackerText.fontSizeMax = 18f;
            trackerText.color = UIStyleToolkit.ParchmentBright;
            trackerText.alignment = TextAlignmentOptions.MidlineLeft;
            trackerText.overflowMode = TextOverflowModes.Truncate;
            trackerText.raycastTarget = false;
        }
    }
}
