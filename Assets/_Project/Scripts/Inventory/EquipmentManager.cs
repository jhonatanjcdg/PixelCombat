using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    public enum EquipmentSlot
    {
        Weapon = 0,
        Shield = 1,
        Armor = 2,
        Helmet = 3,
        Ring1 = 4,
        Ring2 = 5,
        Tool = 6
    }

    public readonly struct EquipmentBonusStats
    {
        public int BonusHP { get; }
        public int BonusDEF { get; }
        public int BonusATK { get; }
        public int BonusMP { get; }
        public float WeaponAttackSpeed { get; }
        public float WeaponKnockback { get; }

        public EquipmentBonusStats(int hp, int def, int atk, int mp, float attackSpeed, float knockback)
        {
            BonusHP = hp;
            BonusDEF = def;
            BonusATK = atk;
            BonusMP = mp;
            WeaponAttackSpeed = attackSpeed;
            WeaponKnockback = knockback;
        }
    }

    public sealed class EquipmentManager : MonoBehaviour
    {
        public const int SlotCount = 7;
        public const int MaxCardsPerSlot = 2;

        public static EquipmentManager Instance { get; private set; }

        private readonly ItemDataSO[] _equipped = new ItemDataSO[SlotCount];
        private readonly List<ItemDataSO>[] _socketedCards = new List<ItemDataSO>[SlotCount];
        private PlayerStats _boundStats;
        private PlayerCombat _boundCombat;
        private bool _enforceSecondaryWeaponLock;
        private bool _secondaryWeaponUnlocked;

        /// <summary>
        /// True when the account has defeated Profundidades Ígneas (or when running isolated unit tests without an account lock loaded).
        /// </summary>
        public bool IsSecondaryWeaponUnlocked => !_enforceSecondaryWeaponLock || _secondaryWeaponUnlocked;
        public bool IsSecondaryWeaponLocked => _enforceSecondaryWeaponLock && !_secondaryWeaponUnlocked;

        public void SetSecondaryWeaponUnlocked(bool unlocked, PlayerSaveData save = null)
        {
            _enforceSecondaryWeaponLock = true;
            _secondaryWeaponUnlocked = unlocked;

            PlayerSaveData targetSave = save ?? (GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null);
            if (targetSave != null)
            {
                targetSave.secondaryWeaponUnlocked = unlocked;
                if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData == targetSave)
                {
                    GameManager.Instance.SaveGame();
                }
            }

            EventBus.Publish(new EquipmentChangedEvent());
        }

        public void UnlockSecondaryWeaponForAccount(PlayerSaveData save = null)
        {
            bool wasLocked = IsSecondaryWeaponLocked;
            SetSecondaryWeaponUnlocked(true, save);
            if (wasLocked)
            {
                AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
                EventBus.Publish(new CoopToastMessageEvent("¡Arma Secundaria desbloqueada para toda la cuenta!"));
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureCardLists();
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void EnsureCardLists()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_socketedCards[i] == null)
                {
                    _socketedCards[i] = new List<ItemDataSO>();
                }
            }
        }

        public IReadOnlyList<ItemDataSO> GetSocketedCards(EquipmentSlot slot)
        {
            EnsureCardLists();
            int idx = (int)slot;
            return idx >= 0 && idx < SlotCount ? _socketedCards[idx] : System.Array.Empty<ItemDataSO>();
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null && InventoryManager.Instance != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData, InventoryManager.Instance.ItemDatabase);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void BindPlayer(PlayerStats stats, PlayerCombat combat)
        {
            _boundStats = stats;
            _boundCombat = combat;
            ApplyToBoundPlayer();
        }

        public ItemDataSO GetEquipped(EquipmentSlot slot)
        {
            int idx = (int)slot;
            return idx >= 0 && idx < SlotCount ? _equipped[idx] : null;
        }

        public bool CanEquipInSlot(ItemDataSO item, EquipmentSlot slot)
        {
            if (item == null) return false;
            return slot switch
            {
                EquipmentSlot.Weapon => item.category == ItemCategory.Weapon,
                EquipmentSlot.Shield => item.category == ItemCategory.Shield,
                EquipmentSlot.Armor => item.category == ItemCategory.Armor,
                EquipmentSlot.Helmet => item.category == ItemCategory.Helmet,
                EquipmentSlot.Ring1 => item.category == ItemCategory.Ring,
                EquipmentSlot.Ring2 => item.category == ItemCategory.Ring,
                EquipmentSlot.Tool => item.category == ItemCategory.Tool,
                _ => false
            };
        }

        public bool TryResolveSlotForItem(ItemDataSO item, out EquipmentSlot targetSlot)
        {
            targetSlot = EquipmentSlot.Weapon;
            if (item == null) return false;

            switch (item.category)
            {
                case ItemCategory.Weapon:
                    targetSlot = EquipmentSlot.Weapon;
                    return true;
                case ItemCategory.Shield:
                    targetSlot = EquipmentSlot.Shield;
                    return true;
                case ItemCategory.Armor:
                    targetSlot = EquipmentSlot.Armor;
                    return true;
                case ItemCategory.Helmet:
                    targetSlot = EquipmentSlot.Helmet;
                    return true;
                case ItemCategory.Tool:
                    targetSlot = EquipmentSlot.Tool;
                    return true;
                case ItemCategory.Ring:
                    targetSlot = _equipped[(int)EquipmentSlot.Ring1] == null
                        ? EquipmentSlot.Ring1
                        : (_equipped[(int)EquipmentSlot.Ring2] == null ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1);
                    return true;
                default:
                    return false;
            }
        }

        public bool EquipFromInventory(InventoryManager inventory, InventoryContainerType container, int slotIndex)
        {
            if (inventory == null) return false;
            InventorySlot invSlot = inventory.GetSlot(container, slotIndex);
            if (invSlot.IsEmpty || !TryResolveSlotForItem(invSlot.item, out EquipmentSlot targetSlot))
            {
                return false;
            }

            return EquipFromInventoryToSpecificSlot(inventory, container, slotIndex, targetSlot);
        }

        public bool EquipFromInventoryToSpecificSlot(
            InventoryManager inventory,
            InventoryContainerType container,
            int slotIndex,
            EquipmentSlot targetSlot)
        {
            if (inventory == null) return false;
            if (targetSlot == EquipmentSlot.Weapon && IsSecondaryWeaponLocked)
            {
                EventBus.Publish(new CoopToastMessageEvent("Arma Secundaria bloqueada: vence al jefe de Profundidades Ígneas."));
                return false;
            }
            InventorySlot invSlot = inventory.GetSlot(container, slotIndex);
            if (invSlot.IsEmpty || !CanEquipInSlot(invSlot.item, targetSlot))
            {
                return false;
            }

            ItemDataSO newItem = invSlot.item;
            ItemDataSO previous = _equipped[(int)targetSlot];

            if (!inventory.RemoveFromSlot(container, slotIndex, 1))
            {
                return false;
            }

            _equipped[(int)targetSlot] = newItem;
            if (previous != null)
            {
                if (inventory.GetSlot(container, slotIndex).IsEmpty)
                {
                    inventory.SetSlotDirect(container, slotIndex, previous, 1);
                }
                else
                {
                    inventory.AddItem(previous, 1);
                }
                ReturnCardsToInventory(inventory, targetSlot);
            }

            SyncToSaveData();
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
            return true;
        }

        public bool UnequipToSpecificSlot(
            InventoryManager inventory,
            EquipmentSlot slot,
            InventoryContainerType targetContainer,
            int targetIndex)
        {
            int idx = (int)slot;
            if (inventory == null || idx < 0 || idx >= SlotCount || _equipped[idx] == null)
            {
                return false;
            }

            if (targetContainer == InventoryContainerType.StorageVault && !inventory.IsStorageSlotUnlocked(targetIndex))
            {
                return false;
            }

            InventorySlot dest = inventory.GetSlot(targetContainer, targetIndex);
            if (dest.IsEmpty)
            {
                ItemDataSO item = _equipped[idx];
                _equipped[idx] = null;
                inventory.SetSlotDirect(targetContainer, targetIndex, item, 1);
                ReturnCardsToInventory(inventory, slot);
                SyncToSaveData();
                ApplyToBoundPlayer();
                EventBus.Publish(new EquipmentChangedEvent());
                return true;
            }

            // If dragging an equipped item onto another compatible equippable item in the backpack, swap them!
            if (CanEquipInSlot(dest.item, slot) && dest.quantity == 1)
            {
                return EquipFromInventoryToSpecificSlot(inventory, targetContainer, targetIndex, slot);
            }

            return UnequipToInventory(inventory, slot);
        }

        public bool TrySocketCard(InventoryManager inventory, int backpackIndex, EquipmentSlot targetSlot)
        {
            EnsureCardLists();
            if (inventory == null) return false;
            if (targetSlot != EquipmentSlot.Weapon && targetSlot != EquipmentSlot.Armor) return false;

            int idx = (int)targetSlot;
            if (_equipped[idx] == null || _socketedCards[idx].Count >= MaxCardsPerSlot) return false;

            InventorySlot cardSlot = inventory.GetSlot(InventoryContainerType.Backpack, backpackIndex);
            if (cardSlot.IsEmpty || cardSlot.item.category != ItemCategory.Card) return false;

            ItemDataSO cardItem = cardSlot.item;
            if (!inventory.RemoveFromSlot(InventoryContainerType.Backpack, backpackIndex, 1))
            {
                return false;
            }

            _socketedCards[idx].Add(cardItem);
            SyncToSaveData();
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
            return true;
        }

        public bool TrySocketCardAuto(InventoryManager inventory, int backpackIndex, out EquipmentSlot chosenSlot)
        {
            chosenSlot = EquipmentSlot.Weapon;
            if (inventory == null) return false;

            InventorySlot cardSlot = inventory.GetSlot(InventoryContainerType.Backpack, backpackIndex);
            if (cardSlot.IsEmpty || cardSlot.item.category != ItemCategory.Card) return false;

            EquipmentSlot preferred = cardSlot.item.cardBonusATK > 0 ? EquipmentSlot.Weapon : EquipmentSlot.Armor;
            EquipmentSlot fallback = preferred == EquipmentSlot.Weapon ? EquipmentSlot.Armor : EquipmentSlot.Weapon;

            if (TrySocketCard(inventory, backpackIndex, preferred))
            {
                chosenSlot = preferred;
                return true;
            }
            if (TrySocketCard(inventory, backpackIndex, fallback))
            {
                chosenSlot = fallback;
                return true;
            }
            return false;
        }

        private void ReturnCardsToInventory(InventoryManager inventory, EquipmentSlot slot)
        {
            EnsureCardLists();
            int idx = (int)slot;
            for (int i = 0; i < _socketedCards[idx].Count; i++)
            {
                if (_socketedCards[idx][i] != null)
                {
                    inventory.AddItem(_socketedCards[idx][i], 1);
                }
            }
            _socketedCards[idx].Clear();
        }

        public bool UnequipToInventory(InventoryManager inventory, EquipmentSlot slot)
        {
            int idx = (int)slot;
            if (inventory == null || idx < 0 || idx >= SlotCount || _equipped[idx] == null)
            {
                return false;
            }

            ItemDataSO item = _equipped[idx];
            int leftover = inventory.AddItem(item, 1);
            if (leftover > 0)
            {
                return false;
            }

            _equipped[idx] = null;
            ReturnCardsToInventory(inventory, slot);
            SyncToSaveData();
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
            return true;
        }

        public void ClearAllEquipment()
        {
            EnsureCardLists();
            for (int i = 0; i < SlotCount; i++)
            {
                _equipped[i] = null;
                _socketedCards[i].Clear();
            }
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
        }

        public EquipmentBonusStats GetTotalBonusStats()
        {
            int hp = 0;
            int def = 0;
            int atk = 0;
            int mp = 0;
            float weaponAttackSpeed = 0f;
            float weaponKnockback = 0f;

            for (int i = 0; i < SlotCount; i++)
            {
                ItemDataSO item = _equipped[i];
                if (item == null) continue;

                hp += item.bonusHP;
                def += item.bonusDEF;
                atk += item.bonusATK;
                mp += item.bonusMP;

                if (i == (int)EquipmentSlot.Weapon)
                {
                    weaponAttackSpeed = item.attackSpeed;
                    weaponKnockback = item.knockback;
                }
            }

            return new EquipmentBonusStats(hp, def, atk, mp, weaponAttackSpeed, weaponKnockback);
        }

        public StatusEffectMask GetTotalImmunityMask()
        {
            EnsureCardLists();
            StatusEffectMask mask = StatusEffectMask.None;
            for (int i = 0; i < SlotCount; i++)
            {
                ItemDataSO item = _equipped[i];
                if (item != null) mask |= item.grantsImmunityMask;

                List<ItemDataSO> cards = _socketedCards[i];
                for (int c = 0; c < cards.Count; c++)
                {
                    if (cards[c] != null) mask |= cards[c].grantsImmunityMask;
                }
            }
            return mask;
        }

        public (int cardAtk, int cardDef) GetTotalCardBonuses()
        {
            EnsureCardLists();
            int atk = 0;
            int def = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                List<ItemDataSO> cards = _socketedCards[i];
                for (int c = 0; c < cards.Count; c++)
                {
                    if (cards[c] == null) continue;
                    atk += cards[c].cardBonusATK;
                    def += cards[c].cardBonusDEF;
                }
            }
            return (atk, def);
        }

        public void ApplyToBoundPlayer()
        {
            EquipmentBonusStats bonuses = GetTotalBonusStats();
            (int cardAtk, int cardDef) = GetTotalCardBonuses();
            StatusEffectMask immunity = GetTotalImmunityMask();

            if (_boundStats != null)
            {
                _boundStats.ApplyEquipmentBonuses(bonuses.BonusHP, bonuses.BonusDEF, bonuses.BonusATK, bonuses.BonusMP);
                _boundStats.ApplyCardBonuses(cardAtk, cardDef);
                if (_boundStats.TryGetComponent(out StatusEffectHandler handler))
                {
                    handler.SetImmunityMask(immunity);
                }
            }
            if (_boundCombat != null)
            {
                _boundCombat.SetEquipmentCombatModifiers(bonuses.WeaponAttackSpeed, bonuses.WeaponKnockback);
            }
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            EnsureCardLists();
            save.equippedItems.Clear();
            save.socketedCards.Clear();

            for (int i = 0; i < SlotCount; i++)
            {
                if (_equipped[i] != null)
                {
                    save.equippedItems.Add(new EquippedSlotSaveData
                    {
                        slotIndex = i,
                        itemId = _equipped[i].itemId
                    });
                }

                if (_socketedCards[i].Count > 0)
                {
                    var ids = new List<string>(_socketedCards[i].Count);
                    for (int c = 0; c < _socketedCards[i].Count; c++)
                    {
                        if (_socketedCards[i][c] != null) ids.Add(_socketedCards[i][c].itemId);
                    }
                    save.socketedCards.Add(new EquipmentCardSaveData
                    {
                        equipSlotIndex = i,
                        cardItemIds = ids
                    });
                }
            }
        }

        public void LoadFromPlayerData(PlayerSaveData save, ItemDatabaseSO db)
        {
            EnsureCardLists();
            for (int i = 0; i < SlotCount; i++)
            {
                _equipped[i] = null;
                _socketedCards[i].Clear();
            }

            if (save != null)
            {
                _enforceSecondaryWeaponLock = true;
                _secondaryWeaponUnlocked = save.secondaryWeaponUnlocked;
            }

            if (save != null && db != null)
            {
                if (save.equippedItems != null)
                {
                    for (int i = 0; i < save.equippedItems.Count; i++)
                    {
                        EquippedSlotSaveData entry = save.equippedItems[i];
                        if (entry.slotIndex >= 0 && entry.slotIndex < SlotCount && !string.IsNullOrEmpty(entry.itemId))
                        {
                            _equipped[entry.slotIndex] = db.GetItemById(entry.itemId);
                        }
                    }
                }

                if (save.socketedCards != null)
                {
                    for (int i = 0; i < save.socketedCards.Count; i++)
                    {
                        EquipmentCardSaveData entry = save.socketedCards[i];
                        if (entry.equipSlotIndex >= 0 && entry.equipSlotIndex < SlotCount && entry.cardItemIds != null)
                        {
                            for (int c = 0; c < entry.cardItemIds.Count; c++)
                            {
                                ItemDataSO card = db.GetItemById(entry.cardItemIds[c]);
                                if (card != null && _socketedCards[entry.equipSlotIndex].Count < MaxCardsPerSlot)
                                {
                                    _socketedCards[entry.equipSlotIndex].Add(card);
                                }
                            }
                        }
                    }
                }
            }

            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
        }

        private void SyncToSaveData()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }
    }
}
