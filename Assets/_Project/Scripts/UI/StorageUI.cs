using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class StorageUI : MonoBehaviour
    {
        [SerializeField] private Button closeButton;

        [Header("Backpack (25 = 5x5)")]
        [SerializeField] private Button[] backpackButtons;
        [SerializeField] private Image[] backpackIcons;
        [SerializeField] private Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;

        [Header("Storage Vault (48 = 8x6; starts at 24 unlocked, +1 slot PSG2 unlock)")]
        [SerializeField] private Button[] storageButtons;
        [SerializeField] private Image[] storageIcons;
        [SerializeField] private Image[] storageBorders;
        [SerializeField] private Image[] storageLockIcons;
        [SerializeField] private TextMeshProUGUI[] storageCounts;

        [Header("Expandable Storage Controls (+1 slot PSG2 Style)")]
        [SerializeField] private TextMeshProUGUI storageCapacityText;
        [SerializeField] private Button expandWithGoldButton;
        [SerializeField] private TextMeshProUGUI expandGoldCostText;
        [SerializeField] private Button expandWithGemsButton;
        [SerializeField] private TextMeshProUGUI expandGemsCostText;
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        private int _pendingLockedSlotTap = -1;

        private static readonly Color HotbarRowBorder = new(0.84f, 0.66f, 0.22f, 0.85f);
        private static readonly Color LockedSlotBorder = new(0.16f, 0.17f, 0.22f, 0.78f);
        private static readonly Color NextUnlockableSlotBorder = new(0.76f, 0.56f, 0.22f, 0.92f);

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (expandWithGoldButton != null) expandWithGoldButton.onClick.AddListener(HandleUnlockSingleWithGold);
            if (expandWithGemsButton != null) expandWithGemsButton.onClick.AddListener(HandleUnlockSingleWithGems);

            if (backpackButtons != null)
            {
                for (int i = 0; i < backpackButtons.Length; i++)
                {
                    int idx = i;
                    if (backpackButtons[i] != null)
                    {
                        backpackButtons[i].onClick.AddListener(() =>
                        {
                            if (!InventoryDragController.ShouldSuppressClick)
                            {
                                _pendingLockedSlotTap = -1;
                                if (InventoryManager.Instance != null &&
                                    InventoryManager.Instance.TransferToStorage(InventoryContainerType.Backpack, idx))
                                {
                                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
                                }
                            }
                        });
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
                        storageButtons[i].onClick.AddListener(() => HandleStorageSlotClicked(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            _pendingLockedSlotTap = -1;
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<EconomyChangedEvent>(OnEconomyChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EconomyChangedEvent>(OnEconomyChanged);
            InventoryDragController.Instance?.EndDrag();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();
        private void OnEconomyChanged(EconomyChangedEvent evt) => Refresh();

        private void HandleStorageSlotClicked(int idx)
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;

            if (!inv.IsStorageSlotUnlocked(idx))
            {
                if (!inv.GetNextSingleStorageSlotCost(out int goldCost, out int gemCost)) return;

                // Two-tap quick unlock directly on any locked slot (first tap previews cost, second tap buys +1 slot!)
                if (_pendingLockedSlotTap == idx)
                {
                    _pendingLockedSlotTap = -1;
                    PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
                    if (save != null && save.gold >= goldCost)
                    {
                        HandleUnlockSingleWithGold();
                    }
                    else if (save != null && save.gems >= gemCost)
                    {
                        HandleUnlockSingleWithGems();
                    }
                    else if (feedbackText != null)
                    {
                        feedbackText.text = $"Necesitas {goldCost} Oro o {gemCost} Gemas para abrir +1 ranura.";
                    }
                    return;
                }

                _pendingLockedSlotTap = idx;
                if (feedbackText != null)
                {
                    feedbackText.text = $"Desbloquear ranura #{inv.UnlockedStorageSlots + 1}: {goldCost} Oro o {gemCost} Gemas. Toca otra vez o usa los botones.";
                }
                Refresh();
                return;
            }

            _pendingLockedSlotTap = -1;
            if (inv.TransferFromStorage(idx))
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
            }
        }

        private void HandleUnlockSingleWithGold()
        {
            _pendingLockedSlotTap = -1;
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            inv.TryUnlockSingleStorageSlotWithGold(save, out string msg);
            if (feedbackText != null) feedbackText.text = msg;
            Refresh();
        }

        private void HandleUnlockSingleWithGems()
        {
            _pendingLockedSlotTap = -1;
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            inv.TryUnlockSingleStorageSlotWithGems(save, out string msg);
            if (feedbackText != null) feedbackText.text = msg;
            Refresh();
        }

        public void Refresh()
        {
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;

            if (goldCountText != null) goldCountText.text = (save != null ? save.gold : 0).ToString();
            if (gemCountText != null) gemCountText.text = (save != null ? save.gems : 0).ToString();

            RefreshBackpack(inv);
            RefreshStorage(inv);
            RefreshExpansionControls(inv, save);
        }

        private void RefreshBackpack(InventoryManager inv)
        {
            int len = backpackButtons != null ? backpackButtons.Length : 0;
            for (int i = 0; i < len; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, i) : default;
                bool has = !slot.IsEmpty;

                if (backpackIcons != null && i < backpackIcons.Length && backpackIcons[i] != null)
                {
                    backpackIcons[i].enabled = has && slot.item.icon != null;
                    backpackIcons[i].sprite = has ? slot.item.icon : null;
                    backpackIcons[i].preserveAspect = true;
                }
                if (backpackBorders != null && i < backpackBorders.Length && backpackBorders[i] != null)
                {
                    backpackBorders[i].color = has
                        ? UIStylePalette.GetRarityColor(slot.item.rarity)
                        : (i < InventoryManager.HotbarSize ? HotbarRowBorder : UIStylePalette.EmptySlotBorder);
                }
                if (backpackCounts != null && i < backpackCounts.Length && backpackCounts[i] != null)
                {
                    backpackCounts[i].text = has && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }
        }

        private void RefreshStorage(InventoryManager inv)
        {
            int len = storageButtons != null ? storageButtons.Length : 0;
            int unlocked = inv != null ? inv.UnlockedStorageSlots : InventoryManager.InitialUnlockedStorageSlots;

            for (int i = 0; i < len; i++)
            {
                bool isUnlocked = i < unlocked;
                bool isNextUnlockable = i == unlocked;
                InventorySlot slot = (inv != null && isUnlocked) ? inv.GetSlot(InventoryContainerType.StorageVault, i) : default;
                bool has = isUnlocked && !slot.IsEmpty;

                if (storageIcons != null && i < storageIcons.Length && storageIcons[i] != null)
                {
                    storageIcons[i].enabled = has && slot.item.icon != null;
                    storageIcons[i].sprite = has ? slot.item.icon : null;
                    storageIcons[i].preserveAspect = true;
                }
                if (storageLockIcons != null && i < storageLockIcons.Length && storageLockIcons[i] != null)
                {
                    storageLockIcons[i].enabled = !isUnlocked;
                    storageLockIcons[i].color = isNextUnlockable
                        ? new Color(1f, 0.86f, 0.36f, 0.96f)
                        : new Color(0.68f, 0.72f, 0.84f, 0.75f);
                    storageLockIcons[i].preserveAspect = true;
                }
                if (storageBorders != null && i < storageBorders.Length && storageBorders[i] != null)
                {
                    if (!isUnlocked)
                    {
                        storageBorders[i].color = (isNextUnlockable || i == _pendingLockedSlotTap)
                            ? NextUnlockableSlotBorder
                            : LockedSlotBorder;
                    }
                    else
                    {
                        storageBorders[i].color = has
                            ? UIStylePalette.GetRarityColor(slot.item.rarity)
                            : UIStylePalette.EmptySlotBorder;
                    }
                }
                if (storageCounts != null && i < storageCounts.Length && storageCounts[i] != null)
                {
                    if (has && slot.quantity > 1)
                    {
                        storageCounts[i].text = slot.quantity.ToString();
                    }
                    else if (isNextUnlockable && inv != null && inv.GetNextSingleStorageSlotCost(out int gCost, out _))
                    {
                        storageCounts[i].text = $"{gCost}g";
                    }
                    else
                    {
                        storageCounts[i].text = string.Empty;
                    }
                }
            }
        }

        private void RefreshExpansionControls(InventoryManager inv, PlayerSaveData save)
        {
            int unlocked = inv != null ? inv.UnlockedStorageSlots : InventoryManager.InitialUnlockedStorageSlots;
            if (storageCapacityText != null)
            {
                storageCapacityText.text = $"BAÚL COMPARTIDO ({unlocked} / {InventoryManager.StorageSize} RANURAS)";
            }

            int goldCost = 0;
            int gemCost = 0;
            bool canExpand = inv != null && inv.GetNextSingleStorageSlotCost(out goldCost, out gemCost);

            if (expandWithGoldButton != null)
            {
                expandWithGoldButton.gameObject.SetActive(canExpand);
                expandWithGoldButton.interactable = canExpand && save != null && save.gold >= goldCost;
            }
            if (expandGoldCostText != null)
            {
                expandGoldCostText.text = canExpand ? $"+1 Ranura  |  {goldCost}" : "MÁXIMO";
            }

            if (expandWithGemsButton != null)
            {
                expandWithGemsButton.gameObject.SetActive(canExpand);
                expandWithGemsButton.interactable = canExpand && save != null && save.gems >= gemCost;
            }
            if (expandGemsCostText != null)
            {
                expandGemsCostText.text = canExpand ? $"+1 Ranura  |  {gemCost}" : "MÁXIMO";
            }
        }
    }
}
