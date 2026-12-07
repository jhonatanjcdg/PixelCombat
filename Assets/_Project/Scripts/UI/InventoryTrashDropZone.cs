using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Drop zone on the Trash / Quick-Sell slot in InventoryUI.
    /// Dropping any Backpack or Storage item here deletes it and awards 50% of its sellPrice (min 1 Gold if sellPrice > 0).
    /// </summary>
    public sealed class InventoryTrashDropZone : MonoBehaviour, IDropHandler
    {
        [SerializeField] private InventoryUI inventoryUI;

        public void Configure(InventoryUI invUI)
        {
            inventoryUI = invUI;
        }

        public void OnDrop(PointerEventData eventData)
        {
            InventoryDragController drag = InventoryDragController.Instance;
            if (drag == null || !drag.IsDragging) return;

            drag.MarkDropHandled();

            if (drag.SourceKind == DragSlotKind.Equipment)
            {
                inventoryUI?.ShowStatusMessage("Desequipa el objeto antes de venderlo.");
                return;
            }

            inventoryUI?.QuickSellSlot(drag.SourceKind, drag.SourceIndex);
        }
    }
}
