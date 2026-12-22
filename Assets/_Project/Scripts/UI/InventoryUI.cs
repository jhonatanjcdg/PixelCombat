using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// v0.7.2 Clean single fixed 25-slot (5x5) Backpack + 7-slot Equipment UI with warm wood & parchment styling.
    /// Zero backpack expansion tabs (moved to StorageUI) and zero "A FILA 1" button (pure Drag & Drop!).
    /// </summary>
    public sealed class InventoryUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private Button closeButton;

        [Header("Backpack (Fixed 25 = 5x5; Row 1 = Hotbar 1-5)")]
        [SerializeField] private Button[] backpackButtons;
        [SerializeField] private Image[] backpackIcons;
        [SerializeField] private Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;
        [SerializeField] private TextMeshProUGUI[] hotbarIndexBadges;
        [SerializeField] private TextMeshProUGUI bagHeaderText;

        [Header("Equipment (7; Slot 0 = Unlockable Secondary Weapon)")]
        [SerializeField] private Button[] equipButtons;
        [SerializeField] private Image[] equipIcons;
        [SerializeField] private Image[] equipBorders;
        [SerializeField] private TextMeshProUGUI[] equipLabels;
        [SerializeField] private Image[] equipCardStarIcons;
        [SerializeField] private Sprite[] equipEmptySilhouettes;
        [SerializeField] private Image secondaryWeaponLockIcon;

        [Header("Details & Actions (Zero 'A FILA 1' Button)")]
        [SerializeField] private Image selectedItemIcon;
        [SerializeField] private Image selectedItemBorder;
        [SerializeField] private TextMeshProUGUI selectedItemText;
        [SerializeField] private TextMeshProUGUI totalStatsText;
        [SerializeField] private Button actionEquipOrUseButton;
        [SerializeField] private TextMeshProUGUI actionEquipOrUseLabel;
        [SerializeField] private Button splitStackButton;
        [SerializeField] private Button dropItemButton;

        [Header("Trash / Quick-Sell (50% Gold)")]
        [SerializeField] private Button trashSellButton;
        [SerializeField] private TextMeshProUGUI trashSellLabel;
        [SerializeField] private TextMeshProUGUI feedbackBannerText;

        [Header("Currency Strip (Icons + Numbers)")]
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI tokenCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        [Header("Active Pet Summary & Quick Switcher")]
        [SerializeField] private Button activePetButton;
        [SerializeField] private Image activePetIcon;
        [SerializeField] private Image activePetEvoStarIcon;
        [SerializeField] private TextMeshProUGUI activePetSummaryText;
        [SerializeField] private PetQuickSwitcherUI petQuickSwitcher;

        private int _selectedBackpackIndex = -1;
        private int _pendingConfirmSlot = -1;
        private EquipmentSlot? _selectedEquipmentSlot;
        private string _statusMessage = string.Empty;
        private float _statusTimer;
        private InventoryManager _overrideInventory;
        private EquipmentManager _overrideEquipment;

        public Button ActionEquipOrUseButton => actionEquipOrUseButton;
        public TextMeshProUGUI ActionEquipOrUseLabel => actionEquipOrUseLabel;
        public Sprite[] GetEquipSilhouettes() => equipEmptySilhouettes;

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;
        private EquipmentManager ResolveEquipment() => _overrideEquipment != null ? _overrideEquipment : EquipmentManager.Instance;

        private static readonly Color HotbarRowEmptyBorder = new(1f, 0.97f, 0.84f, 1f);
        private static readonly Color ParchmentEmptyBorder = Color.white;
        private static readonly Color ParchmentSelectedTint = new(1f, 0.94f, 0.56f, 1f);
        private static readonly Color LockedEquipBorder = new(0.66f, 0.52f, 0.40f, 0.95f);
        private static readonly Color ParchmentSilhouetteTint = new(0.44f, 0.28f, 0.14f, 0.52f);

        private void Awake()
        {
            ApplyMobileResponsiveLayout();
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() =>
                {
                    if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
                    else gameObject.SetActive(false);
                });
            }
            if (actionEquipOrUseButton != null) actionEquipOrUseButton.onClick.AddListener(HandlePrimaryAction);
            if (splitStackButton != null) splitStackButton.onClick.AddListener(HandleSplitStackClicked);
            if (dropItemButton != null) dropItemButton.onClick.AddListener(HandleDropItemClicked);
            if (trashSellButton != null) trashSellButton.onClick.AddListener(HandleTrashSellClicked);
            if (activePetButton != null) activePetButton.onClick.AddListener(HandleActivePetClicked);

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
                                SelectBackpackSlot(idx);
                            }
                        });
                    }
                }
            }

            if (equipButtons != null)
            {
                for (int i = 0; i < equipButtons.Length; i++)
                {
                    int idx = i;
                    if (equipButtons[i] != null)
                    {
                        equipButtons[i].onClick.AddListener(() =>
                        {
                            if (!InventoryDragController.ShouldSuppressClick)
                            {
                                HandleEquipSlotClicked((EquipmentSlot)idx);
                            }
                        });
                    }
                }
            }
        }

        private void ApplyMobileResponsiveLayout()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.sizeDelta = new Vector2(880f, 580f);
            }
            UIStyleToolkit.ApplyUniformModalTheme(this);

            // Reserve separate rows below the equipment grid for stats and the pet card.
            var eqCol = transform.Find("EquipmentColumn") as RectTransform;
            if (eqCol != null)
            {
                eqCol.anchorMin = new Vector2(0f, 1f);
                eqCol.anchorMax = new Vector2(0f, 1f);
                eqCol.pivot = new Vector2(0f, 1f);
                eqCol.anchoredPosition = new Vector2(16f, -50f);
                eqCol.sizeDelta = new Vector2(240f, 416f);
                var eqImg = eqCol.GetComponent<Image>();
                if (eqImg != null) eqImg.color = UIStyleToolkit.WoodCardBg;
                var eqHdr = eqCol.Find("EquipHeader")?.GetComponent<TextMeshProUGUI>();
                if (eqHdr != null)
                {
                    eqHdr.text = "EQUIPO";
                    eqHdr.alignment = TextAlignmentOptions.Center;
                    eqHdr.textWrappingMode = TextWrappingModes.NoWrap;
                    var hdrRt = eqHdr.GetComponent<RectTransform>();
                    if (hdrRt != null)
                    {
                        hdrRt.anchorMin = new Vector2(0f, 1f);
                        hdrRt.anchorMax = new Vector2(1f, 1f);
                        hdrRt.pivot = new Vector2(0.5f, 1f);
                        hdrRt.anchoredPosition = new Vector2(0f, -6f);
                        hdrRt.sizeDelta = new Vector2(-16f, 28f);
                    }
                }
            }

            if (equipButtons != null)
            {
                const float eqSlot = 66f;
                const float eqGap = 6f;
                float eqStartX = (240f - (3f * eqSlot + 2f * eqGap)) * 0.5f;
                for (int i = 0; i < equipButtons.Length; i++)
                {
                    if (equipButtons[i] == null) continue;
                    var img = equipButtons[i].GetComponent<Image>();
                    if (img != null) img.color = UIStyleToolkit.ParchmentSlotBg;
                    var rt = equipButtons[i].GetComponent<RectTransform>();
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(0f, 1f);
                        rt.anchorMax = new Vector2(0f, 1f);
                        rt.pivot = new Vector2(0f, 1f);
                        int col = i % 3;
                        int row = i / 3;
                        rt.sizeDelta = new Vector2(eqSlot, eqSlot);
                        rt.anchoredPosition = new Vector2(eqStartX + col * (eqSlot + eqGap), -40f - row * (eqSlot + eqGap));
                    }
                }
            }

            // Fill the backpack's content area with five columns and five rows.
            var bpCol = transform.Find("BackpackColumn") as RectTransform;
            if (bpCol != null)
            {
                bpCol.anchorMin = new Vector2(0f, 1f);
                bpCol.anchorMax = new Vector2(0f, 1f);
                bpCol.pivot = new Vector2(0f, 1f);
                bpCol.anchoredPosition = new Vector2(268f, -50f);
                bpCol.sizeDelta = new Vector2(596f, 416f);
            }

            if (backpackButtons != null && backpackButtons.Length > 0 && backpackButtons[0] != null)
            {
                var gridRt = backpackButtons[0].transform.parent as RectTransform;
                var grid = gridRt != null ? gridRt.GetComponent<GridLayoutGroup>() : null;
                const int columns = 5;
                const int rows = 5;
                const int gap = 7;
                var padding = new RectOffset(12, 12, 36, 12);
                Vector2 area = gridRt != null ? gridRt.rect.size : new Vector2(596f, 416f);
                Vector2 cell = new Vector2(
                    (area.x - padding.horizontal - (columns - 1) * gap) / columns,
                    (area.y - padding.vertical - (rows - 1) * gap) / rows);
                if (grid != null)
                {
                    grid.padding = padding;
                    grid.cellSize = cell;
                    grid.spacing = new Vector2(gap, gap);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = columns;
                    grid.childAlignment = TextAnchor.UpperLeft;
                }

                for (int i = 0; i < backpackButtons.Length; i++)
                {
                    if (backpackButtons[i] == null) continue;
                    var img = backpackButtons[i].GetComponent<Image>();
                    if (img != null) img.color = UIStyleToolkit.ParchmentSlotBg;
                    if (grid == null)
                    {
                        var rt = backpackButtons[i].GetComponent<RectTransform>();
                        if (rt != null)
                        {
                            int c = i % columns;
                            int r = i / columns;
                            rt.anchorMin = new Vector2(0f, 1f);
                            rt.anchorMax = rt.anchorMin;
                            rt.pivot = rt.anchorMin;
                            rt.sizeDelta = cell;
                            rt.anchoredPosition = new Vector2(padding.left + c * (cell.x + gap),
                                -padding.top - r * (cell.y + gap));
                        }
                    }
                }
            }

            // Compact Bottom Detail Bar
            var detailBar = transform.Find("DetailBar") as RectTransform;
            if (detailBar != null)
            {
                detailBar.anchorMin = new Vector2(0.5f, 0f);
                detailBar.anchorMax = new Vector2(0.5f, 0f);
                detailBar.pivot = new Vector2(0.5f, 0f);
                detailBar.anchoredPosition = new Vector2(0f, 12f);
                detailBar.sizeDelta = new Vector2(848f, 100f);
                var dbImg = detailBar.GetComponent<Image>();
                if (dbImg != null) dbImg.color = UIStyleToolkit.WoodCardBg;
            }

            if (trashSellButton != null)
            {
                var rt = trashSellButton.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.sizeDelta = new Vector2(100f, 74f);
                    if (rt.Find("TrashIcon") is RectTransform icon)
                    {
                        icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0f);
                        icon.anchoredPosition = new Vector2(0f, 8f);
                        icon.sizeDelta = new Vector2(32f, 32f);
                    }
                }
            }

            if (closeButton != null)
            {
                var rt = closeButton.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(50f, 42f);
            }

            var statsBox = totalStatsText != null ? totalStatsText.rectTransform.parent as RectTransform : null;
            if (statsBox != null && statsBox.parent == eqCol)
            {
                statsBox.anchoredPosition = new Vector2(0f, -258f);
                statsBox.sizeDelta = new Vector2(218f, 65f);
                FitInventoryText(totalStatsText, new Vector2(7f, 4f), 15f, 18f);
            }

            if (activePetButton != null && activePetButton.transform is RectTransform petBox && petBox.parent == eqCol)
            {
                petBox.anchoredPosition = new Vector2(0f, -328f);
                petBox.sizeDelta = new Vector2(218f, 78f);
                if (activePetIcon != null)
                {
                    activePetIcon.rectTransform.anchoredPosition = new Vector2(6f, 0f);
                    activePetIcon.rectTransform.sizeDelta = new Vector2(42f, 42f);
                }
                FitInventoryText(activePetSummaryText, new Vector2(53f, 5f), 14f, 18f);
            }

            if (selectedItemText != null)
            {
                selectedItemText.rectTransform.sizeDelta = new Vector2(350f, 62f);
                SetInventoryTextSize(selectedItemText, 16f, 21f);
            }
            if (feedbackBannerText != null)
            {
                feedbackBannerText.rectTransform.sizeDelta = new Vector2(350f, 22f);
                SetInventoryTextSize(feedbackBannerText, 15f, 18f);
            }
            if (trashSellLabel != null)
            {
                var label = trashSellLabel.rectTransform;
                label.anchorMin = new Vector2(0f, 1f);
                label.anchorMax = Vector2.one;
                label.pivot = new Vector2(0.5f, 1f);
                label.anchoredPosition = new Vector2(0f, -4f);
                label.sizeDelta = new Vector2(-8f, 22f);
                trashSellLabel.alignment = TextAlignmentOptions.Center;
                SetInventoryTextSize(trashSellLabel, 14f, 17f);
            }

            UIStyleToolkit.NormalizeTypography(transform);
        }

        private static void FitInventoryText(TextMeshProUGUI text, Vector2 inset, float min, float max)
        {
            if (text == null) return;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = inset;
            rect.offsetMax = new Vector2(-7f, -inset.y);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            SetInventoryTextSize(text, min, max);
        }

        private static void SetInventoryTextSize(TextMeshProUGUI text, float min, float max)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<EquipmentChangedEvent>(OnEquipmentChanged);
            EventBus.Subscribe<PlayerVitalsChangedEvent>(OnVitalsChanged);
            EventBus.Subscribe<ActivePetChangedEvent>(OnActivePetChanged);
            EventBus.Subscribe<HatcheryUpdatedEvent>(OnHatcheryChanged);
            RefreshAll();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(OnEquipmentChanged);
            EventBus.Unsubscribe<PlayerVitalsChangedEvent>(OnVitalsChanged);
            EventBus.Unsubscribe<ActivePetChangedEvent>(OnActivePetChanged);
            EventBus.Unsubscribe<HatcheryUpdatedEvent>(OnHatcheryChanged);
            InventoryDragController.Instance?.EndDrag();
        }

        private void Update()
        {
            if (_statusTimer > 0f)
            {
                _statusTimer -= Time.unscaledDeltaTime;
                if (_statusTimer <= 0f)
                {
                    _statusMessage = string.Empty;
                    if (feedbackBannerText != null) feedbackBannerText.text = string.Empty;
                }
            }
        }

        public void InitializeForTests(
            Image[] eqCardStars,
            TextMeshProUGUI[] eqLabels,
            Image[] eqIcons,
            Image[] eqBorders,
            Button[] eqBtns,
            InventoryManager invOverride = null,
            EquipmentManager eqOverride = null,
            Button primaryActionBtn = null,
            TextMeshProUGUI primaryActionLbl = null)
        {
            equipCardStarIcons = eqCardStars;
            equipLabels = eqLabels;
            equipIcons = eqIcons;
            equipBorders = eqBorders;
            equipButtons = eqBtns;
            _overrideInventory = invOverride;
            _overrideEquipment = eqOverride;
            if (primaryActionBtn != null) actionEquipOrUseButton = primaryActionBtn;
            if (primaryActionLbl != null) actionEquipOrUseLabel = primaryActionLbl;
        }

        public void ShowStatusMessage(string msg)
        {
            _statusMessage = msg ?? string.Empty;
            _statusTimer = 3.2f;
            if (feedbackBannerText != null)
            {
                feedbackBannerText.text = _statusMessage;
            }
        }

        public void RefreshAll()
        {
            RefreshBackpack();
            RefreshEquipment();
            RefreshTotalStats();
            RefreshCurrencyStrip();
            RefreshActivePetSummary();
            RefreshSelectionPanel();
        }

        public bool DropSlotToWorld(int backpackIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null || backpackIndex < 0) return false;

            InventorySlot preview = inv.GetSlot(InventoryContainerType.Backpack, backpackIndex);
            if (!preview.IsEmpty && inv.IsItemLocked(preview.item.itemId))
            {
                ShowStatusMessage($"Objeto bloqueado: {preview.item.displayName}. Desbloquéalo primero.");
                return false;
            }
            if (!preview.IsEmpty && InventoryManager.RequiresDestructionConfirmation(preview.item) && _pendingConfirmSlot != backpackIndex)
            {
                _pendingConfirmSlot = backpackIndex;
                UIAccessibilitySettings.TriggerHaptic();
                ShowStatusMessage($"¿Tirar {preview.item.displayName}? Toca de nuevo para confirmar.");
                return false;
            }
            _pendingConfirmSlot = -1;

            Vector3 dropPos = Vector3.zero;
            int facing = 1;
            if (playerStats != null)
            {
                dropPos = playerStats.transform.position + new Vector3(0f, 0.65f, 0f);
                if (playerStats.TryGetComponent(out PlayerController pc)) facing = pc.FacingDirection;
            }
            else
            {
                GameObject pGo = GameObject.FindWithTag("Player");
                if (pGo != null)
                {
                    dropPos = pGo.transform.position + new Vector3(0f, 0.65f, 0f);
                    if (pGo.TryGetComponent(out PlayerController pc)) facing = pc.FacingDirection;
                }
            }

            if (!inv.TryDropSlotToWorld(InventoryContainerType.Backpack, backpackIndex, dropPos, facing, out ItemDataSO dropped, out int qty))
            {
                return false;
            }

            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.7f);
            ShowStatusMessage($"Tirado al suelo: {qty}x {dropped.displayName}");
            RefreshAll();
            return true;
        }

        public bool QuickSellSlot(DragSlotKind kind, int slotIndex)
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return false;

            InventoryContainerType container = kind == DragSlotKind.StorageVault
                ? InventoryContainerType.StorageVault
                : InventoryContainerType.Backpack;

            InventorySlot preview = inv.GetSlot(container, slotIndex);
            if (!preview.IsEmpty && inv.IsItemLocked(preview.item.itemId))
            {
                ShowStatusMessage($"Objeto bloqueado: {preview.item.displayName}. Desbloquéalo primero.");
                return false;
            }
            if (!preview.IsEmpty && InventoryManager.RequiresDestructionConfirmation(preview.item) && _pendingConfirmSlot != slotIndex)
            {
                _pendingConfirmSlot = slotIndex;
                UIAccessibilitySettings.TriggerHaptic();
                ShowStatusMessage($"¿Vender {preview.item.displayName}? Toca de nuevo para confirmar.");
                return false;
            }
            _pendingConfirmSlot = -1;

            if (!inv.TryTrashOrQuickSellSlot(container, slotIndex, save, out int goldEarned, out ItemDataSO soldItem, out int qty))
            {
                return false;
            }

            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.95f);
            string msg = goldEarned > 0
                ? $"Vendido {qty}x {soldItem.displayName} (+{goldEarned} Oro)"
                : $"Descartado {qty}x {soldItem.displayName}";
            ShowStatusMessage(msg);
            RefreshAll();
            return true;
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshAll();
        private void OnEquipmentChanged(EquipmentChangedEvent evt) => RefreshAll();
        private void OnVitalsChanged(PlayerVitalsChangedEvent evt) => RefreshTotalStats();
        private void OnActivePetChanged(ActivePetChangedEvent evt) => RefreshActivePetSummary();
        private void OnHatcheryChanged(HatcheryUpdatedEvent evt) => RefreshActivePetSummary();

        private void RefreshCurrencyStrip()
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (goldCountText != null) goldCountText.text = (save != null ? save.gold : 0).ToString();
            if (tokenCountText != null) tokenCountText.text = (save != null ? save.survivalTokens : 0).ToString();
            if (gemCountText != null) gemCountText.text = (save != null ? save.gems : 0).ToString();
        }

        private void RefreshBackpack()
        {
            InventoryManager inv = ResolveInventory();
            if (bagHeaderText != null)
            {
                bagHeaderText.text = "MOCHILA";
                bagHeaderText.textWrappingMode = TextWrappingModes.NoWrap;
            }

            int count = backpackButtons != null ? backpackButtons.Length : 0;
            for (int i = 0; i < count; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, i) : default;
                bool hasItem = !slot.IsEmpty;
                bool isHotbarRow = i < InventoryManager.HotbarSize;

                if (backpackIcons != null && i < backpackIcons.Length && backpackIcons[i] != null)
                {
                    backpackIcons[i].enabled = hasItem && slot.item.icon != null;
                    backpackIcons[i].sprite = hasItem ? slot.item.icon : null;
                    backpackIcons[i].preserveAspect = true;
                }

                if (backpackBorders != null && i < backpackBorders.Length && backpackBorders[i] != null)
                {
                    if (i == _selectedBackpackIndex && hasItem)
                    {
                        backpackBorders[i].color = ParchmentSelectedTint;
                    }
                    else if (hasItem)
                    {
                        Color rarityColor = UIStylePalette.GetRarityColor(slot.item.rarity);
                        Color baseWarm = isHotbarRow ? HotbarRowEmptyBorder : ParchmentEmptyBorder;
                        backpackBorders[i].color = Color.Lerp(baseWarm, rarityColor, 0.22f);
                    }
                    else
                    {
                        backpackBorders[i].color = isHotbarRow ? HotbarRowEmptyBorder : ParchmentEmptyBorder;
                    }
                }

                if (backpackCounts != null && i < backpackCounts.Length && backpackCounts[i] != null)
                {
                    backpackCounts[i].text = hasItem && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }

                if (hotbarIndexBadges != null && i < hotbarIndexBadges.Length && hotbarIndexBadges[i] != null)
                {
                    hotbarIndexBadges[i].text = isHotbarRow ? (i + 1).ToString() : string.Empty;
                }
            }
        }

        private void RefreshEquipment()
        {
            EquipmentManager eq = ResolveEquipment();
            int count = equipButtons != null ? equipButtons.Length : 0;
            bool secondaryLocked = eq != null && eq.IsSecondaryWeaponLocked;

            if (secondaryWeaponLockIcon != null)
            {
                secondaryWeaponLockIcon.enabled = secondaryLocked;
                secondaryWeaponLockIcon.preserveAspect = true;
            }

            for (int i = 0; i < count; i++)
            {
                bool isLockedWeaponSlot = i == (int)EquipmentSlot.Weapon && secondaryLocked;
                ItemDataSO item = (!isLockedWeaponSlot && eq != null) ? eq.GetEquipped((EquipmentSlot)i) : null;
                bool hasItem = item != null;

                if (equipIcons != null && i < equipIcons.Length && equipIcons[i] != null)
                {
                    if (hasItem && item.icon != null)
                    {
                        equipIcons[i].enabled = true;
                        equipIcons[i].sprite = item.icon;
                        equipIcons[i].color = Color.white;
                        equipIcons[i].preserveAspect = true;
                    }
                    else
                    {
                        Sprite sil = equipEmptySilhouettes != null && i < equipEmptySilhouettes.Length
                            ? equipEmptySilhouettes[i]
                            : null;
                        equipIcons[i].enabled = sil != null;
                        equipIcons[i].sprite = sil;
                        equipIcons[i].color = isLockedWeaponSlot ? new Color(0.35f, 0.22f, 0.12f, 0.35f) : ParchmentSilhouetteTint;
                        equipIcons[i].preserveAspect = true;
                    }
                }

                if (equipBorders != null && i < equipBorders.Length && equipBorders[i] != null)
                {
                    equipBorders[i].color = isLockedWeaponSlot
                        ? LockedEquipBorder
                        : _selectedEquipmentSlot == (EquipmentSlot)i
                            ? ParchmentSelectedTint
                            : (hasItem ? Color.Lerp(ParchmentEmptyBorder, UIStylePalette.GetRarityColor(item.rarity), 0.22f) : ParchmentEmptyBorder);
                }

                int cardsCount = hasItem && eq != null ? eq.GetSocketedCards((EquipmentSlot)i).Count : 0;

                if (equipCardStarIcons != null && i < equipCardStarIcons.Length && equipCardStarIcons[i] != null)
                {
                    equipCardStarIcons[i].enabled = cardsCount > 0;
                    equipCardStarIcons[i].preserveAspect = true;
                }

                if (equipLabels != null && i < equipLabels.Length && equipLabels[i] != null)
                {
                    equipLabels[i].text = cardsCount > 0 ? cardsCount.ToString() : string.Empty;
                }
            }
        }

        private void RefreshActivePetSummary()
        {
            if (activePetSummaryText == null && activePetIcon == null) return;

            PetHatchery h = PetHatchery.Instance;
            PetDataSO data = h != null ? h.GetActivePetData() : null;
            OwnedPetState st = h != null ? h.GetActivePetState() : null;
            int ownedCount = h != null ? h.OwnedPets.Count : 0;

            if (data != null && st != null)
            {
                bool evolved = data.IsEvolved(st.Level);
                if (activePetIcon != null)
                {
                    Sprite sp = data.GetSpriteForLevel(st.Level);
                    activePetIcon.enabled = sp != null;
                    activePetIcon.sprite = sp;
                    activePetIcon.preserveAspect = true;
                }
                if (activePetEvoStarIcon != null)
                {
                    activePetEvoStarIcon.enabled = evolved;
                    activePetEvoStarIcon.preserveAspect = true;
                }
                if (activePetSummaryText != null)
                {
                    string evoTag = evolved ? " [EVO]" : string.Empty;
                    string switchHint = ownedCount > 1 ? " <color=#FFD84D>›</color>" : string.Empty;
                    activePetSummaryText.text =
                        $"<b>{data.GetNameForLevel(st.Level)}{evoTag}</b>{switchHint}\n" +
                        $"Nv. {st.Level} · {st.XP}/{st.XpToNextLevel} XP\n" +
                        $"<color=#9BE7FF>ATK {data.GetAttackForLevel(st.Level, st.Affinity)} · {data.GetPassiveSummaryForLevel(st.Level, st.Affinity)}</color>";
                }
            }
            else
            {
                if (activePetIcon != null) activePetIcon.enabled = false;
                if (activePetEvoStarIcon != null) activePetEvoStarIcon.enabled = false;
                if (activePetSummaryText != null)
                {
                    activePetSummaryText.text = ownedCount > 0
                        ? "Sin mascota activa — Toca aquí para elegir una."
                        : "Sin mascota activa (Incuba un huevo en el Pueblo).";
                }
            }
        }

        private void RefreshTotalStats()
        {
            if (totalStatsText == null) return;

            int hp = playerStats != null ? playerStats.MaxHP : 120;
            int def = playerStats != null ? playerStats.Defense : 5;
            int atk = playerStats != null ? playerStats.Attack : 10;
            int mp = playerStats != null ? playerStats.MaxMP : 40;
            float spd = playerCombat != null ? playerCombat.EffectiveAttackSpeed : 2.2f;
            float kb = playerCombat != null ? playerCombat.EffectiveKnockback : 4.5f;

            int boostTier = DamageCalculator.GetDefenseBoostTier(def);
            string defense = boostTier == 2
                ? $"<color=#FFD84D><nobr>DEF {def} II</nobr></color>"
                : boostTier == 1
                    ? $"<color=#7EF0A8><nobr>DEF {def} I</nobr></color>"
                    : $"<nobr>DEF {def}</nobr>";

            totalStatsText.text = $"HP {hp} · MP {mp}\nATK {atk} · {defense}\nSPD {spd:F1} · KB {kb:F1}";
        }

        public void SelectBackpackSlot(int index)
        {
            _selectedEquipmentSlot = null;
            _selectedBackpackIndex = index;
            _pendingConfirmSlot = -1;
            InventoryManager inv = ResolveInventory();
            if (inv != null && index >= 0)
            {
                InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, index);
                if (!slot.IsEmpty) inv.ClearNewItemFlag(slot.item.itemId);
            }
            RefreshBackpack();
            RefreshEquipment();
            RefreshSelectionPanel();
        }

        private void RefreshSelectionPanel()
        {
            InventoryManager inv = ResolveInventory();
            EquipmentManager eq = ResolveEquipment();
            if (_selectedEquipmentSlot is EquipmentSlot selectedSlot)
            {
                RefreshEquippedItemDetails(selectedSlot, eq, inv != null);
                return;
            }
            InventorySlot slot = (inv != null && _selectedBackpackIndex >= 0)
                ? inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex)
                : default;

            if (slot.IsEmpty)
            {
                if (selectedItemIcon != null) { selectedItemIcon.enabled = false; selectedItemIcon.sprite = null; }
                if (selectedItemBorder != null) selectedItemBorder.color = ParchmentEmptyBorder;
                if (selectedItemText != null) selectedItemText.text = "<b>Selecciona un objeto</b>\nArrastra para moverlo.";
                if (actionEquipOrUseButton != null) actionEquipOrUseButton.gameObject.SetActive(false);
                if (splitStackButton != null) splitStackButton.interactable = false;
                if (dropItemButton != null) dropItemButton.interactable = false;
                if (trashSellButton != null) trashSellButton.interactable = false;
                if (trashSellLabel != null)
                {
                    trashSellLabel.text = "VENDER";
                    trashSellLabel.textWrappingMode = TextWrappingModes.NoWrap;
                }
                return;
            }

            if (selectedItemIcon != null)
            {
                selectedItemIcon.enabled = slot.item.icon != null;
                selectedItemIcon.sprite = slot.item.icon;
                selectedItemIcon.preserveAspect = true;
            }
            if (selectedItemBorder != null)
            {
                selectedItemBorder.color = Color.Lerp(ParchmentEmptyBorder, UIStylePalette.GetRarityColor(slot.item.rarity), 0.24f);
            }

            if (selectedItemText != null)
            {
                string hex = UIStylePalette.GetRarityHex(slot.item.rarity);
                string sym = UIAccessibilitySettings.ColorblindSymbolsEnabled ? $"{UIStylePalette.GetRaritySymbol(slot.item.rarity)} " : string.Empty;
                string tierStr = slot.item.toolTier > 0 ? $" · Nivel {slot.item.toolTier}" : string.Empty;
                string mpStr = slot.item.manaCost > 0 ? $" · {slot.item.manaCost} MP" : string.Empty;
                string deltaPreview = slot.item.IsEquippable
                    ? $"\n<color=#8FF2A6>{FormatStatDeltaPreview(slot.item, eq)}</color>"
                    : string.Empty;
                selectedItemText.text = $"<b><color=#{hex}>{sym}{slot.item.displayName}</color></b> (x{slot.quantity}) · {UIStylePalette.GetRarityName(slot.item.rarity)}{tierStr}{mpStr}{deltaPreview}\n<size=13.5>{slot.item.description}</size>";
            }

            // v0.7.2: Show direct action button ONLY for true Equip/Use/Insert/Activate actions — ZERO "A FILA 1" button!
            bool weaponLocked = slot.item.category == ItemCategory.Weapon && eq != null && eq.IsSecondaryWeaponLocked;
            bool hasDirectAction = (slot.item.IsEquippable && !weaponLocked) ||
                                   slot.item.category == ItemCategory.Consumable ||
                                   slot.item.category == ItemCategory.Card ||
                                   slot.item.category == ItemCategory.Book;

            if (actionEquipOrUseButton != null)
            {
                actionEquipOrUseButton.gameObject.SetActive(hasDirectAction);
                actionEquipOrUseButton.interactable = hasDirectAction;
            }
            if (actionEquipOrUseLabel != null && hasDirectAction)
            {
                if (slot.item.category == ItemCategory.Weapon)
                    actionEquipOrUseLabel.text = "EQ. SECUND.";
                else if (slot.item.IsEquippable)
                    actionEquipOrUseLabel.text = "EQUIPAR";
                else if (slot.item.category == ItemCategory.Consumable)
                    actionEquipOrUseLabel.text = "USAR";
                else if (slot.item.category == ItemCategory.Card)
                    actionEquipOrUseLabel.text = "INSERTAR";
                else if (slot.item.category == ItemCategory.Book)
                    actionEquipOrUseLabel.text = "ACTIVAR";
            }

            if (splitStackButton != null) splitStackButton.interactable = slot.quantity > 1;
            if (dropItemButton != null) dropItemButton.interactable = true;

            int quickGold = InventoryManager.CalculateQuickSellPayout(slot.item, slot.quantity);
            if (trashSellButton != null) trashSellButton.interactable = true;
            if (trashSellLabel != null)
            {
                trashSellLabel.text = "VENDER";
                trashSellLabel.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        private void RefreshEquippedItemDetails(EquipmentSlot slot, EquipmentManager equipment, bool canUnequip)
        {
            bool locked = slot == EquipmentSlot.Weapon && equipment != null && equipment.IsSecondaryWeaponLocked;
            ItemDataSO item = locked ? null : equipment?.GetEquipped(slot);
            if (selectedItemIcon != null)
            {
                selectedItemIcon.sprite = item != null ? item.icon : null;
                selectedItemIcon.enabled = selectedItemIcon.sprite != null;
                selectedItemIcon.preserveAspect = true;
            }
            if (selectedItemBorder != null)
                selectedItemBorder.color = item != null
                    ? Color.Lerp(ParchmentEmptyBorder, UIStylePalette.GetRarityColor(item.rarity), 0.24f)
                    : ParchmentEmptyBorder;

            if (selectedItemText != null)
            {
                if (locked)
                    selectedItemText.text = "<b>Arma secundaria bloqueada</b>\nVence al jefe de Profundidades Ígneas.";
                else if (item == null)
                    selectedItemText.text = $"<b>{GetSlotShortName(slot)}</b>\nRanura vacía.";
                else
                {
                    int attack = item.bonusATK;
                    int defense = item.bonusDEF;
                    foreach (var card in equipment.GetSocketedCards(slot))
                    {
                        if (card == null) continue;
                        attack += card.cardBonusATK;
                        defense += card.cardBonusDEF;
                    }

                    var stats = new System.Text.StringBuilder();
                    AppendDelta(stats, "ATK", attack);
                    AppendDelta(stats, "DEF", defense);
                    AppendDelta(stats, "HP", item.bonusHP);
                    AppendDelta(stats, "MP", item.bonusMP);
                    string attributes = stats.Length > 0 ? stats.ToString() : "Sin bonificaciones";
                    int mastery = equipment.GetEnhancementLevel(slot);
                    var enchant = equipment.GetEnchantment(slot);
                    if (mastery > 0 || enchant.Type != PixelFrontier.Crafting.EnchantmentType.None)
                    {
                        attributes += $"\nMaestría de Ranura +{mastery}";
                        if (enchant.Type != PixelFrontier.Crafting.EnchantmentType.None)
                            attributes += " · " + PixelFrontier.Crafting.BlacksmithSystem.GetEnchantmentLabel(enchant.Type, enchant.Value);
                        attributes += "\nAl desequipar pierdes las mejoras. Sustituye la pieza para conservarlas.";
                    }
                    string extra = item.category == ItemCategory.Weapon
                        ? $"\nVel. {item.attackSpeed:0.0} · Empuje {item.knockback:0.0}"
                        : item.toolTier > 0 ? $"\nNivel de herramienta {item.toolTier}" : string.Empty;
                    selectedItemText.text = $"<b><color=#{UIStylePalette.GetRarityHex(item.rarity)}>{item.displayName}</color></b> · Equipado\n"
                        + $"<color=#8FF2A6>{attributes}</color>{extra}";
                }
            }

            if (actionEquipOrUseButton != null)
            {
                bool showUnequip = item != null && canUnequip;
                actionEquipOrUseButton.gameObject.SetActive(showUnequip);
                actionEquipOrUseButton.interactable = showUnequip;
            }
            if (actionEquipOrUseLabel != null) actionEquipOrUseLabel.text = "DESEQUIPAR";
            if (splitStackButton != null) splitStackButton.interactable = false;
            if (dropItemButton != null) dropItemButton.interactable = false;
            if (trashSellButton != null) trashSellButton.interactable = false;
            if (trashSellLabel != null) trashSellLabel.text = "VENDER";
        }

        public static string FormatStatDeltaPreview(ItemDataSO candidate, EquipmentManager eq)
        {
            if (candidate == null || !candidate.IsEquippable) return string.Empty;

            ItemDataSO current = null;
            if (eq != null && eq.TryResolveSlotForItem(candidate, out EquipmentSlot slot))
            {
                current = eq.GetEquipped(slot);
            }

            int dAtk = candidate.bonusATK - (current != null ? current.bonusATK : 0);
            int dDef = candidate.bonusDEF - (current != null ? current.bonusDEF : 0);
            int dHp = candidate.bonusHP - (current != null ? current.bonusHP : 0);
            int dMp = candidate.bonusMP - (current != null ? current.bonusMP : 0);

            var sb = new System.Text.StringBuilder();
            AppendDelta(sb, "ATK", dAtk);
            AppendDelta(sb, "DEF", dDef);
            AppendDelta(sb, "HP", dHp);
            AppendDelta(sb, "MP", dMp);
            if (candidate.category == ItemCategory.Weapon)
            {
                float curSpd = current != null && current.attackSpeed > 0f ? current.attackSpeed : 0f;
                float dSpd = candidate.attackSpeed - curSpd;
                if (Mathf.Abs(dSpd) >= 0.05f)
                {
                    if (sb.Length > 0) sb.Append("  ");
                    string spdStr = dSpd.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
                    sb.Append(dSpd >= 0f ? $"+{spdStr} SPD" : $"{spdStr} SPD");
                }
            }

            return sb.Length > 0 ? $"Comparación: {sb}" : "Igual que equipado";
        }

        private static void AppendDelta(System.Text.StringBuilder sb, string label, int delta)
        {
            if (delta == 0) return;
            if (sb.Length > 0) sb.Append("  ");
            sb.Append(delta > 0 ? $"+{delta} {label}" : $"{delta} {label}");
        }

        private void HandlePrimaryAction()
        {
            InventoryManager inv = ResolveInventory();
            EquipmentManager eq = ResolveEquipment();
            if (_selectedEquipmentSlot is EquipmentSlot selectedSlot)
            {
                if (inv != null && eq != null && eq.GetEquipped(selectedSlot) != null)
                {
                    if (eq.UnequipToInventory(inv, selectedSlot))
                    {
                        AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                        RefreshAll();
                    }
                    else ShowStatusMessage("No se pudo desequipar. Revisa el espacio en la mochila.");
                }
                return;
            }
            if (inv == null || _selectedBackpackIndex < 0) return;

            InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex);
            if (slot.IsEmpty) return;

            if (slot.item.category == ItemCategory.Weapon && eq != null && eq.IsSecondaryWeaponLocked)
            {
                ShowStatusMessage("Arma Secundaria bloqueada: vence al jefe de Profundidades Ígneas.");
                return;
            }

            if (slot.item.IsEquippable && eq != null)
            {
                if (eq.EquipFromInventory(inv, InventoryContainerType.Backpack, _selectedBackpackIndex))
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                    RefreshAll();
                }
                return;
            }

            if (slot.item.category == ItemCategory.Card && eq != null)
            {
                if (eq.TrySocketCardAuto(inv, _selectedBackpackIndex, out EquipmentSlot socketedSlot))
                {
                    AudioManager.Instance?.PlaySFX(SfxId.ComboSuccess, 0.9f);
                    ShowStatusMessage($"Carta insertada en {GetSlotShortName(socketedSlot)}.");
                    RefreshAll();
                }
                else
                {
                    ShowStatusMessage("Equipa primero un Arma o Armadura (máx 2 cartas por ranura).");
                }
                return;
            }

            if (slot.item.category == ItemCategory.Book && !string.IsNullOrEmpty(slot.item.unlockedBookId))
            {
                inv.SetActiveCombinationBook(slot.item.unlockedBookId);
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                ShowStatusMessage($"Libro activo: {slot.item.displayName} (+50% éxito)");
                return;
            }

            if (slot.item.category == ItemCategory.Consumable && playerStats != null)
            {
                StatusEffectHandler statusHandler = playerStats.GetComponent<StatusEffectHandler>();
                int cured = statusHandler != null && slot.item.curesStatusMask != StatusEffectMask.None
                    ? statusHandler.CureEffects(slot.item.curesStatusMask)
                    : 0;
                bool healed = slot.item.healAmount > 0 && playerStats.CurrentHP < playerStats.MaxHP;
                int mpRestore = Mathf.RoundToInt(slot.item.restoreStaminaAmount);
                bool restoredMp = mpRestore > 0 && playerStats.CurrentMP < playerStats.MaxMP;

                if (healed || restoredMp || cured > 0)
                {
                    if (healed) playerStats.Heal(slot.item.healAmount);
                    if (restoredMp) playerStats.RestoreMana(mpRestore);
                    inv.RemoveFromSlot(InventoryContainerType.Backpack, _selectedBackpackIndex, 1);
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                    RefreshAll();
                }
            }
        }

        private void HandleSplitStackClicked()
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null || _selectedBackpackIndex < 0) return;

            if (inv.TrySplitSlotHalf(InventoryContainerType.Backpack, _selectedBackpackIndex, out int targetIdx))
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                ShowStatusMessage($"Pila dividida en ranura #{targetIdx + 1}.");
                RefreshAll();
            }
            else
            {
                ShowStatusMessage("Necesitas al menos 2 unidades y una ranura libre para dividir.");
            }
        }

        private void HandleDropItemClicked()
        {
            if (_selectedBackpackIndex < 0) return;
            DropSlotToWorld(_selectedBackpackIndex);
        }

        private void HandleTrashSellClicked()
        {
            if (_selectedBackpackIndex < 0) return;
            QuickSellSlot(DragSlotKind.Backpack, _selectedBackpackIndex);
        }

        private void HandleActivePetClicked()
        {
            if (petQuickSwitcher != null)
            {
                petQuickSwitcher.Open();
            }
        }

        private void HandleEquipSlotClicked(EquipmentSlot slot)
        {
            _selectedEquipmentSlot = slot;
            _selectedBackpackIndex = -1;
            RefreshBackpack();
            RefreshEquipment();
            RefreshSelectionPanel();
        }

        private static string GetSlotShortName(EquipmentSlot slot)
        {
            return slot switch
            {
                EquipmentSlot.Weapon => "Arma Secundaria",
                EquipmentSlot.Shield => "Escudo",
                EquipmentSlot.Armor => "Armadura",
                EquipmentSlot.Helmet => "Casco",
                EquipmentSlot.Ring1 => "Anillo 1",
                EquipmentSlot.Ring2 => "Anillo 2",
                EquipmentSlot.Tool => "Herram.",
                _ => "Slot"
            };
        }
    }
}
