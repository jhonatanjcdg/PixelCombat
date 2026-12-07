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
    /// dark click-blocking backdrop (alpha 0.78) underneath, and brings the active modal to front.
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
            if (backdropScrim != null)
            {
                if (backdropScrim.transform.parent == modal.transform.parent)
                {
                    backdropScrim.transform.SetAsLastSibling();
                }
                backdropScrim.SetActive(true);
            }

            modal.transform.SetAsLastSibling();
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
