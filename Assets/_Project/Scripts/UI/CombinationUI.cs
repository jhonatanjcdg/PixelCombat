using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class CombinationUI : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private RecipeDatabaseSO recipeDatabase;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        [Header("Ingredient Slots (3) & Scroll (1)")]
        [SerializeField] private UnityEngine.UI.Button[] ingredientButtons;
        [SerializeField] private UnityEngine.UI.Image[] ingredientIcons;
        [SerializeField] private UnityEngine.UI.Button scrollButton;
        [SerializeField] private UnityEngine.UI.Image scrollIcon;

        [Header("Preview & Action")]
        [SerializeField] private UnityEngine.UI.Image resultIcon;
        [SerializeField] private TextMeshProUGUI previewNameText;
        [SerializeField] private TextMeshProUGUI successRateText;
        [SerializeField] private TextMeshProUGUI bookStatusText;
        [SerializeField] private TextMeshProUGUI feedbackText;
        [SerializeField] private UnityEngine.UI.Button combineButton;
        [SerializeField] private UnityEngine.UI.Button clearButton;

        [Header("Inventory Picker (24)")]
        [SerializeField] private UnityEngine.UI.Button[] pickerButtons;
        [SerializeField] private UnityEngine.UI.Image[] pickerIcons;
        [SerializeField] private TextMeshProUGUI[] pickerCounts;

        private readonly ItemDataSO[] _ingredients = new ItemDataSO[3];
        private ItemDataSO _scrollItem;
        private CombinationSystem _system;
        private readonly List<InventorySlot> _pickerItems = new();

        private void Awake()
        {
            _system = new CombinationSystem(recipeDatabase);

            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (combineButton != null) combineButton.onClick.AddListener(HandleCombineClicked);
            if (clearButton != null) clearButton.onClick.AddListener(ClearSlots);
            if (scrollButton != null) scrollButton.onClick.AddListener(ClearScrollSlot);

            if (ingredientButtons != null)
            {
                for (int i = 0; i < ingredientButtons.Length; i++)
                {
                    int idx = i;
                    if (ingredientButtons[i] != null)
                    {
                        ingredientButtons[i].onClick.AddListener(() => ClearIngredientSlot(idx));
                    }
                }
            }

            if (pickerButtons != null)
            {
                for (int i = 0; i < pickerButtons.Length; i++)
                {
                    int idx = i;
                    if (pickerButtons[i] != null)
                    {
                        pickerButtons[i].onClick.AddListener(() => PickFromInventory(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (_system == null && recipeDatabase != null) _system = new CombinationSystem(recipeDatabase);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<ActiveBookChangedEvent>(OnBookChanged);
            RefreshAll();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<ActiveBookChangedEvent>(OnBookChanged);
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshAll();
        private void OnBookChanged(ActiveBookChangedEvent evt) => RefreshPreview();

        public void RefreshAll()
        {
            RefreshPicker();
            RefreshSlots();
            RefreshPreview();
        }

        public void ClearSlots()
        {
            for (int i = 0; i < _ingredients.Length; i++) _ingredients[i] = null;
            _scrollItem = null;
            RefreshSlots();
            RefreshPreview();
        }

        private void ClearIngredientSlot(int idx)
        {
            if (idx >= 0 && idx < _ingredients.Length)
            {
                _ingredients[idx] = null;
                RefreshSlots();
                RefreshPreview();
            }
        }

        private void ClearScrollSlot()
        {
            _scrollItem = null;
            RefreshSlots();
            RefreshPreview();
        }

        private void PickFromInventory(int pickerIndex)
        {
            if (pickerIndex < 0 || pickerIndex >= _pickerItems.Count) return;
            ItemDataSO chosen = _pickerItems[pickerIndex].item;
            if (chosen == null) return;

            if (chosen.category == ItemCategory.Scroll)
            {
                _scrollItem = chosen;
                RefreshSlots();
                RefreshPreview();
                return;
            }

            if (chosen.category == ItemCategory.Book && !string.IsNullOrEmpty(chosen.unlockedBookId))
            {
                InventoryManager.Instance?.SetActiveCombinationBook(chosen.unlockedBookId);
                RefreshPreview();
                return;
            }

            for (int i = 0; i < _ingredients.Length; i++)
            {
                if (_ingredients[i] == null)
                {
                    _ingredients[i] = chosen;
                    RefreshSlots();
                    RefreshPreview();
                    return;
                }
            }
        }

        private void HandleCombineClicked()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null || _system == null) return;

            CombinationAttemptResult result = _system.TryCombine(
                inv,
                _ingredients,
                _scrollItem,
                inv.ActiveCombinationBookId);

            if (feedbackText != null)
            {
                feedbackText.text = result.Message;
            }

            if (result.Executed)
            {
                ClearSlots();
                GameManager.Instance?.SaveGame();
            }
        }

        private void RefreshPicker()
        {
            _pickerItems.Clear();
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                InventorySlot[] backpack = inv.GetContainer(InventoryContainerType.Backpack);
                for (int i = 0; i < backpack.Length; i++)
                {
                    if (!backpack[i].IsEmpty) _pickerItems.Add(backpack[i]);
                }

                InventorySlot[] hotbar = inv.GetContainer(InventoryContainerType.Hotbar);
                for (int i = 0; i < hotbar.Length; i++)
                {
                    if (!hotbar[i].IsEmpty) _pickerItems.Add(hotbar[i]);
                }
            }

            int count = pickerButtons != null ? pickerButtons.Length : 0;
            for (int i = 0; i < count; i++)
            {
                bool has = i < _pickerItems.Count;
                if (pickerIcons != null && i < pickerIcons.Length && pickerIcons[i] != null)
                {
                    pickerIcons[i].enabled = has && _pickerItems[i].item.icon != null;
                    pickerIcons[i].sprite = has ? _pickerItems[i].item.icon : null;
                }
                if (pickerCounts != null && i < pickerCounts.Length && pickerCounts[i] != null)
                {
                    pickerCounts[i].text = has ? _pickerItems[i].quantity.ToString() : string.Empty;
                }
            }
        }

        private void RefreshSlots()
        {
            if (ingredientIcons != null)
            {
                for (int i = 0; i < ingredientIcons.Length && i < _ingredients.Length; i++)
                {
                    if (ingredientIcons[i] != null)
                    {
                        bool has = _ingredients[i] != null;
                        ingredientIcons[i].enabled = has && _ingredients[i].icon != null;
                        ingredientIcons[i].sprite = has ? _ingredients[i].icon : null;
                    }
                }
            }

            if (scrollIcon != null)
            {
                bool hasScroll = _scrollItem != null;
                scrollIcon.enabled = hasScroll && _scrollItem.icon != null;
                scrollIcon.sprite = hasScroll ? _scrollItem.icon : null;
            }
        }

        private void RefreshPreview()
        {
            string activeBook = InventoryManager.Instance != null ? InventoryManager.Instance.ActiveCombinationBookId : string.Empty;
            if (bookStatusText != null)
            {
                bookStatusText.text = string.IsNullOrEmpty(activeBook)
                    ? "Libro: Inactivo"
                    : "Libro I Activo (+50%)";
            }

            if (_system == null) return;
            bool hasScroll = _scrollItem != null;
            CombinationPreview preview = _system.Preview(_ingredients, hasScroll, activeBook);

            if (!preview.IsKnown)
            {
                if (resultIcon != null) resultIcon.enabled = false;
                if (previewNameText != null) previewNameText.text = "Desconocido";
                if (successRateText != null) successRateText.text = "Éxito: --%";
                return;
            }

            if (resultIcon != null)
            {
                resultIcon.enabled = preview.ResultItem.icon != null;
                resultIcon.sprite = preview.ResultItem.icon;
            }
            if (previewNameText != null)
            {
                previewNameText.text = $"{preview.ResultQuantity}x {preview.ResultItem.displayName}";
            }
            if (successRateText != null)
            {
                string req = preview.MissingRequiredBook ? " (Requiere Libro I)" : string.Empty;
                successRateText.text = $"Éxito: {preview.TotalSuccessRate}%{req}";
            }
        }
    }
}
