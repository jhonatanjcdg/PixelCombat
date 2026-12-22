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
        [SerializeField] private UnityEngine.UI.Image[] slotBackgrounds;
        [SerializeField] private TextMeshProUGUI feedbackText;
        [SerializeField] private Color defaultSlotColor = new(0.18f, 0.22f, 0.30f, 0.92f);
        [SerializeField] private Color selectedSlotColor = new(0.46f, 0.36f, 0.14f, 0.98f);

        [Header("Commercial Pixel Art Frames")]
        [SerializeField] private Sprite hotbarFrameSprite;
        [SerializeField] private Sprite slotNormalSprite;
        [SerializeField] private Sprite slotActiveSprite;
        [SerializeField] private float framePpuMultiplier = 2.083333f;
        [SerializeField] private float slotPpuMultiplier = 2.083333f;

        private float _feedbackTimer;
        private int _selectedSlotIndex = 0;

        private void Awake()
        {
            var frameImg = GetComponent<UnityEngine.UI.Image>();
            if (hotbarFrameSprite != null && frameImg != null)
            {
                frameImg.sprite = hotbarFrameSprite;
                frameImg.type = UnityEngine.UI.Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = framePpuMultiplier;
                frameImg.color = Color.white;
            }
            else
            {
                ModalVisualTheme.ApplyHudFrame(frameImg, ModalVisualTheme.Trim.Brass);
            }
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
            if (inv != null) _selectedSlotIndex = inv.SelectedHotbarIndex;
            int count = slotButtons != null ? slotButtons.Length : 0;

            for (int i = 0; i < count; i++)
            {
                InventorySlot slot = inv != null ? inv.GetLinkedHotbarSlot(i) : default;
                bool hasItem = !slot.IsEmpty;

                if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
                {
                    slotIcons[i].enabled = hasItem && slot.item.icon != null;
                    slotIcons[i].sprite = hasItem ? slot.item.icon : null;
                    slotIcons[i].preserveAspect = true;
                }

                if (slotQuantities != null && i < slotQuantities.Length && slotQuantities[i] != null)
                {
                    slotQuantities[i].enabled = hasItem && slot.quantity > 1;
                    slotQuantities[i].text = hasItem && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }

                if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                {
                    bool selected = i == _selectedSlotIndex;
                    if (slotNormalSprite != null && slotActiveSprite != null)
                    {
                        slotBackgrounds[i].sprite = selected ? slotActiveSprite : slotNormalSprite;
                        slotBackgrounds[i].type = UnityEngine.UI.Image.Type.Sliced;
                        slotBackgrounds[i].pixelsPerUnitMultiplier = slotPpuMultiplier;
                        slotBackgrounds[i].color = Color.white;
                        slotBackgrounds[i].rectTransform.localScale = selected ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
                    }
                    else
                    {
                        ModalVisualTheme.ApplyHudFrame(slotBackgrounds[i],
                            selected ? ModalVisualTheme.Trim.Brass : ModalVisualTheme.Trim.Azure, action: selected);
                        slotBackgrounds[i].color = Color.Lerp(Color.white, selected ? selectedSlotColor : defaultSlotColor, 0.22f);
                    }
                }
            }
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            Refresh();
        }

        private void HandleSlotClicked(int index)
        {
            bool wasAlreadySelected = _selectedSlotIndex == index;
            _selectedSlotIndex = index;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null)
            {
                Refresh();
                return;
            }

            inv.SelectHotbarSlot(index);
            Refresh();

            InventorySlot slot = inv.GetLinkedHotbarSlot(index);
            if (slot.IsEmpty)
            {
                if (feedbackText != null)
                {
                    feedbackText.text = $"Ranura {index + 1} vacía";
                    _feedbackTimer = 1.2f;
                }
                return;
            }

            bool isBook = slot.item.category == ItemCategory.Book;
            bool isConsumableOrTrap = slot.item.category == ItemCategory.Consumable || slot.item.category == ItemCategory.Trap;

            if (isBook || (isConsumableOrTrap && wasAlreadySelected))
            {
                inv.UseHotbarSlot(index, playerStats, out string msg);
                if (isBook && combinationPanel != null)
                {
                    UIModalManager.OpenPanel(combinationPanel);
                }
                if (feedbackText != null && !string.IsNullOrEmpty(msg))
                {
                    feedbackText.text = msg;
                    _feedbackTimer = 2.2f;
                }
                if (isBook)
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                }
            }
            else if (feedbackText != null)
            {
                feedbackText.text = isConsumableOrTrap
                    ? UIPlatformHints.FormatInteractPrompt($"{slot.item.displayName} (Pulsa ATK para usar)")
                    : slot.item.displayName;
                _feedbackTimer = 1.8f;
            }
        }
    }
}
