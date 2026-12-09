using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// v0.7.2 Shared Account Storage Chest with 6 Warm Wood & Parchment Tabs (6 x 25 = 150 slots).
    /// Starts with 2 tabs unlocked; Tabs 3-6 unlockable directly in the Chest with Gold or Gems (account-shared!).
    /// </summary>
    public sealed class StorageUI : MonoBehaviour
    {
        [SerializeField] private Button closeButton;

        [Header("Backpack (Fixed 25 = 5x5)")]
        [SerializeField] private Button[] backpackButtons;
        [SerializeField] private Image[] backpackIcons;
        [SerializeField] private Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;

        [Header("6-Tab Shared Storage Vault (25 visible per tab = 150 total slots)")]
        [SerializeField] private Button[] storageButtons;
        [SerializeField] private Image[] storageIcons;
        [SerializeField] private Image[] storageBorders;
        [SerializeField] private TextMeshProUGUI[] storageCounts;

        [Header("6 Warm Wood Storage Tabs")]
        [SerializeField] private Button[] storageTabButtons;
        [SerializeField] private Image[] storageTabBackgrounds;
        [SerializeField] private Image[] storageTabLockIcons;
        [SerializeField] private Sprite tabActiveSprite;
        [SerializeField] private Sprite tabInactiveSprite;
        [SerializeField] private TextMeshProUGUI storageCapacityText;
        [SerializeField] private GameObject unlockTabBar;
        [SerializeField] private Button unlockTabGoldButton;
        [SerializeField] private TextMeshProUGUI unlockTabGoldLabel;
        [SerializeField] private Button unlockTabGemsButton;
        [SerializeField] private TextMeshProUGUI unlockTabGemsLabel;
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        private int _activeStorageTab;
        private InventoryManager _overrideInventory;

        public int ActiveStorageTab => _activeStorageTab;
        public int ToGlobalStorageIndex(int localIndex) => (_activeStorageTab * InventoryManager.StorageSlotsPerTab) + localIndex;
        public Button[] StorageTabButtons => storageTabButtons;

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;

        private static readonly Color HotbarRowParchment = new(1f, 0.97f, 0.84f, 1f);
        private static readonly Color ParchmentEmpty = Color.white;
        private static readonly Color ActiveTabTint = Color.white;
        private static readonly Color InactiveTabTint = Color.white;
        private static readonly Color LockedTabTint = new(0.66f, 0.56f, 0.46f, 0.88f);

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (unlockTabGoldButton != null) unlockTabGoldButton.onClick.AddListener(HandleUnlockTabWithGold);
            if (unlockTabGemsButton != null) unlockTabGemsButton.onClick.AddListener(HandleUnlockTabWithGems);

            if (storageTabButtons != null)
            {
                for (int t = 0; t < storageTabButtons.Length; t++)
                {
                    int tabIdx = t;
                    if (storageTabButtons[t] != null)
                    {
                        storageTabButtons[t].onClick.AddListener(() => HandleStorageTabClicked(tabIdx));
                    }
                }
            }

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
                                InventoryManager inv = ResolveInventory();
                                if (inv != null && inv.TransferToStorage(InventoryContainerType.Backpack, idx, _activeStorageTab))
                                {
                                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
                                    Refresh();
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
                    int localIdx = i;
                    if (storageButtons[i] != null)
                    {
                        storageButtons[i].onClick.AddListener(() => HandleStorageSlotClicked(localIdx));
                    }
                }
            }
        }

        private void OnEnable()
        {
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

        public void InitializeForTests(InventoryManager invOverride, Button[] tabs = null, Image[] tabBgs = null, Image[] tabLocks = null)
        {
            _overrideInventory = invOverride;
            if (tabs != null) storageTabButtons = tabs;
            if (tabBgs != null) storageTabBackgrounds = tabBgs;
            if (tabLocks != null) storageTabLockIcons = tabLocks;
        }

        public void ShowStatusMessage(string msg)
        {
            if (feedbackText != null) feedbackText.text = msg ?? string.Empty;
        }

        public void SelectStorageTab(int tabIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null || !inv.IsStorageTabUnlocked(tabIndex)) return;
            _activeStorageTab = tabIndex;
            Refresh();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();
        private void OnEconomyChanged(EconomyChangedEvent evt) => Refresh();

        private void HandleStorageTabClicked(int tabIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null) return;

            if (inv.IsStorageTabUnlocked(tabIndex))
            {
                _activeStorageTab = tabIndex;
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.65f);
                Refresh();
                return;
            }

            if (inv.GetNextStorageTabUnlockCost(out int goldCost, out int gemCost))
            {
                ShowStatusMessage($"Pestaña {tabIndex + 1} bloqueada. Desbloquea la siguiente por {goldCost} Oro o {gemCost} Gemas.");
            }
        }

        private void HandleStorageSlotClicked(int localIndex)
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            InventoryManager inv = ResolveInventory();
            if (inv == null) return;

            int globalIdx = ToGlobalStorageIndex(localIndex);
            if (!inv.IsStorageSlotUnlocked(globalIdx)) return;

            if (inv.TransferFromStorage(globalIdx))
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
                Refresh();
            }
        }

        private void HandleUnlockTabWithGold()
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            if (inv.TryUnlockNextStorageTabWithGold(save, out string msg))
            {
                _activeStorageTab = inv.UnlockedStorageTabs - 1;
                Refresh();
            }
            ShowStatusMessage(msg);
        }

        private void HandleUnlockTabWithGems()
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            if (inv.TryUnlockNextStorageTabWithGems(save, out string msg))
            {
                _activeStorageTab = inv.UnlockedStorageTabs - 1;
                Refresh();
            }
            ShowStatusMessage(msg);
        }

        public void Refresh()
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;

            if (goldCountText != null) goldCountText.text = (save != null ? save.gold : 0).ToString();
            if (gemCountText != null) gemCountText.text = (save != null ? save.gems : 0).ToString();

            int unlockedTabs = inv != null ? inv.UnlockedStorageTabs : InventoryManager.InitialUnlockedStorageTabs;
            if (_activeStorageTab >= unlockedTabs) _activeStorageTab = 0;

            RefreshBackpack(inv);
            RefreshStorageTabs(inv, save, unlockedTabs);
            RefreshStorageSlots(inv);
        }

        private void RefreshBackpack(InventoryManager inv)
        {
            int len = backpackButtons != null ? backpackButtons.Length : 0;
            for (int i = 0; i < len; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, i) : default;
                bool has = !slot.IsEmpty;
                bool isHotbar = i < InventoryManager.HotbarSize;

                if (backpackIcons != null && i < backpackIcons.Length && backpackIcons[i] != null)
                {
                    backpackIcons[i].enabled = has && slot.item.icon != null;
                    backpackIcons[i].sprite = has ? slot.item.icon : null;
                    backpackIcons[i].preserveAspect = true;
                }
                if (backpackBorders != null && i < backpackBorders.Length && backpackBorders[i] != null)
                {
                    Color baseCol = isHotbar ? HotbarRowParchment : ParchmentEmpty;
                    backpackBorders[i].color = has
                        ? Color.Lerp(baseCol, UIStylePalette.GetRarityColor(slot.item.rarity), 0.22f)
                        : baseCol;
                }
                if (backpackCounts != null && i < backpackCounts.Length && backpackCounts[i] != null)
                {
                    backpackCounts[i].text = has && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }
        }

        private void RefreshStorageTabs(InventoryManager inv, PlayerSaveData save, int unlockedTabs)
        {
            if (storageCapacityText != null)
            {
                storageCapacityText.text = $"BAÚL {_activeStorageTab + 1}/{InventoryManager.StorageTabCount} ({unlockedTabs} activas · {unlockedTabs * InventoryManager.StorageSlotsPerTab} ranuras)";
            }

            if (storageTabBackgrounds != null)
            {
                for (int t = 0; t < storageTabBackgrounds.Length; t++)
                {
                    bool unlocked = t < unlockedTabs;
                    bool isActive = t == _activeStorageTab;

                    if (storageTabBackgrounds[t] != null)
                    {
                        if (isActive && tabActiveSprite != null) storageTabBackgrounds[t].sprite = tabActiveSprite;
                        else if (!isActive && tabInactiveSprite != null) storageTabBackgrounds[t].sprite = tabInactiveSprite;

                        if (tabActiveSprite != null && tabInactiveSprite != null)
                        {
                            storageTabBackgrounds[t].color = unlocked ? (isActive ? ActiveTabTint : InactiveTabTint) : LockedTabTint;
                        }
                        else
                        {
                            storageTabBackgrounds[t].color = isActive
                                ? new Color(0.08f, 0.64f, 0.16f, 1f)
                                : (unlocked ? new Color(0.80f, 0.42f, 0.10f, 1f) : new Color(0.40f, 0.25f, 0.14f, 0.90f));
                        }
                    }

                    if (storageTabLockIcons != null && t < storageTabLockIcons.Length && storageTabLockIcons[t] != null)
                    {
                        storageTabLockIcons[t].enabled = !unlocked;
                    }
                }
            }

            int goldCost = 0;
            int gemCost = 0;
            bool canExpand = inv != null && inv.GetNextStorageTabUnlockCost(out goldCost, out gemCost);
            if (unlockTabBar != null) unlockTabBar.SetActive(canExpand);
            if (canExpand)
            {
                if (unlockTabGoldLabel != null) unlockTabGoldLabel.text = $"+Pestaña | {goldCost}g";
                if (unlockTabGemsLabel != null) unlockTabGemsLabel.text = $"+Pestaña | {gemCost}";
                if (unlockTabGoldButton != null && save != null) unlockTabGoldButton.interactable = save.gold >= goldCost;
                if (unlockTabGemsButton != null && save != null) unlockTabGemsButton.interactable = save.gems >= gemCost;
            }
        }

        private void RefreshStorageSlots(InventoryManager inv)
        {
            int len = storageButtons != null ? storageButtons.Length : 0;
            for (int i = 0; i < len; i++)
            {
                int globalIdx = ToGlobalStorageIndex(i);
                bool unlocked = inv == null || inv.IsStorageSlotUnlocked(globalIdx);
                InventorySlot slot = (inv != null && unlocked) ? inv.GetSlot(InventoryContainerType.StorageVault, globalIdx) : default;
                bool has = unlocked && !slot.IsEmpty;

                if (storageIcons != null && i < storageIcons.Length && storageIcons[i] != null)
                {
                    storageIcons[i].enabled = has && slot.item.icon != null;
                    storageIcons[i].sprite = has ? slot.item.icon : null;
                    storageIcons[i].preserveAspect = true;
                }
                if (storageBorders != null && i < storageBorders.Length && storageBorders[i] != null)
                {
                    storageBorders[i].color = has
                        ? Color.Lerp(ParchmentEmpty, UIStylePalette.GetRarityColor(slot.item.rarity), 0.22f)
                        : ParchmentEmpty;
                }
                if (storageCounts != null && i < storageCounts.Length && storageCounts[i] != null)
                {
                    storageCounts[i].text = has && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }
        }
    }
}
