using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class PanelToggleButton : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button button;
        [SerializeField] private GameObject targetPanel;

        private void Awake()
        {
            if (button == null) button = GetComponent<UnityEngine.UI.Button>();
            if (button != null)
            {
                button.onClick.AddListener(ToggleTarget);
            }
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(ToggleTarget);
            }
        }

        private void ToggleTarget()
        {
            if (targetPanel != null)
            {
                if (UIModalManager.Instance != null)
                {
                    UIModalManager.Instance.ToggleModal(targetPanel);
                    return;
                }

                bool open = !targetPanel.activeSelf;
                targetPanel.SetActive(open);
                if (open)
                {
                    PixelFrontier.Core.EventBus.Publish(new PixelFrontier.Combat.UiModalOpenedEvent());
                }
            }
        }
    }
}
