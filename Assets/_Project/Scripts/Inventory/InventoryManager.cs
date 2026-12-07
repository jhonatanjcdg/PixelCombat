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
        public const int BackpackTabCount = 6;
        public const int BackpackSlotsPerTab = 25;
        public const int InitialUnlockedBackpackTabs = 2;
        public const int BackpackSize = BackpackTabCount * BackpackSlotsPerTab; // 150 total slots across 6 tabs
        public const int HotbarSize = 5;
        public const int StorageSize = 48;
        public const int InitialUnlockedStorageSlots = 24;
        public const int StorageExpansionStep = 6;

        private static readonly int[] StorageExpansionGoldCosts = { 200, 350, 500, 700 };
        private static readonly int[] StorageExpansionGemCosts = { 10, 15, 20, 25 };
        private static readonly int[] BackpackTabUnlockGoldCosts = { 150, 300, 500, 800 };
        private static readonly int[] BackpackTabUnlockGemCosts = { 6, 10, 15, 22 };

        public static InventoryManager Instance { get; private set; }

        [SerializeField] private ItemDatabaseSO itemDatabase;

        private readonly InventorySlot[] _backpack = new InventorySlot[BackpackSize];
        private readonly InventorySlot[] _hotbar = new InventorySlot[HotbarSize];
        private readonly InventorySlot[] _storage = new InventorySlot[StorageSize];

        public ItemDatabaseSO ItemDatabase => itemDatabase;
        public string ActiveCombinationBookId { get; private set; } = string.Empty;
        public int SelectedHotbarIndex { get; private set; } = 0;
        public int UnlockedStorageSlots { get; private set; } = InitialUnlockedStorageSlots;
        public bool CanExpandStorage => UnlockedStorageSlots < StorageSize;
        public int UnlockedBackpackTabs { get; private set; } = InitialUnlockedBackpackTabs;
        public int UnlockedBackpackSlotCount => Mathf.Clamp(UnlockedBackpackTabs, InitialUnlockedBackpackTabs, BackpackTabCount) * BackpackSlotsPerTab;
        public bool CanUnlockMoreBackpackTabs => UnlockedBackpackTabs < BackpackTabCount;

        public bool IsBackpackTabUnlocked(int tabIndex)
        {
            return tabIndex >= 0 && tabIndex < UnlockedBackpackTabs && tabIndex < BackpackTabCount;
        }

        public bool IsBackpackSlotUnlocked(int globalSlotIndex)
        {
            return globalSlotIndex >= 0 && globalSlotIndex < UnlockedBackpackSlotCount && globalSlotIndex < _backpack.Length;
        }

        public bool GetNextBackpackTabUnlockCost(out int goldCost, out int gemCost)
        {
            if (!CanUnlockMoreBackpackTabs)
            {
                goldCost = 0;
                gemCost = 0;
                return false;
            }
            int tier = Mathf.Clamp(UnlockedBackpackTabs - InitialUnlockedBackpackTabs, 0, BackpackTabUnlockGoldCosts.Length - 1);
            goldCost = BackpackTabUnlockGoldCosts[tier];
            gemCost = BackpackTabUnlockGemCosts[tier];
            return true;
        }

        public bool TryUnlockNextBackpackTabWithGold(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextBackpackTabUnlockCost(out int goldCost, out _))
            {
                statusMessage = "Todas las 6 pestañas de mochila ya están desbloqueadas.";
                return false;
            }
            if (save == null || save.gold < goldCost)
            {
                statusMessage = $"Necesitas {goldCost} de Oro para desbloquear la Pestaña {UnlockedBackpackTabs + 1}.";
                return false;
            }

            save.gold -= goldCost;
            UnlockedBackpackTabs = Mathf.Min(BackpackTabCount, UnlockedBackpackTabs + 1);
            save.unlockedBackpackTabs = UnlockedBackpackTabs;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"¡Pestaña de Mochila #{UnlockedBackpackTabs} desbloqueada! ({UnlockedBackpackSlotCount} ranuras)";
            return true;
        }

        public bool TryUnlockNextBackpackTabWithGems(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextBackpackTabUnlockCost(out _, out int gemCost))
            {
                statusMessage = "Todas las 6 pestañas de mochila ya están desbloqueadas.";
                return false;
            }
            if (save == null || save.gems < gemCost)
            {
                statusMessage = $"Necesitas {gemCost} Gemas para desbloquear la Pestaña {UnlockedBackpackTabs + 1}.";
                return false;
            }

            save.gems -= gemCost;
            UnlockedBackpackTabs = Mathf.Min(BackpackTabCount, UnlockedBackpackTabs + 1);
            save.unlockedBackpackTabs = UnlockedBackpackTabs;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"¡Pestaña de Mochila #{UnlockedBackpackTabs} desbloqueada! ({UnlockedBackpackSlotCount} ranuras)";
            return true;
        }

        public bool TryMoveSlotToBackpackTab(InventoryContainerType fromType, int fromIndex, int targetTabIndex)
        {
            if (!IsBackpackTabUnlocked(targetTabIndex)) return false;
            InventorySlot[] fromArr = GetContainer(fromType);
            if (fromIndex < 0 || fromIndex >= fromArr.Length || fromArr[fromIndex].IsEmpty) return false;
            if (fromType == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(fromIndex)) return false;

            int tabStart = targetTabIndex * BackpackSlotsPerTab;
            int tabEnd = Mathf.Min(_backpack.Length, tabStart + BackpackSlotsPerTab);
            if (fromType == InventoryContainerType.Backpack && fromIndex >= tabStart && fromIndex < tabEnd)
            {
                return false;
            }

            InventorySlot source = fromArr[fromIndex];
            int remaining = source.quantity;
            int maxStack = Mathf.Max(1, source.item.maxStack);

            // 1. Merge into matching stacks inside target tab
            for (int i = tabStart; i < tabEnd && remaining > 0; i++)
            {
                if (!_backpack[i].IsEmpty &&
                    (_backpack[i].item == source.item || (!string.IsNullOrEmpty(source.item.itemId) && _backpack[i].item.itemId == source.item.itemId)) &&
                    _backpack[i].quantity < maxStack)
                {
                    int add = Mathf.Min(remaining, maxStack - _backpack[i].quantity);
                    _backpack[i].quantity += add;
                    remaining -= add;
                }
            }

            // 2. Fill empty slots inside target tab
            for (int i = tabStart; i < tabEnd && remaining > 0; i++)
            {
                if (_backpack[i].IsEmpty)
                {
                    int add = Mathf.Min(remaining, maxStack);
                    _backpack[i] = new InventorySlot { item = source.item, quantity = add };
                    remaining -= add;
                }
            }

            if (remaining == source.quantity) return false;

            if (remaining <= 0) fromArr[fromIndex].Clear();
            else fromArr[fromIndex].quantity = remaining;

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public void SelectHotbarSlot(int index)
        {
            SelectedHotbarIndex = Mathf.Clamp(index, 0, HotbarSize - 1);
            EventBus.Publish(new InventoryChangedEvent());
        }

        public ItemDataSO GetActiveHotbarItem()
        {
            return GetLinkedHotbarSlot(SelectedHotbarIndex).item;
        }

        public void GetActiveToolInfo(out ToolType toolType, out int toolTier)
        {
            ItemDataSO hand = GetActiveHotbarItem();
            if (hand != null && hand.toolType != ToolType.None && hand.toolTier > 0)
            {
                toolType = hand.toolType;
                toolTier = hand.toolTier;
                return;
            }

            ItemDataSO eqTool = EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquipped(EquipmentSlot.Tool) : null;
            if (eqTool != null && eqTool.toolType != ToolType.None && eqTool.toolTier > 0)
            {
                toolType = eqTool.toolType;
                toolTier = eqTool.toolTier;
                return;
            }

            toolType = ToolType.None;
            toolTier = 0;
        }

        public bool GetNextSingleStorageSlotCost(out int goldCost, out int gemCost)
        {
            if (!CanExpandStorage)
            {
                goldCost = 0;
                gemCost = 0;
                return false;
            }

            int extraUnlocked = Mathf.Max(0, UnlockedStorageSlots - InitialUnlockedStorageSlots);
            goldCost = 40 + (extraUnlocked * 15);
            gemCost = 2 + (extraUnlocked / 4);
            return true;
        }

        public bool TryUnlockSingleStorageSlotWithGold(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextSingleStorageSlotCost(out int goldCost, out _))
            {
                statusMessage = "El Baúl ya está al máximo (48 ranuras).";
                return false;
            }

            if (save == null || save.gold < goldCost)
            {
                statusMessage = $"Necesitas {goldCost} de Oro para desbloquear +1 ranura.";
                return false;
            }

            save.gold -= goldCost;
            UnlockedStorageSlots = Mathf.Min(StorageSize, UnlockedStorageSlots + 1);
            save.unlockedStorageSlots = UnlockedStorageSlots;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"¡Ranura #{UnlockedStorageSlots} desbloqueada! ({UnlockedStorageSlots}/{StorageSize})";
            return true;
        }

        public bool TryUnlockSingleStorageSlotWithGems(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextSingleStorageSlotCost(out _, out int gemCost))
            {
                statusMessage = "El Baúl ya está al máximo (48 ranuras).";
                return false;
            }

            if (save == null || save.gems < gemCost)
            {
                statusMessage = $"Necesitas {gemCost} Gemas para desbloquear +1 ranura.";
                return false;
            }

            save.gems -= gemCost;
            UnlockedStorageSlots = Mathf.Min(StorageSize, UnlockedStorageSlots + 1);
            save.unlockedStorageSlots = UnlockedStorageSlots;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"¡Ranura #{UnlockedStorageSlots} desbloqueada! ({UnlockedStorageSlots}/{StorageSize})";
            return true;
        }

        public bool TrySplitSlotHalf(InventoryContainerType container, int slotIndex, out int targetSlotIndex)
        {
            targetSlotIndex = -1;
            InventorySlot[] arr = GetContainer(container);
            if (slotIndex < 0 || slotIndex >= arr.Length) return false;
            if (container == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(slotIndex)) return false;

            InventorySlot source = arr[slotIndex];
            if (source.IsEmpty || source.quantity <= 1) return false;

            int limit = container == InventoryContainerType.StorageVault
                ? Mathf.Min(UnlockedStorageSlots, arr.Length)
                : (container == InventoryContainerType.Backpack ? Mathf.Min(UnlockedBackpackSlotCount, arr.Length) : arr.Length);

            int searchStart = 0;
            int searchEnd = limit;
            if (container == InventoryContainerType.Backpack)
            {
                // Prefer placing the split half in the same backpack tab first, then any unlocked tab
                int tab = slotIndex / BackpackSlotsPerTab;
                int tabStart = tab * BackpackSlotsPerTab;
                int tabEnd = Mathf.Min(limit, tabStart + BackpackSlotsPerTab);
                for (int i = tabStart; i < tabEnd; i++)
                {
                    if (arr[i].IsEmpty) { targetSlotIndex = i; break; }
                }
            }

            for (int i = searchStart; i < searchEnd && targetSlotIndex < 0; i++)
            {
                if (arr[i].IsEmpty)
                {
                    targetSlotIndex = i;
                    break;
                }
            }

            if (targetSlotIndex < 0) return false;

            int splitQty = source.quantity / 2;
            source.quantity -= splitQty;
            arr[slotIndex] = source;
            arr[targetSlotIndex] = new InventorySlot { item = source.item, quantity = splitQty };

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public bool TryDropSlotToWorld(
            InventoryContainerType container,
            int slotIndex,
            Vector3 dropPosition,
            int facingDir,
            out ItemDataSO droppedItem,
            out int droppedQuantity)
        {
            droppedItem = null;
            droppedQuantity = 0;

            InventorySlot[] arr = GetContainer(container);
            if (slotIndex < 0 || slotIndex >= arr.Length || arr[slotIndex].IsEmpty) return false;
            if (container == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(slotIndex)) return false;

            droppedItem = arr[slotIndex].item;
            droppedQuantity = arr[slotIndex].quantity;
            arr[slotIndex].Clear();

            SyncToSaveData();
            EventBus.Publish(new InventoryChangedEvent());

            float dir = facingDir >= 0 ? 1f : -1f;
            Vector2 launchVel = new(dir * 2.6f, 3.6f);

            if (CoopRuntimeBridge.IsCoopSessionActive &&
                CoopRuntimeBridge.OnCoopRequestDropItem != null &&
                CoopRuntimeBridge.OnCoopRequestDropItem(droppedItem.itemId, droppedQuantity, dropPosition, launchVel))
            {
                return true;
            }

            PixelFrontier.World.PickupItem.SpawnDynamicDrop(
                droppedItem, droppedQuantity, dropPosition, launchVel, isLocalDropper: true, networkDropId: 0);
            return true;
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
                MigrateLegacyHotbarIntoBackpack();
            }
        }

        private void OnEnable()
        {
            CoopRuntimeBridge.OnApplyNetworkItemDropped = HandleNetworkItemDropped;
            CoopRuntimeBridge.OnApplyNetworkItemDropClaimed = HandleNetworkItemDropClaimed;
        }

        private void OnDisable()
        {
            if (CoopRuntimeBridge.OnApplyNetworkItemDropped == HandleNetworkItemDropped) CoopRuntimeBridge.OnApplyNetworkItemDropped = null;
            if (CoopRuntimeBridge.OnApplyNetworkItemDropClaimed == HandleNetworkItemDropClaimed) CoopRuntimeBridge.OnApplyNetworkItemDropClaimed = null;
        }

        private void HandleNetworkItemDropped(int dropId, string itemId, int quantity, Vector3 pos, Vector2 vel, bool isLocalDropper)
        {
            if (itemDatabase == null || string.IsNullOrEmpty(itemId) || quantity <= 0) return;
            ItemDataSO resolved = itemDatabase.GetItemById(itemId);
            if (resolved == null) return;
            PixelFrontier.World.PickupItem.SpawnDynamicDrop(resolved, quantity, pos, vel, isLocalDropper, dropId);
        }

        private void HandleNetworkItemDropClaimed(int dropId)
        {
            PixelFrontier.World.PickupItem.DespawnNetworkDrop(dropId);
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
            UnlockedStorageSlots = InitialUnlockedStorageSlots;
            UnlockedBackpackTabs = InitialUnlockedBackpackTabs;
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

        public bool IsStorageSlotUnlocked(int storageIndex)
        {
            return storageIndex >= 0 && storageIndex < UnlockedStorageSlots && storageIndex < _storage.Length;
        }

        public bool GetNextStorageExpansionCost(out int goldCost, out int gemCost)
        {
            if (!CanExpandStorage)
            {
                goldCost = 0;
                gemCost = 0;
                return false;
            }

            int tier = Mathf.Clamp((UnlockedStorageSlots - InitialUnlockedStorageSlots) / StorageExpansionStep, 0, StorageExpansionGoldCosts.Length - 1);
            goldCost = StorageExpansionGoldCosts[tier];
            gemCost = StorageExpansionGemCosts[tier];
            return true;
        }

        public bool TryExpandStorageWithGold(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextStorageExpansionCost(out int goldCost, out _))
            {
                statusMessage = "El Baúl ya está al máximo (48 ranuras).";
                return false;
            }

            if (save == null || save.gold < goldCost)
            {
                statusMessage = $"Necesitas {goldCost} de Oro para +6 ranuras.";
                return false;
            }

            save.gold -= goldCost;
            UnlockedStorageSlots = Mathf.Min(StorageSize, UnlockedStorageSlots + StorageExpansionStep);
            save.unlockedStorageSlots = UnlockedStorageSlots;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"Baúl ampliado a {UnlockedStorageSlots}/{StorageSize} ranuras.";
            return true;
        }

        public bool TryExpandStorageWithGems(PlayerSaveData save, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (!GetNextStorageExpansionCost(out _, out int gemCost))
            {
                statusMessage = "El Baúl ya está al máximo (48 ranuras).";
                return false;
            }

            if (save == null || save.gems < gemCost)
            {
                statusMessage = $"Necesitas {gemCost} Gemas para +6 ranuras.";
                return false;
            }

            save.gems -= gemCost;
            UnlockedStorageSlots = Mathf.Min(StorageSize, UnlockedStorageSlots + StorageExpansionStep);
            save.unlockedStorageSlots = UnlockedStorageSlots;
            SyncAndPersist(save);
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            EventBus.Publish(new InventoryChangedEvent());
            statusMessage = $"Baúl ampliado a {UnlockedStorageSlots}/{StorageSize} ranuras.";
            return true;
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

        /// <summary>
        /// v0.6.3: Row 1 of Backpack (indices 0..4) is automatically linked to the HUD Hotbar (1..5).
        /// Falls back to legacy _hotbar[i] only if Backpack[i] is empty and legacy _hotbar[i] has an item.
        /// </summary>
        public InventorySlot GetLinkedHotbarSlot(int hotbarIndex)
        {
            if (hotbarIndex < 0 || hotbarIndex >= HotbarSize) return default;
            if (!_backpack[hotbarIndex].IsEmpty) return _backpack[hotbarIndex];
            return _hotbar[hotbarIndex];
        }

        /// <summary>
        /// Migrates legacy v0.6.2 saves that stored items in save.hotbar directly into Backpack so nothing is lost.
        /// </summary>
        public void MigrateLegacyHotbarIntoBackpack()
        {
            bool changed = false;
            for (int i = 0; i < _hotbar.Length; i++)
            {
                if (_hotbar[i].IsEmpty) continue;
                InventorySlot legacy = _hotbar[i];
                _hotbar[i].Clear();

                if (_backpack[i].IsEmpty)
                {
                    _backpack[i] = legacy;
                }
                else
                {
                    int rem = StackIntoContainer(_backpack, legacy.item, legacy.quantity, Mathf.Max(1, legacy.item.maxStack), _backpack.Length);
                    rem = FillEmptySlots(_backpack, legacy.item, rem, Mathf.Max(1, legacy.item.maxStack), _backpack.Length);
                    if (rem > 0)
                    {
                        _hotbar[i] = new InventorySlot { item = legacy.item, quantity = rem };
                    }
                }
                changed = true;
            }

            if (changed)
            {
                SyncToSaveData();
                EventBus.Publish(new InventoryChangedEvent());
            }
        }

        public int AddItem(ItemDataSO item, int quantity)
        {
            if (item == null || quantity <= 0) return quantity;

            int remaining = quantity;
            int maxStack = Mathf.Max(1, item.maxStack);

            // 1. Stack into existing matching slots in unlocked Backpack tabs (Row 1 = Hotbar included), then legacy Hotbar.
            int unlockedBp = Mathf.Min(UnlockedBackpackSlotCount, _backpack.Length);
            remaining = StackIntoContainer(_backpack, item, remaining, maxStack, unlockedBp);
            remaining = StackIntoContainer(_hotbar, item, remaining, maxStack, _hotbar.Length);

            // 2. Place into empty slots in unlocked Backpack tabs (filling Row 1 first).
            remaining = FillEmptySlots(_backpack, item, remaining, maxStack, unlockedBp);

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

        public bool SetSlotDirect(InventoryContainerType type, int index, ItemDataSO item, int quantity)
        {
            InventorySlot[] arr = GetContainer(type);
            if (index < 0 || index >= arr.Length) return false;
            if (type == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(index)) return false;

            if (item == null || quantity <= 0)
            {
                arr[index].Clear();
            }
            else
            {
                arr[index] = new InventorySlot { item = item, quantity = quantity };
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

            if (fromType == InventoryContainerType.Backpack && !IsBackpackSlotUnlocked(fromIndex))
            {
                return false;
            }

            if (toType == InventoryContainerType.Backpack && !IsBackpackSlotUnlocked(toIndex))
            {
                return false;
            }

            if (fromType == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(fromIndex))
            {
                return false;
            }

            if (toType == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(toIndex))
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

            // Merge stacks if same item (by reference or itemId) and destination has room.
            bool sameItem = !dest.IsEmpty && (dest.item == source.item ||
                (!string.IsNullOrEmpty(source.item.itemId) && dest.item.itemId == source.item.itemId));
            if (sameItem)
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
            int unlockedLimit = Mathf.Clamp(UnlockedStorageSlots, 0, _storage.Length);

            leftover = StackIntoContainer(_storage, source.item, leftover, maxStack, unlockedLimit);
            leftover = FillEmptySlots(_storage, source.item, leftover, maxStack, unlockedLimit);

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
            if (!IsStorageSlotUnlocked(storageIndex) || _storage[storageIndex].IsEmpty) return false;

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

        public static int CalculateQuickSellPayout(ItemDataSO item, int quantity)
        {
            if (item == null || quantity <= 0 || item.sellPrice <= 0) return 0;
            int unitPayout = Mathf.Max(1, Mathf.FloorToInt(item.sellPrice * 0.5f));
            return unitPayout * quantity;
        }

        public bool TryTrashOrQuickSellSlot(
            InventoryContainerType container,
            int index,
            PlayerSaveData save,
            out int goldEarned,
            out ItemDataSO soldItem,
            out int soldQuantity)
        {
            goldEarned = 0;
            soldItem = null;
            soldQuantity = 0;

            InventorySlot[] arr = GetContainer(container);
            if (index < 0 || index >= arr.Length || arr[index].IsEmpty)
            {
                return false;
            }

            if (container == InventoryContainerType.StorageVault && !IsStorageSlotUnlocked(index))
            {
                return false;
            }

            soldItem = arr[index].item;
            soldQuantity = arr[index].quantity;
            goldEarned = CalculateQuickSellPayout(soldItem, soldQuantity);

            arr[index].Clear();
            if (save != null && goldEarned > 0)
            {
                save.gold += goldEarned;
            }

            SyncAndPersist(save);
            EventBus.Publish(new InventoryChangedEvent());
            return true;
        }

        public bool MoveBackpackToFirstHotbarSlot(int backpackIndex)
        {
            if (backpackIndex < 0 || backpackIndex >= _backpack.Length || _backpack[backpackIndex].IsEmpty) return false;
            if (backpackIndex < HotbarSize) return true; // Already in Row 1 (Hotbar)!

            for (int i = 0; i < HotbarSize; i++)
            {
                if (_backpack[i].IsEmpty)
                {
                    return MoveOrSwapSlot(InventoryContainerType.Backpack, backpackIndex, InventoryContainerType.Backpack, i);
                }
            }

            return MoveOrSwapSlot(InventoryContainerType.Backpack, backpackIndex, InventoryContainerType.Backpack, 0);
        }

        public bool UseHotbarSlot(int hotbarIndex, PlayerStats playerStats, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (hotbarIndex < 0 || hotbarIndex >= HotbarSize) return false;

            InventoryContainerType sourceContainer = !_backpack[hotbarIndex].IsEmpty
                ? InventoryContainerType.Backpack
                : InventoryContainerType.Hotbar;
            InventorySlot slot = sourceContainer == InventoryContainerType.Backpack
                ? _backpack[hotbarIndex]
                : _hotbar[hotbarIndex];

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
                int mpAmount = Mathf.RoundToInt(slot.item.restoreStaminaAmount);
                bool manaRestored = mpAmount > 0 && playerStats.CurrentMP < playerStats.MaxMP;

                if (!healed && !manaRestored && curedCount == 0)
                {
                    statusMessage = "No es necesario usar esto ahora.";
                    return false;
                }

                if (healed) playerStats.Heal(slot.item.healAmount);
                if (manaRestored) playerStats.RestoreMana(mpAmount);

                RemoveFromSlot(sourceContainer, hotbarIndex, 1);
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
                    RemoveFromSlot(sourceContainer, hotbarIndex, 1);
                    statusMessage = $"Colocado: {slot.item.displayName}";
                    return true;
                }
            }

            if (slot.item.category == ItemCategory.Weapon || slot.item.category == ItemCategory.Tool)
            {
                string tierInfo = slot.item.toolTier > 0 ? $" (Tier {slot.item.toolTier})" : string.Empty;
                statusMessage = $"En mano: {slot.item.displayName}{tierInfo}";
                return true;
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
            save.unlockedStorageSlots = UnlockedStorageSlots;
            save.unlockedBackpackTabs = UnlockedBackpackTabs;
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            if (save == null || itemDatabase == null) return;

            UnlockedStorageSlots = save.unlockedStorageSlots >= InitialUnlockedStorageSlots
                ? Mathf.Clamp(save.unlockedStorageSlots, InitialUnlockedStorageSlots, StorageSize)
                : InitialUnlockedStorageSlots;

            UnlockedBackpackTabs = save.unlockedBackpackTabs >= InitialUnlockedBackpackTabs
                ? Mathf.Clamp(save.unlockedBackpackTabs, InitialUnlockedBackpackTabs, BackpackTabCount)
                : InitialUnlockedBackpackTabs;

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

        private void SyncAndPersist(PlayerSaveData save)
        {
            if (save != null)
            {
                SaveToPlayerData(save);
                if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData == save)
                {
                    GameManager.Instance.SaveGame();
                }
            }
            else
            {
                SyncToSaveData();
            }
        }

        private static int StackIntoContainer(InventorySlot[] container, ItemDataSO item, int remaining, int maxStack, int limit)
        {
            int count = Mathf.Min(limit, container.Length);
            for (int i = 0; i < count && remaining > 0; i++)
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

        private static int FillEmptySlots(InventorySlot[] container, ItemDataSO item, int remaining, int maxStack, int limit)
        {
            int count = Mathf.Min(limit, container.Length);
            for (int i = 0; i < count && remaining > 0; i++)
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
