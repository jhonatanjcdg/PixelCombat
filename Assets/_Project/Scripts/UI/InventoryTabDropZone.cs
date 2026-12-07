using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Drop zone attached to each of the 6 Storage Vault Tab buttons in StorageUI so players can drag
    /// any item from Backpack or another Storage tab directly onto a Storage Tab to move/stack it seamlessly.
    /// </summary>
    public sealed class InventoryTabDropZone : MonoBehaviour, IDropHandler
    {
        [SerializeField] private int tabIndex;
        [SerializeField] private StorageUI storageUI;

        public void Configure(int index, StorageUI stUI)
        {
            tabIndex = index;
            storageUI = stUI;
        }

        public void OnDrop(PointerEventData eventData)
        {
            InventoryDragController drag = InventoryDragController.Instance;
            if (drag == null || !drag.IsDragging) return;

            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;

            if (!inv.IsStorageTabUnlocked(tabIndex))
            {
                storageUI?.ShowStatusMessage($"Pestaña {tabIndex + 1} bloqueada. Desbloquéala con Oro o Gemas.");
                drag.MarkDropHandled();
                return;
            }

            if (drag.SourceKind == DragSlotKind.Backpack || drag.SourceKind == DragSlotKind.StorageVault)
            {
                InventoryContainerType srcType = drag.SourceKind == DragSlotKind.Backpack
                    ? InventoryContainerType.Backpack
                    : InventoryContainerType.StorageVault;

                if (inv.TryMoveSlotToStorageTab(srcType, drag.SourceIndex, tabIndex))
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
                    storageUI?.ShowStatusMessage($"Guardado en Pestaña {tabIndex + 1} del Baúl.");
                    storageUI?.Refresh();
                }
            }

            drag.MarkDropHandled();
        }
    }
}
