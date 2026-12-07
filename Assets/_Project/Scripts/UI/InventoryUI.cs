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
        [SerializeField] private UnityEngine.UI.Button closeButton;

        [Header("Backpack (24)")]
        [SerializeField] private UnityEngine.UI.Button[] backpackButtons;
        [SerializeField] private UnityEngine.UI.Image[] backpackIcons;
        [SerializeField] private UnityEngine.UI.Image[] backpackBorders;
        [SerializeField] private TextMeshProUGUI[] backpackCounts;

        [Header("Equipment (7)")]
        [SerializeField] private UnityEngine.UI.Button[] equipButtons;
        [SerializeField] private UnityEngine.UI.Image[] equipIcons;
        [SerializeField] private UnityEngine.UI.Image[] equipBorders;
        [SerializeField] private TextMeshProUGUI[] equipLabels;
        [SerializeField] private Sprite[] equipEmptySilhouettes;

        [Header("Details & Actions")]
        [SerializeField] private UnityEngine.UI.Image selectedItemIcon;
        [SerializeField] private UnityEngine.UI.Image selectedItemBorder;
        [SerializeField] private TextMeshProUGUI selectedItemText;
        [SerializeField] private TextMeshProUGUI totalStatsText;
        [SerializeField] private UnityEngine.UI.Button actionEquipOrUseButton;
        [SerializeField] private TextMeshProUGUI actionEquipOrUseLabel;
        [SerializeField] private UnityEngine.UI.Button moveToHotbarButton;

        [Header("Active Pet Summary (v0.6.2)")]
        [SerializeField] private UnityEngine.UI.Image activePetIcon;
        [SerializeField] private TextMeshProUGUI activePetSummaryText;

        private int _selectedBackpackIndex = -1;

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
            if (moveToHotbarButton != null)
            {
                moveToHotbarButton.onClick.AddListener(HandleMoveToHotbar);
            }

            if (backpackButtons != null)
            {
                for (int i = 0; i < backpackButtons.Length; i++)
                {
                    int idx = i;
                    if (backpackButtons[i] != null)
                    {
                        backpackButtons[i].onClick.AddListener(() => SelectBackpackSlot(idx));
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
                        equipButtons[i].onClick.AddListener(() => UnequipSlot((EquipmentSlot)idx));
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

        public void RefreshAll()
        {
            RefreshBackpack();
            RefreshEquipment();
            RefreshTotalStats();
            RefreshActivePetSummary();
            RefreshSelectionPanel();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshAll();
        private void OnEquipmentChanged(EquipmentChangedEvent evt) => RefreshAll();
        private void OnVitalsChanged(PlayerVitalsChangedEvent evt) => RefreshTotalStats();
        private void OnActivePetChanged(ActivePetChangedEvent evt) => RefreshActivePetSummary();
        private void OnHatcheryChanged(HatcheryUpdatedEvent evt) => RefreshActivePetSummary();

        private void RefreshBackpack()
        {
            InventoryManager inv = InventoryManager.Instance;
            int count = backpackButtons != null ? backpackButtons.Length : 0;

            for (int i = 0; i < count; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, i) : default;
                bool hasItem = !slot.IsEmpty;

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
                    else
                    {
                        backpackBorders[i].color = hasItem
                            ? UIStylePalette.GetRarityColor(slot.item.rarity)
                            : UIStylePalette.EmptySlotBorder;
                    }
                }

                if (backpackCounts != null && i < backpackCounts.Length && backpackCounts[i] != null)
                {
                    backpackCounts[i].text = hasItem && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }
        }

        private void RefreshEquipment()
        {
            EquipmentManager eq = EquipmentManager.Instance;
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

                if (equipLabels != null && i < equipLabels.Length && equipLabels[i] != null)
                {
                    if (hasItem)
                    {
                        int cardsCount = eq != null ? eq.GetSocketedCards((EquipmentSlot)i).Count : 0;
                        equipLabels[i].text = cardsCount > 0 ? $"{cardsCount}★" : string.Empty;
                    }
                    else
                    {
                        // Empty equipment slots display clean pixel silhouettes only — no text labels!
                        equipLabels[i].text = string.Empty;
                    }
                }
            }
        }

        private void RefreshActivePetSummary()
        {
            if (activePetSummaryText == null && activePetIcon == null) return;

            PetHatchery h = PetHatchery.Instance;
            PetDataSO data = h != null ? h.GetActivePetData() : null;
            OwnedPetState st = h != null ? h.GetActivePetState() : null;

            if (data != null && st != null)
            {
                if (activePetIcon != null)
                {
                    Sprite sp = data.GetSpriteForLevel(st.Level);
                    activePetIcon.enabled = sp != null;
                    activePetIcon.sprite = sp;
                    activePetIcon.preserveAspect = true;
                }
                if (activePetSummaryText != null)
                {
                    string evo = data.IsEvolved(st.Level) ? " ★" : "";
                    activePetSummaryText.text = $"<b>{data.GetNameForLevel(st.Level)}{evo}</b> Nv.{st.Level} ({st.XP}/{st.XpToNextLevel} XP)\n" +
                                                $"<color=#9BE7FF>ATK {data.GetAttackForLevel(st.Level)} · {data.GetPassiveSummaryForLevel(st.Level)}</color>";
                }
            }
            else
            {
                if (activePetIcon != null) activePetIcon.enabled = false;
                if (activePetSummaryText != null) activePetSummaryText.text = "Sin mascota activa (Incuba un huevo en el Pueblo).";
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
                if (selectedItemText != null) selectedItemText.text = "Toca un ítem de la mochila para ver detalles, comparar stats o equipar.";
                if (actionEquipOrUseLabel != null) actionEquipOrUseLabel.text = "EQUIPAR / USAR";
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

            if (moveToHotbarButton != null)
            {
                moveToHotbarButton.interactable = !slot.IsEmpty;
            }

            if (actionEquipOrUseLabel != null)
            {
                actionEquipOrUseLabel.text = slot.item.IsEquippable ? "EQUIPAR" :
                    (slot.item.category == ItemCategory.Consumable ? "USAR" :
                    (slot.item.category == ItemCategory.Card ? "INSERTAR CARTA" : "A HOTBAR"));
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
                RefreshAll();
                return;
            }

            if (slot.item.category == ItemCategory.Card && EquipmentManager.Instance != null)
            {
                if (EquipmentManager.Instance.TrySocketCardAuto(inv, _selectedBackpackIndex, out EquipmentSlot socketedSlot))
                {
                    if (selectedItemText != null)
                    {
                        selectedItemText.text = $"Carta insertada en {GetSlotShortName(socketedSlot)}.";
                    }
                    RefreshAll();
                }
                else if (selectedItemText != null)
                {
                    selectedItemText.text = "Equipa primero un Arma o Armadura (máx 2 cartas por ranura).";
                }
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
                    RefreshAll();
                }
                return;
            }

            inv.MoveBackpackToFirstHotbarSlot(_selectedBackpackIndex);
        }

        private void HandleMoveToHotbar()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null || _selectedBackpackIndex < 0) return;
            inv.MoveBackpackToFirstHotbarSlot(_selectedBackpackIndex);
        }

        private void UnequipSlot(EquipmentSlot slot)
        {
            if (EquipmentManager.Instance != null && InventoryManager.Instance != null)
            {
                EquipmentManager.Instance.UnequipToInventory(InventoryManager.Instance, slot);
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
