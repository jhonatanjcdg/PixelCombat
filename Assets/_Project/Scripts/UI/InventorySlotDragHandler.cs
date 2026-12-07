using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Attached to every Backpack, Equipment, and Storage slot button to enable smooth
    /// finger Drag & Drop between Backpack (incl. Row 1 Hotbar), Equipment, Storage, Trash,
    /// and dragging outside the InventoryPanel bounds to drop the item onto the ground (Solo & Co-op).
    /// </summary>
    public sealed class InventorySlotDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        [SerializeField] private DragSlotKind slotKind;
        [SerializeField] private int slotIndex;
        [SerializeField] private InventoryUI inventoryUI;
        [SerializeField] private StorageUI storageUI;

        public DragSlotKind SlotKind => slotKind;
        public int SlotIndex => slotIndex;

        private int ResolveGlobalSlotIndex()
        {
            if (slotKind == DragSlotKind.Backpack && inventoryUI != null)
            {
                return inventoryUI.ToGlobalBackpackIndex(slotIndex);
            }
            return slotIndex;
        }

        public void Configure(DragSlotKind kind, int index, InventoryUI invUI = null, StorageUI stUI = null)
        {
            slotKind = kind;
            slotIndex = index;
            inventoryUI = invUI;
            storageUI = stUI;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            InventoryDragController drag = EnsureDragController();
            if (drag == null) return;

            if (!TryReadSlot(out ItemDataSO item, out int qty)) return;
            drag.BeginDrag(slotKind, ResolveGlobalSlotIndex(), item, qty, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            InventoryDragController.Instance?.UpdatePosition(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            InventoryDragController drag = InventoryDragController.Instance;
            if (drag != null && drag.IsDragging && !drag.WasDropHandled &&
                slotKind == DragSlotKind.Backpack && inventoryUI != null && eventData != null)
            {
                RectTransform invRect = inventoryUI.transform as RectTransform;
                Canvas canvas = inventoryUI.GetComponentInParent<Canvas>();
                Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

                if (invRect != null && !RectTransformUtility.RectangleContainsScreenPoint(invRect, eventData.position, cam))
                {
                    inventoryUI.DropSlotToWorld(ResolveGlobalSlotIndex());
                }
            }

            drag?.EndDrag();
        }

        public void OnDrop(PointerEventData eventData)
        {
            InventoryDragController drag = InventoryDragController.Instance;
            if (drag == null || !drag.IsDragging) return;

            DragSlotKind srcKind = drag.SourceKind;
            int srcIndex = drag.SourceIndex;
            int dstIndex = ResolveGlobalSlotIndex();
            if (srcKind == slotKind && srcIndex == dstIndex)
            {
                drag.MarkDropHandled();
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            EquipmentManager eq = EquipmentManager.Instance;
            if (inv == null) return;

            bool success = false;

            if (srcKind == DragSlotKind.Backpack && slotKind == DragSlotKind.Backpack)
            {
                success = inv.MoveOrSwapSlot(InventoryContainerType.Backpack, srcIndex, InventoryContainerType.Backpack, dstIndex);
            }
            else if (srcKind == DragSlotKind.Backpack && slotKind == DragSlotKind.StorageVault)
            {
                success = inv.MoveOrSwapSlot(InventoryContainerType.Backpack, srcIndex, InventoryContainerType.StorageVault, dstIndex);
            }
            else if (srcKind == DragSlotKind.StorageVault && slotKind == DragSlotKind.Backpack)
            {
                success = inv.MoveOrSwapSlot(InventoryContainerType.StorageVault, srcIndex, InventoryContainerType.Backpack, dstIndex);
            }
            else if (srcKind == DragSlotKind.StorageVault && slotKind == DragSlotKind.StorageVault)
            {
                success = inv.MoveOrSwapSlot(InventoryContainerType.StorageVault, srcIndex, InventoryContainerType.StorageVault, dstIndex);
            }
            else if (srcKind == DragSlotKind.Backpack && slotKind == DragSlotKind.Equipment && eq != null)
            {
                InventorySlot srcSlot = inv.GetSlot(InventoryContainerType.Backpack, srcIndex);
                EquipmentSlot targetEq = (EquipmentSlot)dstIndex;
                if (targetEq == EquipmentSlot.Weapon && eq.IsSecondaryWeaponLocked)
                {
                    inventoryUI?.ShowStatusMessage("Arma Secundaria bloqueada: vence al jefe de Profundidades Ígneas.");
                    drag.MarkDropHandled();
                    return;
                }

                if (!srcSlot.IsEmpty && srcSlot.item.category == ItemCategory.Card &&
                    (targetEq == EquipmentSlot.Weapon || targetEq == EquipmentSlot.Armor))
                {
                    success = eq.TrySocketCard(inv, srcIndex, targetEq);
                    if (success && inventoryUI != null)
                    {
                        inventoryUI.ShowStatusMessage($"Carta insertada en {targetEq}.");
                    }
                }
                else
                {
                    success = eq.EquipFromInventoryToSpecificSlot(inv, InventoryContainerType.Backpack, srcIndex, targetEq);
                }
            }
            else if (srcKind == DragSlotKind.Equipment && slotKind == DragSlotKind.Backpack && eq != null)
            {
                success = eq.UnequipToSpecificSlot(inv, (EquipmentSlot)srcIndex, InventoryContainerType.Backpack, dstIndex);
            }

            drag.MarkDropHandled();

            if (success)
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
                inventoryUI?.RefreshAll();
                storageUI?.Refresh();
            }
        }

        private bool TryReadSlot(out ItemDataSO item, out int qty)
        {
            item = null;
            qty = 0;

            if (slotKind == DragSlotKind.Equipment)
            {
                EquipmentManager eq = EquipmentManager.Instance;
                item = eq != null ? eq.GetEquipped((EquipmentSlot)slotIndex) : null;
                qty = item != null ? 1 : 0;
                return item != null;
            }

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return false;

            int resolved = ResolveGlobalSlotIndex();
            if (slotKind == DragSlotKind.StorageVault && !inv.IsStorageSlotUnlocked(resolved))
            {
                return false;
            }
            if (slotKind == DragSlotKind.Backpack && !inv.IsBackpackSlotUnlocked(resolved))
            {
                return false;
            }

            InventoryContainerType cType = slotKind == DragSlotKind.StorageVault
                ? InventoryContainerType.StorageVault
                : InventoryContainerType.Backpack;
            InventorySlot slot = inv.GetSlot(cType, resolved);
            if (slot.IsEmpty) return false;

            item = slot.item;
            qty = slot.quantity;
            return true;
        }

        private InventoryDragController EnsureDragController()
        {
            if (InventoryDragController.Instance != null) return InventoryDragController.Instance;
            return FindAnyObjectByType<InventoryDragController>(FindObjectsInactive.Include);
        }
    }
}
