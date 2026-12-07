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

        [Header("Backpack (25 = 5x5; Row 1 = Hotbar 1-5)")]
        [SerializeField] private Button[] backpackButtons;
        [SerializeField] private Image[] backpackIcons;
        [SerializeField] private Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;
        [SerializeField] private TextMeshProUGUI[] hotbarIndexBadges;

        [Header("Equipment (7)")]
        [SerializeField] private Button[] equipButtons;
        [SerializeField] private Image[] equipIcons;
        [SerializeField] private Image[] equipBorders;
        [SerializeField] private TextMeshProUGUI[] equipLabels;
        [SerializeField] private Image[] equipCardStarIcons;
        [SerializeField] private Sprite[] equipEmptySilhouettes;

        [Header("Details & Actions")]
        [SerializeField] private Image selectedItemIcon;
        [SerializeField] private Image selectedItemBorder;
        [SerializeField] private TextMeshProUGUI selectedItemText;
        [SerializeField] private TextMeshProUGUI totalStatsText;
        [SerializeField] private Button actionEquipOrUseButton;
        [SerializeField] private TextMeshProUGUI actionEquipOrUseLabel;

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
        private string _statusMessage = string.Empty;
        private float _statusTimer;
        private InventoryManager _overrideInventory;
        private EquipmentManager _overrideEquipment;

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;
        private EquipmentManager ResolveEquipment() => _overrideEquipment != null ? _overrideEquipment : EquipmentManager.Instance;

        private static readonly Color HotbarRowEmptyBorder = new(0.84f, 0.66f, 0.22f, 0.88f);

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            }
            if (actionEquipOrUseButton != null)
            {
                actionEquipOrUseButton.onClick.AddListener(HandlePrimaryAction);
            }
            if (trashSellButton != null)
            {
                trashSellButton.onClick.AddListener(HandleTrashSellClicked);
            }
            if (activePetButton != null)
            {
                activePetButton.onClick.AddListener(HandleActivePetClicked);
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
                                UnequipSlot((EquipmentSlot)idx);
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
            _statusTimer = 2.8f;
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

        public bool QuickSellSlot(DragSlotKind kind, int slotIndex)
        {
            InventoryManager inv = InventoryManager.Instance;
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
            InventoryManager inv = InventoryManager.Instance;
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
                        backpackBorders[i].color = UIStylePalette.SelectedSlotBorder;
                    }
                    else if (hasItem)
                    {
                        Color rarityColor = UIStylePalette.GetRarityColor(slot.item.rarity);
                        backpackBorders[i].color = isHotbarRow
                            ? Color.Lerp(rarityColor, HotbarRowEmptyBorder, 0.35f)
                            : rarityColor;
                    }
                    else
                    {
                        backpackBorders[i].color = isHotbarRow
                            ? HotbarRowEmptyBorder
                            : UIStylePalette.EmptySlotBorder;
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

            for (int i = 0; i < count; i++)
            {
                ItemDataSO item = eq != null ? eq.GetEquipped((EquipmentSlot)i) : null;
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
                        equipIcons[i].color = UIStylePalette.SilhouetteTint;
                        equipIcons[i].preserveAspect = true;
                    }
                }

                if (equipBorders != null && i < equipBorders.Length && equipBorders[i] != null)
                {
                    equipBorders[i].color = hasItem
                        ? UIStylePalette.GetRarityColor(item.rarity)
                        : UIStylePalette.EmptySlotBorder;
                }

                int cardsCount = hasItem && eq != null ? eq.GetSocketedCards((EquipmentSlot)i).Count : 0;

                if (equipCardStarIcons != null && i < equipCardStarIcons.Length && equipCardStarIcons[i] != null)
                {
                    equipCardStarIcons[i].enabled = cardsCount > 0;
                    equipCardStarIcons[i].preserveAspect = true;
                }

                if (equipLabels != null && i < equipLabels.Length && equipLabels[i] != null)
                {
                    // Clean ASCII digit paired with pixel-art Icon_StarGold Image — zero TMP Unicode warnings!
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

            totalStatsText.text = $"HP: {hp}  |  DEF: {def}  |  ATK: {atk}\nMP: {mp}  |  SPD: {spd:F1}  |  KB: {kb:F1}";
        }

        private void SelectBackpackSlot(int index)
        {
            _selectedBackpackIndex = index;
            RefreshBackpack();
            RefreshSelectionPanel();
        }

        private void RefreshSelectionPanel()
        {
            InventoryManager inv = InventoryManager.Instance;
            InventorySlot slot = (inv != null && _selectedBackpackIndex >= 0)
                ? inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex)
                : default;

            if (slot.IsEmpty)
            {
                if (selectedItemIcon != null) { selectedItemIcon.enabled = false; selectedItemIcon.sprite = null; }
                if (selectedItemBorder != null) selectedItemBorder.color = UIStylePalette.EmptySlotBorder;
                if (selectedItemText != null) selectedItemText.text = "Arrastra cualquier ítem para ordenar o equipar. La Fila 1 (1-5) es tu Hotbar.";
                if (actionEquipOrUseButton != null) actionEquipOrUseButton.interactable = false;
                if (actionEquipOrUseLabel != null) actionEquipOrUseLabel.text = "SELECCIONA";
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
                selectedItemBorder.color = UIStylePalette.GetRarityColor(slot.item.rarity);
            }

            if (selectedItemText != null)
            {
                string hex = UIStylePalette.GetRarityHex(slot.item.rarity);
                string deltaPreview = slot.item.IsEquippable
                    ? $"\n<color=#8FF2A6>{FormatStatDeltaPreview(slot.item, EquipmentManager.Instance)}</color>"
                    : string.Empty;
                selectedItemText.text = $"<b><color=#{hex}>{slot.item.displayName}</color></b> (x{slot.quantity}) · {UIStylePalette.GetRarityName(slot.item.rarity)}{deltaPreview}\n<size=14>{slot.item.description}</size>";
            }

            bool inHotbarRow = _selectedBackpackIndex < InventoryManager.HotbarSize;
            bool hasDirectAction = slot.item.IsEquippable ||
                                   slot.item.category == ItemCategory.Consumable ||
                                   slot.item.category == ItemCategory.Card ||
                                   slot.item.category == ItemCategory.Book ||
                                   !inHotbarRow;

            if (actionEquipOrUseButton != null)
            {
                actionEquipOrUseButton.interactable = hasDirectAction;
            }

            if (actionEquipOrUseLabel != null)
            {
                if (slot.item.IsEquippable) actionEquipOrUseLabel.text = "EQUIPAR";
                else if (slot.item.category == ItemCategory.Consumable) actionEquipOrUseLabel.text = "USAR";
                else if (slot.item.category == ItemCategory.Card) actionEquipOrUseLabel.text = "INSERTAR CARTA";
                else if (slot.item.category == ItemCategory.Book) actionEquipOrUseLabel.text = "ACTIVAR LIBRO";
                else if (!inHotbarRow) actionEquipOrUseLabel.text = "SUBIR A FILA 1";
                else actionEquipOrUseLabel.text = "EN HOTBAR";
            }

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
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null || _selectedBackpackIndex < 0) return;

            InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, _selectedBackpackIndex);
            if (slot.IsEmpty) return;

            if (slot.item.IsEquippable && EquipmentManager.Instance != null)
            {
                EquipmentManager.Instance.EquipFromInventory(inv, InventoryContainerType.Backpack, _selectedBackpackIndex);
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 1.0f);
                RefreshAll();
                return;
            }

            if (slot.item.category == ItemCategory.Card && EquipmentManager.Instance != null)
            {
                if (EquipmentManager.Instance.TrySocketCardAuto(inv, _selectedBackpackIndex, out EquipmentSlot socketedSlot))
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
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 1.0f);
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
                bool restoredSp = slot.item.restoreStaminaAmount > 0f && playerStats.CurrentSP < playerStats.MaxSP;

                if (healed || restoredSp || cured > 0)
                {
                    if (healed) playerStats.Heal(slot.item.healAmount);
                    if (restoredSp) playerStats.RestoreStamina(slot.item.restoreStaminaAmount);
                    inv.RemoveFromSlot(InventoryContainerType.Backpack, _selectedBackpackIndex, 1);
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 1.0f);
                    RefreshAll();
                }
                return;
            }

            if (_selectedBackpackIndex >= InventoryManager.HotbarSize)
            {
                inv.MoveBackpackToFirstHotbarSlot(_selectedBackpackIndex);
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.95f);
                ShowStatusMessage("Movido a la Fila 1 (Hotbar).");
            }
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

        private void UnequipSlot(EquipmentSlot slot)
        {
            if (EquipmentManager.Instance != null && InventoryManager.Instance != null)
            {
                EquipmentManager.Instance.UnequipToInventory(InventoryManager.Instance, slot);
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.9f);
            }
        }

        private static string GetSlotShortName(EquipmentSlot slot)
        {
            return slot switch
            {
                EquipmentSlot.Weapon => "Arma",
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
