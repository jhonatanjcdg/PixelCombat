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

        public GameObject ActiveModal { get; private set; }
        public GameObject BackdropScrim => backdropScrim;
        public bool HasOpenModal => ActiveModal != null && ActiveModal.activeSelf;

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
        }

        private void OnEnable()
        {
            _isShuttingDown = false;
        }

        private void LateUpdate()
        {
            if (!HasOpenModal) return;

            if (_displayedPanel == null || _displayedPanel.gameObject != ActiveModal)
            {
                _displayedPanel = ActiveModal.transform as RectTransform;
                _displayedParent = _displayedPanel != null ? _displayedPanel.parent as RectTransform : null;
                _lastParentSize = Vector2.zero;
                _lastPanelSize = Vector2.zero;
                UIStyleToolkit.ApplyModalTheme(ActiveModal.transform);
            }

            if (_displayedParent == null) return;
            Vector2 parentSize = _displayedParent.rect.size;
            Vector2 panelSize = _displayedPanel.rect.size;
            if (parentSize == _lastParentSize && panelSize == _lastPanelSize) return;

            UIStyleToolkit.ApplyMobileModalLayout(_displayedPanel);
            _lastParentSize = parentSize;
            _lastPanelSize = panelSize;
        }

        private void OnDestroy()
        {
            _isShuttingDown = true;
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

        public void OpenModal(GameObject modal)
        {
            if (modal == null) return;
            RegisterModal(modal);

            _isSwitching = true;
            try
            {
                CloseAllExceptInternal(modal);
                PositionBackdropAndModalOnTop(modal);
                if (!modal.activeSelf)
                {
                    modal.SetActive(true);
                }
                ActiveModal = modal;
            }
            finally
            {
                _isSwitching = false;
            }

            touchControls?.ReleaseAllInputs();
            EventBus.Publish(new UiModalOpenedEvent());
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

        public void CloseModal(GameObject modal)
        {
            if (modal == null) return;
            if (modal.activeSelf)
            {
                modal.SetActive(false);
            }
            if (ActiveModal == modal)
            {
                ActiveModal = null;
            }
            RefreshBackdropVisibility();
        }

        public void CloseAllModals()
        {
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
        }

        /// <summary>
        /// Invoked automatically by UIModalEntry.OnEnable() so even direct panel.SetActive(true)
        /// calls enforce exclusivity, backdrop placement, and front z-order.
        /// </summary>
        public void NotifyModalEnabled(GameObject modal)
        {
            if (_isSwitching || modal == null) return;
            RegisterModal(modal);

            _isSwitching = true;
            try
            {
                CloseAllExceptInternal(modal);
                PositionBackdropAndModalOnTop(modal);
                ActiveModal = modal;
            }
            finally
            {
                _isSwitching = false;
            }

            touchControls?.ReleaseAllInputs();
            EventBus.Publish(new UiModalOpenedEvent());
        }

        public void NotifyModalDisabled(GameObject modal)
        {
            if (_isSwitching || _isShuttingDown || modal == null || !gameObject.activeInHierarchy) return;
            if (ActiveModal == modal)
            {
                ActiveModal = null;
            }
            RefreshBackdropVisibility();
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
