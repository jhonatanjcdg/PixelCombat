using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class StorageUI : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button closeButton;

        [Header("Backpack (24)")]
        [SerializeField] private UnityEngine.UI.Button[] backpackButtons;
        [SerializeField] private UnityEngine.UI.Image[] backpackIcons;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;

        [Header("Storage Vault (24)")]
        [SerializeField] private UnityEngine.UI.Button[] storageButtons;
        [SerializeField] private UnityEngine.UI.Image[] storageIcons;
        [SerializeField] private TextMeshProUGUI[] storageCounts;

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));

            if (backpackButtons != null)
            {
                for (int i = 0; i < backpackButtons.Length; i++)
                {
                    int idx = i;
                    if (backpackButtons[i] != null)
                    {
                        backpackButtons[i].onClick.AddListener(() => InventoryManager.Instance?.TransferToStorage(InventoryContainerType.Backpack, idx));
                    }
                }
            }

            if (storageButtons != null)
            {
                for (int i = 0; i < storageButtons.Length; i++)
                {
                    int idx = i;
                    if (storageButtons[i] != null)
                    {
                        storageButtons[i].onClick.AddListener(() => InventoryManager.Instance?.TransferFromStorage(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();

        public void Refresh()
        {
            RefreshContainer(InventoryContainerType.Backpack, backpackButtons, backpackIcons, backpackCounts);
            RefreshContainer(InventoryContainerType.StorageVault, storageButtons, storageIcons, storageCounts);
        }

        private static void RefreshContainer(
            InventoryContainerType type,
            UnityEngine.UI.Button[] buttons,
            UnityEngine.UI.Image[] icons,
            TextMeshProUGUI[] counts)
        {
            InventoryManager inv = InventoryManager.Instance;
            int len = buttons != null ? buttons.Length : 0;

            for (int i = 0; i < len; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(type, i) : default;
                bool has = !slot.IsEmpty;

                if (icons != null && i < icons.Length && icons[i] != null)
                {
                    icons[i].enabled = has && slot.item.icon != null;
                    icons[i].sprite = has ? slot.item.icon : null;
                }
                if (counts != null && i < counts.Length && counts[i] != null)
                {
                    counts[i].text = has ? slot.quantity.ToString() : string.Empty;
                }
            }
        }
    }
}
