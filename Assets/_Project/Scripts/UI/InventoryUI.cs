using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;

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
        [SerializeField] private TextMeshProUGUI[] backpackCounts;

        [Header("Equipment (7)")]
        [SerializeField] private UnityEngine.UI.Button[] equipButtons;
        [SerializeField] private UnityEngine.UI.Image[] equipIcons;
        [SerializeField] private TextMeshProUGUI[] equipLabels;

        [Header("Details & Actions")]
        [SerializeField] private TextMeshProUGUI selectedItemText;
        [SerializeField] private TextMeshProUGUI totalStatsText;
        [SerializeField] private UnityEngine.UI.Button actionEquipOrUseButton;
        [SerializeField] private TextMeshProUGUI actionEquipOrUseLabel;
        [SerializeField] private UnityEngine.UI.Button moveToHotbarButton;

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
            RefreshAll();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(OnEquipmentChanged);
            EventBus.Unsubscribe<PlayerVitalsChangedEvent>(OnVitalsChanged);
        }

        public void RefreshAll()
        {
            RefreshBackpack();
            RefreshEquipment();
            RefreshTotalStats();
            RefreshSelectionPanel();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshAll();
        private void OnEquipmentChanged(EquipmentChangedEvent evt) => RefreshAll();
        private void OnVitalsChanged(PlayerVitalsChangedEvent evt) => RefreshTotalStats();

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
                }

                if (backpackCounts != null && i < backpackCounts.Length && backpackCounts[i] != null)
                {
                    backpackCounts[i].text = hasItem ? slot.quantity.ToString() : string.Empty;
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
                    equipIcons[i].enabled = hasItem && item.icon != null;
                    equipIcons[i].sprite = hasItem ? item.icon : null;
                }

                if (equipLabels != null && i < equipLabels.Length && equipLabels[i] != null)
                {
                    int cardsCount = eq != null ? eq.GetSocketedCards((EquipmentSlot)i).Count : 0;
                    string cardSuffix = cardsCount > 0 ? $" [{cardsCount}★]" : string.Empty;
                    equipLabels[i].text = hasItem ? $"{item.displayName}{cardSuffix}" : GetSlotShortName((EquipmentSlot)i);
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
                if (selectedItemText != null) selectedItemText.text = "Toca un ítem para ver detalles o equipar.";
                if (actionEquipOrUseLabel != null) actionEquipOrUseLabel.text = "USAR / EQUIPAR";
                return;
            }

            if (selectedItemText != null)
            {
                selectedItemText.text = $"{slot.item.displayName} (x{slot.quantity})\n{slot.item.description}";
            }

            if (actionEquipOrUseLabel != null)
            {
                actionEquipOrUseLabel.text = slot.item.IsEquippable ? "EQUIPAR" :
                    (slot.item.category == ItemCategory.Consumable ? "USAR" :
                    (slot.item.category == ItemCategory.Card ? "INSERTAR CARTA" : "A HOTBAR"));
            }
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
