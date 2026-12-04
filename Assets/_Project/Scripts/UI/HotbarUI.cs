using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class HotbarUI : MonoBehaviour
    {
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private GameObject combinationPanel;
        [SerializeField] private UnityEngine.UI.Button[] slotButtons;
        [SerializeField] private UnityEngine.UI.Image[] slotIcons;
        [SerializeField] private TextMeshProUGUI[] slotQuantities;
        [SerializeField] private TextMeshProUGUI feedbackText;

        private float _feedbackTimer;

        private void Awake()
        {
            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int idx = i;
                    if (slotButtons[i] != null)
                    {
                        slotButtons[i].onClick.AddListener(() => HandleSlotClicked(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
        }

        private void Start()
        {
            Refresh();
        }

        private void Update()
        {
            if (_feedbackTimer > 0f)
            {
                _feedbackTimer -= Time.deltaTime;
                if (_feedbackTimer <= 0f && feedbackText != null)
                {
                    feedbackText.text = string.Empty;
                }
            }
        }

        public void Refresh()
        {
            InventoryManager inv = InventoryManager.Instance;
            int count = slotButtons != null ? slotButtons.Length : 0;

            for (int i = 0; i < count; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Hotbar, i) : default;
                bool hasItem = !slot.IsEmpty;

                if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
                {
                    slotIcons[i].enabled = hasItem && slot.item.icon != null;
                    slotIcons[i].sprite = hasItem ? slot.item.icon : null;
                }

                if (slotQuantities != null && i < slotQuantities.Length && slotQuantities[i] != null)
                {
                    slotQuantities[i].text = hasItem ? slot.quantity.ToString() : string.Empty;
                }
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            Refresh();
        }

        private void HandleSlotClicked(int index)
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;

            InventorySlot slot = inv.GetSlot(InventoryContainerType.Hotbar, index);
            bool isBook = !slot.IsEmpty && slot.item.category == ItemCategory.Book;

            inv.UseHotbarSlot(index, playerStats, out string msg);
            if (isBook && combinationPanel != null)
            {
                combinationPanel.SetActive(true);
            }

            if (feedbackText != null && !string.IsNullOrEmpty(msg))
            {
                feedbackText.text = msg;
                _feedbackTimer = 2.2f;
            }
        }
    }
}
