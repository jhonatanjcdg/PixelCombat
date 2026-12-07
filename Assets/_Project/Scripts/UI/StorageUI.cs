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

        [Header("Storage Vault (48 = 6x8; starts at 24 unlocked)")]
        [SerializeField] private Button[] storageButtons;
        [SerializeField] private Image[] storageIcons;
        [SerializeField] private Image[] storageBorders;
        [SerializeField] private Image[] storageLockIcons;
        [SerializeField] private TextMeshProUGUI[] storageCounts;

        [Header("Expandable Storage Controls (+6 slots)")]
        [SerializeField] private TextMeshProUGUI storageCapacityText;
        [SerializeField] private Button expandWithGoldButton;
        [SerializeField] private TextMeshProUGUI expandGoldCostText;
        [SerializeField] private Button expandWithGemsButton;
        [SerializeField] private TextMeshProUGUI expandGemsCostText;
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        private static readonly Color HotbarRowBorder = new(0.84f, 0.66f, 0.22f, 0.85f);
        private static readonly Color LockedSlotBorder = new(0.16f, 0.17f, 0.22f, 0.78f);

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (expandWithGoldButton != null) expandWithGoldButton.onClick.AddListener(HandleExpandWithGold);
            if (expandWithGemsButton != null) expandWithGemsButton.onClick.AddListener(HandleExpandWithGems);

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
                                if (InventoryManager.Instance != null &&
                                    InventoryManager.Instance.TransferToStorage(InventoryContainerType.Backpack, idx))
                                {
                                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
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
                        storageButtons[i].onClick.AddListener(() =>
                        {
                            if (InventoryDragController.ShouldSuppressClick) return;
                            InventoryManager inv = InventoryManager.Instance;
                            if (inv == null) return;

                            if (!inv.IsStorageSlotUnlocked(idx))
                            {
                                if (feedbackText != null)
                                {
                                    feedbackText.text = "Ranura bloqueada. Amplía +6 ranuras con Oro o Gemas abajo.";
                                }
                                return;
                            }

                            if (inv.TransferFromStorage(idx))
                            {
                                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
                            }
                        });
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

        private void HandleExpandWithGold()
        {
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            inv.TryExpandStorageWithGold(save, out string msg);
            if (feedbackText != null) feedbackText.text = msg;
            Refresh();
        }

        private void HandleExpandWithGems()
        {
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            inv.TryExpandStorageWithGems(save, out string msg);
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
                    storageLockIcons[i].preserveAspect = true;
                }
                if (storageBorders != null && i < storageBorders.Length && storageBorders[i] != null)
                {
                    if (!isUnlocked)
                    {
                        storageBorders[i].color = LockedSlotBorder;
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
                    storageCounts[i].text = has && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }
        }

        private void RefreshExpansionControls(InventoryManager inv, PlayerSaveData save)
        {
            int unlocked = inv != null ? inv.UnlockedStorageSlots : InventoryManager.InitialUnlockedStorageSlots;
            if (storageCapacityText != null)
            {
                storageCapacityText.text = $"BAÚL ({unlocked} / {InventoryManager.StorageSize} RANURAS)";
            }

            int goldCost = 0;
            int gemCost = 0;
            bool canExpand = inv != null && inv.GetNextStorageExpansionCost(out goldCost, out gemCost);

            if (expandWithGoldButton != null)
            {
                expandWithGoldButton.gameObject.SetActive(canExpand);
                expandWithGoldButton.interactable = canExpand && save != null && save.gold >= goldCost;
            }
            if (expandGoldCostText != null)
            {
                expandGoldCostText.text = canExpand ? $"+6  |  {goldCost}" : "MÁXIMO";
            }

            if (expandWithGemsButton != null)
            {
                expandWithGemsButton.gameObject.SetActive(canExpand);
                expandWithGemsButton.interactable = canExpand && save != null && save.gems >= gemCost;
            }
            if (expandGemsCostText != null)
            {
                expandGemsCostText.text = canExpand ? $"+6  |  {gemCost}" : "MÁXIMO";
            }
        }
    }
}
