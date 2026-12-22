using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Lightweight hook attached to every modal panel so even direct SetActive(true/false) calls
    /// automatically enforce mutual exclusivity and z-ordering through UIModalManager.
    /// </summary>
    public sealed class UIModalEntry : MonoBehaviour
    {
        [SerializeField] private bool nonDismissible;

        public bool NonDismissible
        {
            get => nonDismissible;
            set => nonDismissible = value;
        }

        private void OnEnable()
        {
            UIModalManager.Instance?.NotifyModalEnabled(gameObject, nonDismissible);
        }

        private void OnDisable()
        {
            UIModalManager.Instance?.NotifyModalDisabled(gameObject);
        }
    }
}
