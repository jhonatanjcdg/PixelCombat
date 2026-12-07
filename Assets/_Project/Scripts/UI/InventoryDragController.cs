using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public enum DragSlotKind
    {
        Backpack = 0,
        Equipment = 1,
        StorageVault = 2
    }

    /// <summary>
    /// Singleton overlay controller that renders a crisp floating pixel-art ghost icon
    /// under the player's finger/cursor during tactile Inventory & Storage Drag & Drop.
    /// </summary>
    public sealed class InventoryDragController : MonoBehaviour
    {
        public static InventoryDragController Instance { get; private set; }

        [SerializeField] private Image ghostIcon;
        [SerializeField] private RectTransform ghostRect;
        [SerializeField] private Canvas rootCanvas;

        public bool IsDragging { get; private set; }
        public DragSlotKind SourceKind { get; private set; }
        public int SourceIndex { get; private set; }
        public ItemDataSO DraggedItem { get; private set; }
        public int DraggedQuantity { get; private set; }
        public int LastDragEndFrame { get; private set; } = -10;

        public static bool ShouldSuppressClick => Instance != null && Time.frameCount - Instance.LastDragEndFrame <= 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
            HideGhost();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void BeginDrag(DragSlotKind kind, int index, ItemDataSO item, int quantity, PointerEventData eventData)
        {
            if (item == null || quantity <= 0) return;

            IsDragging = true;
            SourceKind = kind;
            SourceIndex = index;
            DraggedItem = item;
            DraggedQuantity = quantity;

            if (ghostIcon != null)
            {
                ghostIcon.sprite = item.icon;
                ghostIcon.enabled = item.icon != null;
                ghostIcon.color = new Color(1f, 1f, 1f, 0.92f);
                ghostIcon.preserveAspect = true;
                ghostIcon.raycastTarget = false;
            }

            if (ghostRect != null)
            {
                ghostRect.gameObject.SetActive(true);
                ghostRect.SetAsLastSibling();
                UpdatePosition(eventData);
            }
        }

        public void UpdatePosition(PointerEventData eventData)
        {
            if (!IsDragging || ghostRect == null || eventData == null) return;

            RectTransform parentRect = ghostRect.parent as RectTransform;
            if (parentRect == null) return;

            Camera cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? rootCanvas.worldCamera
                : null;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, cam, out Vector2 localPoint))
            {
                ghostRect.anchoredPosition = localPoint + new Vector2(0f, 18f);
            }
        }

        public void EndDrag()
        {
            if (IsDragging)
            {
                LastDragEndFrame = Time.frameCount;
            }

            IsDragging = false;
            DraggedItem = null;
            DraggedQuantity = 0;
            HideGhost();
        }

        private void HideGhost()
        {
            if (ghostIcon != null)
            {
                ghostIcon.enabled = false;
                ghostIcon.sprite = null;
            }
            if (ghostRect != null)
            {
                ghostRect.gameObject.SetActive(false);
            }
        }
    }
}
