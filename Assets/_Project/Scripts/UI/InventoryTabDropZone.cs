using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Drop zone attached to each of the 6 Backpack Tab buttons so players can drag any item
    /// directly onto a Backpack Tab to move/stack it seamlessly into that tab.
    /// </summary>
    public sealed class InventoryTabDropZone : MonoBehaviour, IDropHandler
    {
        [SerializeField] private int tabIndex;
        [SerializeField] private InventoryUI inventoryUI;

        public void Configure(int index, InventoryUI invUI)
        {
            tabIndex = index;
            inventoryUI = invUI;
        }

        public void OnDrop(PointerEventData eventData)
        {
            InventoryDragController drag = InventoryDragController.Instance;
            if (drag == null || !drag.IsDragging) return;

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;

            if (!inv.IsBackpackTabUnlocked(tabIndex))
            {
                inventoryUI?.ShowStatusMessage($"Pestaña {tabIndex + 1} bloqueada. Tócala para desbloquear.");
                drag.MarkDropHandled();
                return;
            }

            if (drag.SourceKind == DragSlotKind.Backpack || drag.SourceKind == DragSlotKind.StorageVault)
            {
                InventoryContainerType srcType = drag.SourceKind == DragSlotKind.Backpack
                    ? InventoryContainerType.Backpack
                    : InventoryContainerType.StorageVault;

                if (inv.TryMoveSlotToBackpackTab(srcType, drag.SourceIndex, tabIndex))
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                    inventoryUI?.ShowStatusMessage($"Movido a Pestaña {tabIndex + 1}.");
                    inventoryUI?.RefreshAll();
                }
            }

            drag.MarkDropHandled();
        }
    }
}
