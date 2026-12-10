using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public enum DragSlotKind
    {
        Backpack = 0,
        Equipment = 1,
        StorageVault = 2,
        CraftRecipe = 3
    }

    /// <summary>
    /// Topmost DragGhost overlay controller (Canvas overrideSorting = true, sortingOrder = 999, raycastTarget = false).
    /// Renders crisp item sprite + stack count following touch/mouse smoothly above ALL panels and never gets stuck.
    /// </summary>
    public sealed class InventoryDragController : MonoBehaviour
    {
        public static InventoryDragController Instance { get; private set; }

        [SerializeField] private Image ghostIcon;
        [SerializeField] private TextMeshProUGUI ghostQuantityText;
        [SerializeField] private RectTransform ghostRect;
        [SerializeField] private Canvas rootCanvas;
        [SerializeField] private Canvas overlayCanvas;

        public bool IsDragging { get; private set; }
        public bool WasDropHandled { get; private set; }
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
            EnsureTopmostOverlayCanvas();
            HideGhost();
        }

        private void OnDisable()
        {
            EndDrag();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && IsDragging)
            {
                EndDrag();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void EnsureTopmostOverlayCanvas()
        {
            if (overlayCanvas == null) overlayCanvas = GetComponent<Canvas>();
            if (overlayCanvas == null) overlayCanvas = gameObject.AddComponent<Canvas>();
            overlayCanvas.overrideSorting = true;
            overlayCanvas.sortingOrder = 999;

            // Never intercept raycasts so underlying OnDrop handlers receive every drop cleanly!
            Graphic[] graphics = GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                if (graphics[i] != null) graphics[i].raycastTarget = false;
            }
        }

        public void BeginDrag(DragSlotKind kind, int index, ItemDataSO item, int quantity, PointerEventData eventData)
        {
            if (item == null || quantity <= 0) return;

            EnsureTopmostOverlayCanvas();

            IsDragging = true;
            WasDropHandled = false;
            SourceKind = kind;
            SourceIndex = index;
            DraggedItem = item;
            DraggedQuantity = quantity;

            if (ghostIcon != null)
            {
                ghostIcon.sprite = item.icon;
                ghostIcon.enabled = item.icon != null;
                ghostIcon.color = new Color(1f, 1f, 1f, 0.96f);
                ghostIcon.preserveAspect = true;
                ghostIcon.raycastTarget = false;
            }

            if (ghostQuantityText != null)
            {
                ghostQuantityText.text = quantity > 1 ? quantity.ToString() : string.Empty;
                ghostQuantityText.enabled = quantity > 1;
                ghostQuantityText.raycastTarget = false;
            }

            if (ghostRect != null)
            {
                ghostRect.gameObject.SetActive(true);
                ghostRect.SetAsLastSibling();
                UpdatePosition(eventData);
            }
        }

        public void MarkDropHandled()
        {
            WasDropHandled = true;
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
                ghostRect.anchoredPosition = localPoint + new Vector2(0f, 16f);
            }
        }

        public void EndDrag()
        {
            if (IsDragging)
            {
                LastDragEndFrame = Time.frameCount;
            }

            IsDragging = false;
            WasDropHandled = false;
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
            if (ghostQuantityText != null)
            {
                ghostQuantityText.text = string.Empty;
                ghostQuantityText.enabled = false;
            }
            if (ghostRect != null)
            {
                ghostRect.gameObject.SetActive(false);
            }
        }
    }
}
