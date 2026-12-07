using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Lightweight hook attached to every modal panel so even direct SetActive(true/false) calls
    /// automatically enforce mutual exclusivity and z-ordering through UIModalManager.
    /// </summary>
    public sealed class UIModalEntry : MonoBehaviour
    {
        private void OnEnable()
        {
            UIModalManager.Instance?.NotifyModalEnabled(gameObject);
        }

        private void OnDisable()
        {
            UIModalManager.Instance?.NotifyModalDisabled(gameObject);
        }
    }
}
