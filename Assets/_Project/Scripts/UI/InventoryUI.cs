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
    public sealed class InventoryUI : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private PlayerCombat playerCombat;
        [SerializeField] private Button closeButton;

        [Header("Backpack (25 visible per tab; 6 tabs = 150 slots; Tab 1 Row 1 = Hotbar 1-5)")]
        [SerializeField] private Button[] backpackButtons;
        [SerializeField] private Image[] backpackIcons;
        [SerializeField] private Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;
        [SerializeField] private TextMeshProUGUI[] hotbarIndexBadges;

        [Header("6 Backpack Tabs (v0.7.1 PSG2 Wood & Parchment)")]
        [SerializeField] private Button[] backpackTabButtons;
        [SerializeField] private Image[] backpackTabBackgrounds;
        [SerializeField] private Image[] backpackTabLockIcons;
        [SerializeField] private Sprite tabActiveSprite;
        [SerializeField] private Sprite tabInactiveSprite;
        [SerializeField] private TextMeshProUGUI bagHeaderText;
        [SerializeField] private GameObject unlockTabBar;
        [SerializeField] private Button unlockTabGoldButton;
        [SerializeField] private TextMeshProUGUI unlockTabGoldLabel;
        [SerializeField] private Button unlockTabGemsButton;
        [SerializeField] private TextMeshProUGUI unlockTabGemsLabel;

        [Header("Equipment (7; Slot 0 = Unlockable Secondary Weapon)")]
        [SerializeField] private Button[] equipButtons;
        [SerializeField] private Image[] equipIcons;
        [SerializeField] private Image[] equipBorders;
        [SerializeField] private TextMeshProUGUI[] equipLabels;
        [SerializeField] private Image[] equipCardStarIcons;
        [SerializeField] private Sprite[] equipEmptySilhouettes;
        [SerializeField] private Image secondaryWeaponLockIcon;

        [Header("Details & Actions")]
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

        private int _activeBackpackTab;
        private int _selectedBackpackIndex = -1;
        private string _statusMessage = string.Empty;
        private float _statusTimer;
        private InventoryManager _overrideInventory;
        private EquipmentManager _overrideEquipment;

        public int ActiveBackpackTab => _activeBackpackTab;
        public int ToGlobalBackpackIndex(int localIndex) => (_activeBackpackTab * InventoryManager.BackpackSlotsPerTab) + localIndex;

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;
        private EquipmentManager ResolveEquipment() => _overrideEquipment != null ? _overrideEquipment : EquipmentManager.Instance;

        private static readonly Color HotbarRowEmptyBorder = new(1f, 0.97f, 0.84f, 1f);
        private static readonly Color ParchmentEmptyBorder = Color.white;
        private static readonly Color ParchmentSelectedTint = new(1f, 0.94f, 0.56f, 1f);
        private static readonly Color LockedEquipBorder = new(0.66f, 0.52f, 0.40f, 0.95f);
        private static readonly Color ParchmentSilhouetteTint = new(0.44f, 0.28f, 0.14f, 0.52f);
        private static readonly Color ActiveTabTint = Color.white;
        private static readonly Color InactiveTabTint = Color.white;
        private static readonly Color LockedTabTint = new(0.66f, 0.56f, 0.46f, 0.88f);

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (actionEquipOrUseButton != null) actionEquipOrUseButton.onClick.AddListener(HandlePrimaryAction);
            if (splitStackButton != null) splitStackButton.onClick.AddListener(HandleSplitStackClicked);
            if (dropItemButton != null) dropItemButton.onClick.AddListener(HandleDropItemClicked);
            if (trashSellButton != null) trashSellButton.onClick.AddListener(HandleTrashSellClicked);
            if (activePetButton != null) activePetButton.onClick.AddListener(HandleActivePetClicked);
            if (unlockTabGoldButton != null) unlockTabGoldButton.onClick.AddListener(HandleUnlockTabWithGold);
            if (unlockTabGemsButton != null) unlockTabGemsButton.onClick.AddListener(HandleUnlockTabWithGems);

            if (backpackTabButtons != null)
            {
                for (int i = 0; i < backpackTabButtons.Length; i++)
                {
                    int tabIdx = i;
                    if (backpackTabButtons[i] != null)
                    {
                        backpackTabButtons[i].onClick.AddListener(() => HandleBackpackTabClicked(tabIdx));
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
                                SelectBackpackSlot(ToGlobalBackpackIndex(idx));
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
            EquipmentManager eqOverride = null)
        {
            equipCardStarIcons = eqCardStars;
            equipLabels = eqLabels;
            equipIcons = eqIcons;
            equipBorders = eqBorders;
            equipButtons = eqBtns;
            _overrideInventory = invOverride;
            _overrideEquipment = eqOverride;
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

            if (_selectedBackpackIndex == backpackIndex) _selectedBackpackIndex = -1;
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
            string coopHint = CoopRuntimeBridge.IsCoopSessionActive ? " (visible para todo el equipo)" : string.Empty;
            ShowStatusMessage($"Tiraste {qty}x {dropped.displayName} al suelo{coopHint}.");
            RefreshAll();
            return true;
        }

        public bool QuickSellSlot(DragSlotKind kind, int slotIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null || kind == DragSlotKind.Equipment) return false;

            InventoryContainerType cType = kind == DragSlotKind.StorageVault
                ? InventoryContainerType.StorageVault
                : InventoryContainerType.Backpack;

            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (!inv.TryTrashOrQuickSellSlot(cType, slotIndex, save, out int goldEarned, out ItemDataSO soldItem, out int qty))
            {
                return false;
            }

            if (cType == InventoryContainerType.Backpack && _selectedBackpackIndex == slotIndex)
            {
                _selectedBackpackIndex = -1;
            }

            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.95f);
            if (save != null) EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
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
            int unlockedTabs = inv != null ? inv.UnlockedBackpackTabs : InventoryManager.InitialUnlockedBackpackTabs;
            if (_activeBackpackTab >= unlockedTabs) _activeBackpackTab = 0;

            RefreshBackpackTabs(inv, unlockedTabs);

            int count = backpackButtons != null ? backpackButtons.Length : 0;

            for (int i = 0; i < count; i++)
            {
                int globalIdx = ToGlobalBackpackIndex(i);
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, globalIdx) : default;
                bool hasItem = !slot.IsEmpty;
                bool isHotbarRow = _activeBackpackTab == 0 && i < InventoryManager.HotbarSize;

                if (backpackIcons != null && i < backpackIcons.Length && backpackIcons[i] != null)
                {
                    backpackIcons[i].enabled = hasItem && slot.item.icon != null;
                    backpackIcons[i].sprite = hasItem ? slot.item.icon : null;
                    backpackIcons[i].preserveAspect = true;
                }

                if (backpackBorders != null && i < backpackBorders.Length && backpackBorders[i] != null)
                {
                    if (globalIdx == _selectedBackpackIndex && hasItem)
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
                        backpackBorders[i].color = isHotbarRow
                            ? HotbarRowEmptyBorder
                            : ParchmentEmptyBorder;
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

        private void RefreshBackpackTabs(InventoryManager inv, int unlockedTabs)
        {
            if (bagHeaderText != null)
            {
                string hotbarNote = _activeBackpackTab == 0 ? " · FILA 1 (1-5) = HOTBAR" : string.Empty;
                bagHeaderText.text = $"MOCHILA {_activeBackpackTab + 1}/{InventoryManager.BackpackTabCount} ({unlockedTabs} activas){hotbarNote}";
            }

            if (backpackTabBackgrounds != null)
            {
                for (int t = 0; t < backpackTabBackgrounds.Length; t++)
                {
                    bool unlocked = t < unlockedTabs;
                    bool isActive = t == _activeBackpackTab;

                    if (backpackTabBackgrounds[t] != null)
                    {
                        if (isActive && tabActiveSprite != null) backpackTabBackgrounds[t].sprite = tabActiveSprite;
                        else if (!isActive && tabInactiveSprite != null) backpackTabBackgrounds[t].sprite = tabInactiveSprite;

                        if (tabActiveSprite != null && tabInactiveSprite != null)
                        {
                            backpackTabBackgrounds[t].color = unlocked ? (isActive ? ActiveTabTint : InactiveTabTint) : LockedTabTint;
                        }
                        else
                        {
                            backpackTabBackgrounds[t].color = isActive
                                ? new Color(0.08f, 0.64f, 0.16f, 1f)
                                : (unlocked ? new Color(0.80f, 0.42f, 0.10f, 1f) : new Color(0.40f, 0.25f, 0.14f, 0.90f));
                        }
                    }

                    if (backpackTabLockIcons != null && t < backpackTabLockIcons.Length && backpackTabLockIcons[t] != null)
                    {
                        backpackTabLockIcons[t].enabled = !unlocked;
                    }
                }
            }

            int goldCost = 0;
            int gemCost = 0;
            bool canUnlockMore = inv != null && inv.GetNextBackpackTabUnlockCost(out goldCost, out gemCost);
            if (unlockTabBar != null) unlockTabBar.SetActive(canUnlockMore);
            if (canUnlockMore)
            {
                if (unlockTabGoldLabel != null) unlockTabGoldLabel.text = $"+Pestaña | {goldCost}g";
                if (unlockTabGemsLabel != null) unlockTabGemsLabel.text = $"+Pestaña | {gemCost}";
            }
        }

        public void SelectBackpackTab(int tabIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null || !inv.IsBackpackTabUnlocked(tabIndex)) return;
            _activeBackpackTab = tabIndex;
            RefreshAll();
        }

        private void HandleBackpackTabClicked(int tabIndex)
        {
            InventoryManager inv = ResolveInventory();
            if (inv == null) return;

            if (inv.IsBackpackTabUnlocked(tabIndex))
            {
                _activeBackpackTab = tabIndex;
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.65f);
                RefreshAll();
                return;
            }

            if (inv.GetNextBackpackTabUnlockCost(out int goldCost, out int gemCost))
            {
                ShowStatusMessage($"Pestaña {tabIndex + 1} bloqueada. Desbloquea la siguiente por {goldCost} Oro o {gemCost} Gemas.");
            }
        }

        private void HandleUnlockTabWithGold()
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            if (inv.TryUnlockNextBackpackTabWithGold(save, out string msg))
            {
                _activeBackpackTab = inv.UnlockedBackpackTabs - 1;
                RefreshAll();
            }
            ShowStatusMessage(msg);
        }

        private void HandleUnlockTabWithGems()
        {
            InventoryManager inv = ResolveInventory();
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null) return;

            if (inv.TryUnlockNextBackpackTabWithGems(save, out string msg))
            {
                _activeBackpackTab = inv.UnlockedBackpackTabs - 1;
                RefreshAll();
            }
            ShowStatusMessage(msg);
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
                    string switchHint = ownedCount > 1 ? " <color=#FFD84D>[Cambiar]</color>" : string.Empty;
                    activePetSummaryText.text =
                        $"<b>{data.GetNameForLevel(st.Level)}{evoTag}</b> Nv.{st.Level} ({st.XP}/{st.XpToNextLevel} XP){switchHint}\n" +
                        $"<color=#9BE7FF>ATK {data.GetAttackForLevel(st.Level)} · {data.GetPassiveSummaryForLevel(st.Level)}</color>";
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
            string boostTag = boostTier == 2
                ? " <color=#FFD84D>[DEF II]</color>"
                : (boostTier == 1 ? " <color=#7EF0A8>[DEF I]</color>" : string.Empty);

            totalStatsText.text = $"HP: {hp}  |  DEF: {def}{boostTag}  |  ATK: {atk}\nMP: {mp}  |  SPD: {spd:F1}  |  KB: {kb:F1}";
        }

        private void SelectBackpackSlot(int index)
        {
            _selectedBackpackIndex = index;
            RefreshBackpack();
            RefreshSelectionPanel();
        }

        private void RefreshSelectionPanel()
        {
            InventoryManager inv = ResolveInventory();
            EquipmentManager eq = ResolveEquipment();
            InventorySlot slot = (inv != null && _selectedBackpackIndex >= 0)
                ? inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex)
                : default;

            if (slot.IsEmpty)
            {
                if (selectedItemIcon != null) { selectedItemIcon.enabled = false; selectedItemIcon.sprite = null; }
                if (selectedItemBorder != null) selectedItemBorder.color = ParchmentEmptyBorder;
                if (selectedItemText != null) selectedItemText.text = "Arrastra para ordenar, apilar o tirar afuera. Fila 1 (1-5) = Hotbar activa.";
                if (actionEquipOrUseButton != null) actionEquipOrUseButton.interactable = false;
                if (actionEquipOrUseLabel != null) actionEquipOrUseLabel.text = "SELECCIONA";
                if (splitStackButton != null) splitStackButton.interactable = false;
                if (dropItemButton != null) dropItemButton.interactable = false;
                if (trashSellButton != null) trashSellButton.interactable = false;
                if (trashSellLabel != null) trashSellLabel.text = "VENDER\n(Arrastra)";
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
                string tierStr = slot.item.toolTier > 0 ? $" · Tier {slot.item.toolTier}" : string.Empty;
                string deltaPreview = slot.item.IsEquippable
                    ? $"\n<color=#8FF2A6>{FormatStatDeltaPreview(slot.item, eq)}</color>"
                    : string.Empty;
                selectedItemText.text = $"<b><color=#{hex}>{slot.item.displayName}</color></b> (x{slot.quantity}) · {UIStylePalette.GetRarityName(slot.item.rarity)}{tierStr}{deltaPreview}\n<size=13.5>{slot.item.description}</size>";
            }

            bool inHotbarRow = _selectedBackpackIndex < InventoryManager.HotbarSize;
            bool weaponLocked = slot.item.category == ItemCategory.Weapon && eq != null && eq.IsSecondaryWeaponLocked;
            bool hasDirectAction = (slot.item.IsEquippable && !weaponLocked) ||
                                   slot.item.category == ItemCategory.Consumable ||
                                   slot.item.category == ItemCategory.Card ||
                                   slot.item.category == ItemCategory.Book ||
                                   !inHotbarRow;

            if (actionEquipOrUseButton != null) actionEquipOrUseButton.interactable = hasDirectAction;
            if (actionEquipOrUseLabel != null)
            {
                if (weaponLocked)
                    actionEquipOrUseLabel.text = inHotbarRow ? "EN HOTBAR" : "A FILA 1";
                else if (slot.item.category == ItemCategory.Weapon)
                    actionEquipOrUseLabel.text = "EQ. SECUND.";
                else if (slot.item.IsEquippable)
                    actionEquipOrUseLabel.text = "EQUIPAR";
                else if (slot.item.category == ItemCategory.Consumable)
                    actionEquipOrUseLabel.text = "USAR";
                else if (slot.item.category == ItemCategory.Card)
                    actionEquipOrUseLabel.text = "INSERTAR";
                else if (slot.item.category == ItemCategory.Book)
                    actionEquipOrUseLabel.text = "ACTIVAR";
                else if (!inHotbarRow)
                    actionEquipOrUseLabel.text = "A FILA 1";
                else
                    actionEquipOrUseLabel.text = "EN HOTBAR";
            }

            if (splitStackButton != null) splitStackButton.interactable = slot.quantity > 1;
            if (dropItemButton != null) dropItemButton.interactable = true;

            int quickGold = InventoryManager.CalculateQuickSellPayout(slot.item, slot.quantity);
            if (trashSellButton != null) trashSellButton.interactable = true;
            if (trashSellLabel != null)
            {
                trashSellLabel.text = quickGold > 0 ? $"VENDER\n+{quickGold} Oro" : "DESCARTAR";
            }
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

            return sb.Length > 0 ? $"Cambio vs actual: {sb}" : "Igual que equipado";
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
            if (inv == null || _selectedBackpackIndex < 0) return;

            InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex);
            if (slot.IsEmpty) return;

            if (slot.item.category == ItemCategory.Weapon && eq != null && eq.IsSecondaryWeaponLocked)
            {
                if (_selectedBackpackIndex >= InventoryManager.HotbarSize)
                {
                    inv.MoveBackpackToFirstHotbarSlot(_selectedBackpackIndex);
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
                    ShowStatusMessage("Movida a Hotbar (Fila 1). Arma Secundaria se desbloquea en Profundidades Ígneas.");
                }
                else
                {
                    ShowStatusMessage("Usa tu arma principal seleccionándola en la Hotbar (Fila 1).");
                }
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
                return;
            }

            if (_selectedBackpackIndex >= InventoryManager.HotbarSize)
            {
                inv.MoveBackpackToFirstHotbarSlot(_selectedBackpackIndex);
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                ShowStatusMessage("Movido a la Fila 1 (Hotbar).");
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
            EquipmentManager eq = ResolveEquipment();
            InventoryManager inv = ResolveInventory();
            if (eq == null || inv == null) return;

            if (slot == EquipmentSlot.Weapon && eq.IsSecondaryWeaponLocked)
            {
                string tip = "Arma Secundaria bloqueada — Desbloquea derrotando el nivel más difícil: Profundidades Ígneas. Usa tu arma principal en la Hotbar (Fila 1).";
                if (selectedItemText != null) selectedItemText.text = $"<color=#FFD84D><b>ARMA SECUNDARIA (BLOQUEADA)</b></color>\n{tip}";
                ShowStatusMessage("Desbloquea venciendo al jefe de Profundidades Ígneas.");
                return;
            }

            eq.UnequipToInventory(inv, slot);
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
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
