using System.Collections;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Central per-scene modal panel coordinator ensuring strict mutual exclusivity across all menus:
    /// opening any registered modal automatically closes all other open modals, places a full-screen
    /// dark click-blocking backdrop underneath and brings the active modal to front.
    /// </summary>
    public sealed class UIModalManager : MonoBehaviour
    {
        public static UIModalManager Instance { get; private set; }

        [Header("Backdrop & Modals")]
        [SerializeField] private GameObject backdropScrim;
        [SerializeField] private TouchControls touchControls;
        [SerializeField] private GameObject[] registeredModals;

        private readonly List<GameObject> _modals = new();
        private bool _isSwitching;
        private bool _isShuttingDown;
        private RectTransform _displayedPanel;
        private RectTransform _displayedParent;
        private Vector2 _lastParentSize;
        private Vector2 _lastPanelSize;
        private bool _modalPausedGame;
        private float _previousTimeScale;
        private bool _nonDismissible;
        private GameObject _pendingModal;
        private bool _pendingNonDismissible;
        private bool _rejectOtherModals;
        public bool IsNonDismissible => HasOpenModal && _nonDismissible;
        private bool _coopWarningShownForOpen;
        private Coroutine _transitionRoutine;

        public GameObject ActiveModal { get; private set; }
        public GameObject BackdropScrim => backdropScrim;
        public bool HasOpenModal => ActiveModal != null && ActiveModal.activeSelf;
        public bool IsContextualPauseActive => _modalPausedGame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            _isShuttingDown = false;
            RebuildRegistry();
            if (backdropScrim != null)
            {
                backdropScrim.SetActive(false);
            }
        }

        private void OnDisable()
        {
            _isShuttingDown = true;
            EventBus.Unsubscribe<PlayerDiedEvent>(HandlePlayerDied);
            RestoreTimeScaleIfModalPaused();
        }

        private void OnEnable()
        {
            _isShuttingDown = false;
            EventBus.Subscribe<PlayerDiedEvent>(HandlePlayerDied);
        }

        private void HandlePlayerDied(PlayerDiedEvent evt)
        {
            CloseAllModals();
        }

        private void LateUpdate()
        {
            // OnEnable can request another panel (e.g. a pending cloud conflict).
            // Finish the current activation before disabling its hierarchy.
            if (_pendingModal != null)
            {
                var next = _pendingModal;
                _pendingModal = null;
                OpenModal(next, _pendingNonDismissible);
            }
            if (!HasOpenModal)
            {
                if (_modalPausedGame || _coopWarningShownForOpen)
                {
                    RefreshBackdropVisibility();
                    UpdateContextualPause();
                }
                return;
            }
            if (_modalPausedGame == CoopRuntimeBridge.IsCoopSessionActive)
                UpdateContextualPause();

            if (_rejectOtherModals)
            {
                _rejectOtherModals = false;
                CloseAllExceptInternal(ActiveModal);
            }
            if (_displayedPanel == null || _displayedPanel.gameObject != ActiveModal)
            {
                _displayedPanel = ActiveModal.transform as RectTransform;
                _displayedParent = _displayedPanel != null ? _displayedPanel.parent as RectTransform : null;
                _lastParentSize = Vector2.zero;
                _lastPanelSize = Vector2.zero;
                if (_displayedPanel != null && _displayedPanel.anchorMin == _displayedPanel.anchorMax)
                    UIStyleToolkit.ApplyModalTheme(ActiveModal.transform);
            }

            if (_displayedParent == null) return;
            Vector2 parentSize = _displayedParent.rect.size;
            Vector2 panelSize = _displayedPanel.rect.size;
            if (parentSize == _lastParentSize && panelSize == _lastPanelSize) return;

            FitBackdropToCanvas();
            UIStyleToolkit.ApplyMobileModalLayout(_displayedPanel);
            _lastParentSize = parentSize;
            _lastPanelSize = panelSize;
        }

        private void OnDestroy()
        {
            _isShuttingDown = true;
            EventBus.Unsubscribe<PlayerDiedEvent>(HandlePlayerDied);
            RestoreTimeScaleIfModalPaused();
            if (Instance == this) Instance = null;
        }

        public void InitializeForTests(GameObject backdrop, TouchControls controls, params GameObject[] modals)
        {
            Instance = this;
            backdropScrim = backdrop;
            touchControls = controls;
            registeredModals = modals;
            RebuildRegistry();
            if (backdropScrim != null) backdropScrim.SetActive(false);
            ActiveModal = null;
        }

        private void RebuildRegistry()
        {
            _modals.Clear();
            if (registeredModals == null) return;
            for (int i = 0; i < registeredModals.Length; i++)
            {
                if (registeredModals[i] != null && !_modals.Contains(registeredModals[i]))
                {
                    _modals.Add(registeredModals[i]);
                }
            }
        }

        public void RegisterModal(GameObject modal)
        {
            if (modal == null) return;
            if (!_modals.Contains(modal))
            {
                _modals.Add(modal);
            }
        }

        private void PlayModalOpenTransition(GameObject modal)
        {
            if (modal == null || !Application.isPlaying || !gameObject.activeInHierarchy) return;

            var cg = modal.GetComponent<CanvasGroup>();
            if (cg == null) cg = modal.AddComponent<CanvasGroup>();

            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(FadeInModalRoutine(cg));
        }

        // Only the safe-area layout owns localScale, including during a resize.
        private IEnumerator FadeInModalRoutine(CanvasGroup cg)
        {
            const float duration = 0.14f;
            float elapsed = 0f;
            cg.alpha = 0f;

            while (elapsed < duration)
            {
                if (cg == null) yield break;
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - (1f - t) * (1f - t);
                cg.alpha = eased;
                yield return null;
            }

            if (cg != null) cg.alpha = 1f;
            _transitionRoutine = null;
        }

        public void OpenModal(GameObject modal, bool nonDismissible = false)
        {
            if (modal == null || _isShuttingDown) return;
            if (ActiveModal == modal && HasOpenModal)
            {
                _nonDismissible |= nonDismissible;
                return;
            }
            if (IsNonDismissible) return;
            if (_isSwitching)
            {
                _pendingModal = modal;
                _pendingNonDismissible = nonDismissible;
                return;
            }
            _nonDismissible = nonDismissible;
            RegisterModal(modal);

            _isSwitching = true;
            try
            {
                CloseAllExceptInternal(modal);
                PositionBackdropAndModalOnTop(modal);
                ActiveModal = modal;
                if (!modal.activeSelf)
                {
                    modal.SetActive(true);
                }
                PlayModalOpenTransition(modal);
            }
            finally
            {
                _isSwitching = false;
            }

            UpdateContextualPause();
            EventBus.Publish(new UiModalOpenedEvent());
        }

        public static void OpenPanel(GameObject panel)
        {
            if (panel == null) return;
            if (Instance != null) Instance.OpenModal(panel);
            else
            {
                panel.SetActive(true);
                EventBus.Publish(new UiModalOpenedEvent());
            }
        }

        public void ToggleModal(GameObject modal)
        {
            if (modal == null) return;
            if (modal.activeSelf)
            {
                CloseModal(modal);
            }
            else
            {
                OpenModal(modal);
            }
        }

        public void CloseModal(GameObject modal, bool force = false)
        {
            if (modal == null || (ActiveModal == modal && IsNonDismissible && !force)) return;
            if (_isSwitching) return;
            _isSwitching = true;
            try
            {
                if (modal.activeSelf) modal.SetActive(false);
                if (ActiveModal == modal)
                {
                    ActiveModal = null;
                    _nonDismissible = false;
                }
            }
            finally
            {
                _isSwitching = false;
            }
            RefreshBackdropVisibility();
            UpdateContextualPause();
        }

        public void CloseAllModals()
        {
            if (IsNonDismissible || _isSwitching) return;
            _isSwitching = true;
            try
            {
                for (int i = 0; i < _modals.Count; i++)
                {
                    GameObject m = _modals[i];
                    if (m != null && m.activeSelf)
                    {
                        m.SetActive(false);
                    }
                }
                ActiveModal = null;
                if (backdropScrim != null) backdropScrim.SetActive(false);
            }
            finally
            {
                _isSwitching = false;
            }
            UpdateContextualPause();
        }

        /// <summary>
        /// Invoked automatically by UIModalEntry.OnEnable() so even direct panel.SetActive(true)
        /// calls enforce exclusivity, backdrop placement, and front z-order.
        /// </summary>
        public void NotifyModalEnabled(GameObject modal, bool nonDismissible = false)
        {
            if (_isSwitching || modal == null || ActiveModal == modal) return;
            if (IsNonDismissible)
            {
                RegisterModal(modal);
                _rejectOtherModals = true;
                return;
            }
            OpenModal(modal, nonDismissible);
        }

        public void NotifyModalDisabled(GameObject modal)
        {
            if (_isSwitching || _isShuttingDown || modal == null || !gameObject.activeInHierarchy) return;
            if (ActiveModal == modal)
            {
                ActiveModal = null;
            }
            RefreshBackdropVisibility();
            UpdateContextualPause();
        }

        // Standalone panels in isolated previews have no scene coordinator.
        internal static void SetStandalonePause(bool paused)
        {
            CoopRuntimeBridge.IsLocalInputPaused = paused;
            if (!CoopRuntimeBridge.IsCoopSessionActive) Time.timeScale = paused ? 0f : 1f;
        }

        private void UpdateContextualPause()
        {
            if (HasOpenModal)
            {
                if (touchControls != null) touchControls.SetModalBlocked(true);
                CoopRuntimeBridge.IsLocalInputPaused = true;
                if (CoopRuntimeBridge.IsCoopSessionActive)
                {
                    if (Time.timeScale == 0f && _modalPausedGame)
                    {
                        Time.timeScale = _previousTimeScale;
                    }
                    _modalPausedGame = false;

                    if (!_coopWarningShownForOpen)
                    {
                        _coopWarningShownForOpen = true;
                        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                        if (sceneName == "03_Exploration" || sceneName == "04_Arena" || sceneName == "05_Survival")
                        {
                            EventBus.Publish(new CoopToastMessageEvent("Cooperativo activo: el combate continúa mientras consultas el panel."));
                        }
                    }
                }
                else
                {
                    if (!_modalPausedGame)
                    {
                        GameFeelManager.Instance?.CancelHitStop();
                        _previousTimeScale = Time.timeScale;
                    }
                    Time.timeScale = 0f;
                    _modalPausedGame = true;
                }
            }
            else
            {
                _coopWarningShownForOpen = false;
                RestoreTimeScaleIfModalPaused();
            }
        }

        private void RestoreTimeScaleIfModalPaused()
        {
            if (_modalPausedGame)
            {
                _modalPausedGame = false;
                if (Time.timeScale == 0f)
                {
                    Time.timeScale = _previousTimeScale;
                }
            }
            CoopRuntimeBridge.IsLocalInputPaused = false;
            if (touchControls != null) touchControls.SetModalBlocked(false);
        }

        private void CloseAllExceptInternal(GameObject keepOpen)
        {
            for (int i = 0; i < _modals.Count; i++)
            {
                GameObject other = _modals[i];
                if (other != null && other != keepOpen && other.activeSelf)
                {
                    other.SetActive(false);
                }
            }
        }

        private void PositionBackdropAndModalOnTop(GameObject modal)
        {
            if (modal == null) return;
            _displayedPanel = null;

            // Move the container forward while preserving its safe-area anchors.
            Transform ancestor = modal.transform.parent;
            while (ancestor != null && ancestor.GetComponent<Canvas>() == null)
            {
                ancestor.SetAsLastSibling();
                ancestor = ancestor.parent;
            }

            EnsureBackdropConfigured(modal.transform.parent);

            if (backdropScrim != null)
            {
                if (backdropScrim.transform.parent != modal.transform.parent && modal.transform.parent != null)
                {
                    backdropScrim.transform.SetParent(modal.transform.parent, false);
                }
                backdropScrim.transform.SetAsLastSibling();
                backdropScrim.SetActive(true);
            }

            modal.transform.SetAsLastSibling();
            // Catch taps on the panel's padding before they reach the dismiss button.
            if (modal.TryGetComponent<Image>(out var surface)) surface.raycastTarget = true;
            FitBackdropToCanvas();
        }

        private void FitBackdropToCanvas()
        {
            // The window stays in the safe area, but its scrim must also cover the margins.
            if (backdropScrim == null || backdropScrim.transform is not RectTransform scrim
                || scrim.parent is not RectTransform parent) return;
            var canvas = parent.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.rootCanvas.transform is not RectTransform root) return;
            Vector2 min = parent.InverseTransformPoint(root.TransformPoint(root.rect.min));
            Vector2 max = parent.InverseTransformPoint(root.TransformPoint(root.rect.max));
            scrim.offsetMin = min - parent.rect.min;
            scrim.offsetMax = max - parent.rect.max;
        }

        private void EnsureBackdropConfigured(Transform targetParent)
        {
            if (backdropScrim == null && targetParent != null)
            {
                backdropScrim = new GameObject("ModalBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
                backdropScrim.transform.SetParent(targetParent, false);
            }
            if (backdropScrim == null) return;

            var rt = backdropScrim.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            var img = backdropScrim.GetComponent<Image>();
            if (img == null) img = backdropScrim.AddComponent<Image>();
            img.color = new Color32(12, 10, 22, 198);
            img.raycastTarget = true;

            var btn = backdropScrim.GetComponent<Button>();
            if (btn == null) btn = backdropScrim.AddComponent<Button>();
            btn.enabled = true;
            btn.interactable = true;
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = img;
            btn.onClick.RemoveListener(CloseAllModals);
            btn.onClick.AddListener(CloseAllModals);
        }

        private void RefreshBackdropVisibility()
        {
            if (_isShuttingDown || !gameObject.activeInHierarchy) return;

            GameObject remainingActive = null;
            for (int i = 0; i < _modals.Count; i++)
            {
                if (_modals[i] != null && _modals[i].activeSelf)
                {
                    remainingActive = _modals[i];
                    break;
                }
            }

            ActiveModal = remainingActive;
            if (backdropScrim != null)
            {
                backdropScrim.SetActive(remainingActive != null);
                if (remainingActive != null && backdropScrim.transform.parent == remainingActive.transform.parent)
                {
                    backdropScrim.transform.SetAsLastSibling();
                    remainingActive.transform.SetAsLastSibling();
                }
            }
        }
    }
}
