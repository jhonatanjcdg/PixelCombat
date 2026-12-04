using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    public enum InventoryContainerType
    {
        Backpack,
        Hotbar,
        StorageVault
    }

    [Serializable]
    public struct InventorySlot
    {
        public ItemDataSO item;
        public int quantity;

        public bool IsEmpty => item == null || quantity <= 0;

        public void Clear()
        {
            item = null;
            quantity = 0;
        }
    }

    public sealed class InventoryManager : MonoBehaviour
    {
        public const int BackpackSize = 24;
        public const int HotbarSize = 5;
        public const int StorageSize = 24;

        public static InventoryManager Instance { get; private set; }

        [SerializeField] private ItemDatabaseSO itemDatabase;

        private readonly InventorySlot[] _backpack = new InventorySlot[BackpackSize];
        private readonly InventorySlot[] _hotbar = new InventorySlot[HotbarSize];
        private readonly InventorySlot[] _storage = new InventorySlot[StorageSize];

        public ItemDatabaseSO ItemDatabase => itemDatabase;
        public string ActiveCombinationBookId { get; private set; } = string.Empty;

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
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeForTests(ItemDatabaseSO database)
        {
            itemDatabase = database;
            ClearAllContainers();
        }

        public void ClearAllContainers()
        {
            for (int i = 0; i < _backpack.Length; i++) _backpack[i].Clear();
            for (int i = 0; i < _hotbar.Length; i++) _hotbar[i].Clear();
            for (int i = 0; i < _storage.Length; i++) _storage[i].Clear();
            ActiveCombinationBookId = string.Empty;
            EventBus.Publish(new InventoryChangedEvent());
        }

        public InventorySlot[] GetContainer(InventoryContainerType type)
        {
            return type switch
            {
                InventoryContainerType.Backpack => _backpack,
                InventoryContainerType.Hotbar => _hotbar,
                InventoryContainerType.StorageVault => _storage,
                _ => _backpack
            };
        }

        public InventorySlot GetSlot(InventoryContainerType type, int index)
        {
            InventorySlot[] arr = GetContainer(type);
            if (index < 0 || index >= arr.Length) return default;
            return arr[index];
        }

        public int AddItem(ItemDataSO item, int quantity)
        {
            if (item == null || quantity <= 0) return quantity;

            int remaining = quantity;
            int maxStack = Mathf.Max(1, item.maxStack);

            // 1. Stack into existing matching slots in Hotbar then Backpack.
            remaining = StackIntoContainer(_hotbar, item, remaining, maxStack);
            remaining = StackIntoContainer(_backpack, item, remaining, maxStack);

            // 2. Place into empty slots in Backpack then Hotbar.
            remaining = FillEmptySlots(_backpack, item, remaining, maxStack);
            remaining = FillEmptySlots(_hotbar, item, remaining, maxStack);

            if (remaining != quantity)
            {
                SyncToSaveData();
                EventBus.Publish(new InventoryChangedEvent());
            }

            return remaining;
        }

        public bool RemoveItem(ItemDataSO item, int quantity)
        {
            if (item == null || quantity <= 0) return false;
            if (GetItemCount(item) < quantity) return false;

            int remaining = quantity;
            remaining = RemoveFromContainer(_backpack, item, remaining);
            remaining = RemoveFromContainer(_hotbar, item, remaining);

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return remaining == 0;
        }

        public bool RemoveFromSlot(InventoryContainerType type, int index, int quantity)
        {
            if (quantity <= 0) return false;
            InventorySlot[] arr = GetContainer(type);
            if (index < 0 || index >= arr.Length || arr[index].IsEmpty || arr[index].quantity < quantity)
            {
                return false;
            }

            arr[index].quantity -= quantity;
            if (arr[index].quantity <= 0)
            {
                arr[index].Clear();
            }

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public int GetItemCount(ItemDataSO item)
        {
            if (item == null) return 0;
            return CountInContainer(_backpack, item) + CountInContainer(_hotbar, item);
        }

        public int GetItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            return CountInContainerById(_backpack, itemId) + CountInContainerById(_hotbar, itemId);
        }

        public bool MoveOrSwapSlot(InventoryContainerType fromType, int fromIndex, InventoryContainerType toType, int toIndex)
        {
            InventorySlot[] fromArr = GetContainer(fromType);
            InventorySlot[] toArr = GetContainer(toType);

            if (fromIndex < 0 || fromIndex >= fromArr.Length || toIndex < 0 || toIndex >= toArr.Length)
            {
                return false;
            }

            if (fromType == toType && fromIndex == toIndex)
            {
                return false;
            }

            InventorySlot source = fromArr[fromIndex];
            InventorySlot dest = toArr[toIndex];
            if (source.IsEmpty) return false;

            // Merge stacks if same item and destination has room.
            if (!dest.IsEmpty && dest.item == source.item)
            {
                int maxStack = Mathf.Max(1, source.item.maxStack);
                int space = maxStack - dest.quantity;
                if (space > 0)
                {
                    int transfer = Mathf.Min(space, source.quantity);
                    dest.quantity += transfer;
                    source.quantity -= transfer;
                    if (source.quantity <= 0) source.Clear();

                    fromArr[fromIndex] = source;
                    toArr[toIndex] = dest;
                    SyncToSaveData();
                    EventBus.Publish(new InventoryChangedEvent());
                    return true;
                }
            }

            fromArr[fromIndex] = dest;
            toArr[toIndex] = source;

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public bool TransferToStorage(InventoryContainerType fromType, int fromIndex)
        {
            if (fromType == InventoryContainerType.StorageVault) return false;
            InventorySlot[] fromArr = GetContainer(fromType);
            if (fromIndex < 0 || fromIndex >= fromArr.Length || fromArr[fromIndex].IsEmpty) return false;

            InventorySlot source = fromArr[fromIndex];
            int leftover = source.quantity;
            int maxStack = Mathf.Max(1, source.item.maxStack);

            leftover = StackIntoContainer(_storage, source.item, leftover, maxStack);
            leftover = FillEmptySlots(_storage, source.item, leftover, maxStack);

            if (leftover == source.quantity) return false;

            if (leftover <= 0)
            {
                fromArr[fromIndex].Clear();
            }
            else
            {
                fromArr[fromIndex].quantity = leftover;
            }

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public bool TransferFromStorage(int storageIndex)
        {
            if (storageIndex < 0 || storageIndex >= _storage.Length || _storage[storageIndex].IsEmpty) return false;

            InventorySlot source = _storage[storageIndex];
            int leftover = AddItem(source.item, source.quantity);
            if (leftover == source.quantity) return false;

            if (leftover <= 0)
            {
                _storage[storageIndex].Clear();
            }
            else
            {
                _storage[storageIndex].quantity = leftover;
            }

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public bool MoveBackpackToFirstHotbarSlot(int backpackIndex)
        {
            if (backpackIndex < 0 || backpackIndex >= _backpack.Length || _backpack[backpackIndex].IsEmpty) return false;

            for (int i = 0; i < _hotbar.Length; i++)
            {
                if (_hotbar[i].IsEmpty)
                {
                    return MoveOrSwapSlot(InventoryContainerType.Backpack, backpackIndex, InventoryContainerType.Hotbar, i);
                }
            }

            return MoveOrSwapSlot(InventoryContainerType.Backpack, backpackIndex, InventoryContainerType.Hotbar, 0);
        }

        public bool UseHotbarSlot(int hotbarIndex, PlayerStats playerStats, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (hotbarIndex < 0 || hotbarIndex >= _hotbar.Length) return false;

            InventorySlot slot = _hotbar[hotbarIndex];
            if (slot.IsEmpty) return false;

            if (slot.item.category == ItemCategory.Consumable &&
                (slot.item.healAmount > 0 || slot.item.restoreStaminaAmount > 0f || slot.item.curesStatusMask != StatusEffectMask.None))
            {
                if (playerStats == null || !playerStats.IsAlive)
                {
                    statusMessage = "No puedes usar consumibles ahora.";
                    return false;
                }

                StatusEffectHandler statusHandler = playerStats.GetComponent<StatusEffectHandler>();
                int curedCount = (statusHandler != null && slot.item.curesStatusMask != StatusEffectMask.None)
                    ? statusHandler.CureEffects(slot.item.curesStatusMask)
                    : 0;
                bool healed = slot.item.healAmount > 0 && playerStats.CurrentHP < playerStats.MaxHP;
                bool staminaRestored = slot.item.restoreStaminaAmount > 0f && playerStats.CurrentSP < playerStats.MaxSP;

                if (!healed && !staminaRestored && curedCount == 0)
                {
                    statusMessage = "No es necesario usar esto ahora.";
                    return false;
                }

                if (healed) playerStats.Heal(slot.item.healAmount);
                if (staminaRestored) playerStats.RestoreStamina(slot.item.restoreStaminaAmount);

                RemoveFromSlot(InventoryContainerType.Hotbar, hotbarIndex, 1);
                statusMessage = curedCount > 0
                    ? $"Curado estado ({slot.item.displayName})"
                    : $"Usado: {slot.item.displayName}";
                return true;
            }

            if (slot.item.category == ItemCategory.Book && !string.IsNullOrEmpty(slot.item.unlockedBookId))
            {
                SetActiveCombinationBook(slot.item.unlockedBookId);
                statusMessage = $"Libro activo: {slot.item.displayName} (+50% éxito)";
                return true;
            }

            if (slot.item.category == ItemCategory.Trap && PixelFrontier.World.TrapPlacer.Instance != null)
            {
                PlayerController pc = playerStats != null ? playerStats.GetComponent<PlayerController>() : null;
                if (PixelFrontier.World.TrapPlacer.Instance.TryPlaceFromHotbar(slot.item, pc))
                {
                    RemoveFromSlot(InventoryContainerType.Hotbar, hotbarIndex, 1);
                    statusMessage = $"Colocado: {slot.item.displayName}";
                    return true;
                }
            }

            statusMessage = $"{slot.item.displayName}";
            return false;
        }

        public void SetActiveCombinationBook(string bookId)
        {
            ActiveCombinationBookId = bookId ?? string.Empty;
            EventBus.Publish(new ActiveBookChangedEvent(ActiveCombinationBookId));
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;

            SaveContainerToList(_backpack, save.inventory);
            SaveContainerToList(_hotbar, save.hotbar);
            SaveContainerToList(_storage, save.storageVault);
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            if (save == null || itemDatabase == null) return;

            LoadListToContainer(save.inventory, _backpack);
            LoadListToContainer(save.hotbar, _hotbar);
            LoadListToContainer(save.storageVault, _storage);
            EventBus.Publish(new InventoryChangedEvent());
        }

        private void SyncToSaveData()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private static int StackIntoContainer(InventorySlot[] container, ItemDataSO item, int remaining, int maxStack)
        {
            for (int i = 0; i < container.Length && remaining > 0; i++)
            {
                if (container[i].item == item && container[i].quantity < maxStack)
                {
                    int add = Mathf.Min(remaining, maxStack - container[i].quantity);
                    container[i].quantity += add;
                    remaining -= add;
                }
            }
            return remaining;
        }

        private static int FillEmptySlots(InventorySlot[] container, ItemDataSO item, int remaining, int maxStack)
        {
            for (int i = 0; i < container.Length && remaining > 0; i++)
            {
                if (container[i].IsEmpty)
                {
                    int add = Mathf.Min(remaining, maxStack);
                    container[i].item = item;
                    container[i].quantity = add;
                    remaining -= add;
                }
            }
            return remaining;
        }

        private static int RemoveFromContainer(InventorySlot[] container, ItemDataSO item, int remaining)
        {
            for (int i = 0; i < container.Length && remaining > 0; i++)
            {
                if (container[i].item == item && container[i].quantity > 0)
                {
                    int take = Mathf.Min(remaining, container[i].quantity);
                    container[i].quantity -= take;
                    remaining -= take;
                    if (container[i].quantity <= 0)
                    {
                        container[i].Clear();
                    }
                }
            }
            return remaining;
        }

        private static int CountInContainer(InventorySlot[] container, ItemDataSO item)
        {
            int total = 0;
            for (int i = 0; i < container.Length; i++)
            {
                if (container[i].item == item)
                {
                    total += container[i].quantity;
                }
            }
            return total;
        }

        private static int CountInContainerById(InventorySlot[] container, string itemId)
        {
            int total = 0;
            for (int i = 0; i < container.Length; i++)
            {
                if (!container[i].IsEmpty && container[i].item.itemId == itemId)
                {
                    total += container[i].quantity;
                }
            }
            return total;
        }

        private static void SaveContainerToList(InventorySlot[] container, List<InventorySlotSaveData> target)
        {
            target.Clear();
            for (int i = 0; i < container.Length; i++)
            {
                target.Add(new InventorySlotSaveData
                {
                    itemId = container[i].IsEmpty ? string.Empty : container[i].item.itemId,
                    quantity = container[i].IsEmpty ? 0 : container[i].quantity
                });
            }
        }

        private void LoadListToContainer(List<InventorySlotSaveData> source, InventorySlot[] container)
        {
            for (int i = 0; i < container.Length; i++)
            {
                container[i].Clear();
            }

            if (source == null) return;

            int count = Mathf.Min(source.Count, container.Length);
            for (int i = 0; i < count; i++)
            {
                InventorySlotSaveData saved = source[i];
                if (!string.IsNullOrEmpty(saved.itemId) && saved.quantity > 0)
                {
                    ItemDataSO resolved = itemDatabase.GetItemById(saved.itemId);
                    if (resolved != null)
                    {
                        container[i].item = resolved;
                        container[i].quantity = saved.quantity;
                    }
                }
            }
        }
    }
}
