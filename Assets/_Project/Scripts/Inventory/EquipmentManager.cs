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

        public static EquipmentManager Instance { get; private set; }

        private readonly ItemDataSO[] _equipped = new ItemDataSO[SlotCount];
        private PlayerStats _boundStats;
        private PlayerCombat _boundCombat;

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
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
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

            ItemDataSO newItem = invSlot.item;
            ItemDataSO previous = _equipped[(int)targetSlot];

            if (!inventory.RemoveFromSlot(container, slotIndex, 1))
            {
                return false;
            }

            _equipped[(int)targetSlot] = newItem;
            if (previous != null)
            {
                inventory.AddItem(previous, 1);
            }

            SyncToSaveData();
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
            return true;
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
            SyncToSaveData();
            ApplyToBoundPlayer();
            EventBus.Publish(new EquipmentChangedEvent());
            return true;
        }

        public void ClearAllEquipment()
        {
            for (int i = 0; i < SlotCount; i++) _equipped[i] = null;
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

        public void ApplyToBoundPlayer()
        {
            EquipmentBonusStats bonuses = GetTotalBonusStats();
            if (_boundStats != null)
            {
                _boundStats.ApplyEquipmentBonuses(bonuses.BonusHP, bonuses.BonusDEF, bonuses.BonusATK, bonuses.BonusMP);
            }
            if (_boundCombat != null)
            {
                _boundCombat.SetEquipmentCombatModifiers(bonuses.WeaponAttackSpeed, bonuses.WeaponKnockback);
            }
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            save.equippedItems.Clear();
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
            }
        }

        public void LoadFromPlayerData(PlayerSaveData save, ItemDatabaseSO db)
        {
            for (int i = 0; i < SlotCount; i++) _equipped[i] = null;

            if (save != null && db != null && save.equippedItems != null)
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
