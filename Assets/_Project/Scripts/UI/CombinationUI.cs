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
        [SerializeField] private Sprite scrollEmptySilhouette;

        [Header("Preview & Action")]
        [SerializeField] private UnityEngine.UI.Image resultIcon;
        [SerializeField] private UnityEngine.UI.Image resultBorderImage;
        [SerializeField] private UnityEngine.UI.Image successRateFillImage;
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

        [Header("Craftable Recipes Quick Bar")]
        [SerializeField] private TextMeshProUGUI craftableSummaryText;
        [SerializeField] private UnityEngine.UI.Button[] craftableButtons;
        [SerializeField] private UnityEngine.UI.Image[] craftableIcons;
        [SerializeField] private TextMeshProUGUI[] craftableLabels;

        private readonly ItemDataSO[] _ingredients = new ItemDataSO[3];
        private ItemDataSO _scrollItem;
        private CombinationSystem _system;
        private readonly List<InventorySlot> _pickerItems = new();
        private readonly List<CombinationRecipeSO> _craftableRecipes = new();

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

            if (craftableButtons != null)
            {
                for (int i = 0; i < craftableButtons.Length; i++)
                {
                    int idx = i;
                    if (craftableButtons[i] != null)
                    {
                        craftableButtons[i].onClick.AddListener(() => HandleCraftableRecipeClicked(idx));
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
            RefreshCraftableRecipes();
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
                        ingredientIcons[i].preserveAspect = true;
                    }
                }
            }

            if (scrollIcon != null)
            {
                bool hasScroll = _scrollItem != null;
                if (hasScroll && _scrollItem.icon != null)
                {
                    scrollIcon.enabled = true;
                    scrollIcon.sprite = _scrollItem.icon;
                    scrollIcon.color = Color.white;
                    scrollIcon.preserveAspect = true;
                }
                else
                {
                    scrollIcon.enabled = scrollEmptySilhouette != null;
                    scrollIcon.sprite = scrollEmptySilhouette;
                    scrollIcon.color = UIStylePalette.SilhouetteTint;
                    scrollIcon.preserveAspect = true;
                }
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
                if (resultBorderImage != null) resultBorderImage.color = UIStylePalette.EmptySlotBorder;
                if (successRateFillImage != null)
                {
                    successRateFillImage.fillAmount = 0f;
                }
                if (previewNameText != null) previewNameText.text = "Desconocido";
                if (successRateText != null) successRateText.text = "Éxito: --%";
                return;
            }

            if (resultIcon != null)
            {
                resultIcon.enabled = preview.ResultItem.icon != null;
                resultIcon.sprite = preview.ResultItem.icon;
                resultIcon.preserveAspect = true;
            }
            if (resultBorderImage != null)
            {
                resultBorderImage.color = UIStylePalette.GetRarityColor(preview.ResultItem.rarity);
            }
            if (successRateFillImage != null)
            {
                float ratio = Mathf.Clamp01(preview.TotalSuccessRate / 100f);
                successRateFillImage.fillAmount = ratio;
                successRateFillImage.color = preview.TotalSuccessRate >= 80
                    ? new Color(0.24f, 0.84f, 0.44f, 1f)
                    : (preview.TotalSuccessRate >= 50
                        ? new Color(0.96f, 0.74f, 0.22f, 1f)
                        : new Color(0.90f, 0.30f, 0.30f, 1f));
            }
            if (previewNameText != null)
            {
                string hex = UIStylePalette.GetRarityHex(preview.ResultItem.rarity);
                previewNameText.text = $"<b><color=#{hex}>{preview.ResultQuantity}x {preview.ResultItem.displayName}</color></b>";
            }
            if (successRateText != null)
            {
                string req = preview.MissingRequiredBook ? " (Req. Libro I)" : string.Empty;
                successRateText.text = $"Éxito: {preview.TotalSuccessRate}%{req}";
            }
        }

        public static List<CombinationRecipeSO> GetCraftableRecipes(RecipeDatabaseSO db, InventoryManager inv, string activeBookId)
        {
            var ready = new List<CombinationRecipeSO>();
            if (db == null || inv == null || db.combinationRecipes == null) return ready;

            var needed = new Dictionary<string, int>();
            for (int i = 0; i < db.combinationRecipes.Count; i++)
            {
                CombinationRecipeSO recipe = db.combinationRecipes[i];
                if (recipe == null || recipe.ingredients == null || recipe.ingredients.Length < 2 || recipe.resultItem == null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(recipe.requiredBookId) &&
                    !string.Equals(recipe.requiredBookId, activeBookId, System.StringComparison.Ordinal))
                {
                    continue;
                }

                needed.Clear();
                bool valid = true;
                for (int j = 0; j < recipe.ingredients.Length; j++)
                {
                    ItemDataSO ing = recipe.ingredients[j];
                    if (ing == null || string.IsNullOrEmpty(ing.itemId))
                    {
                        valid = false;
                        break;
                    }
                    needed.TryGetValue(ing.itemId, out int cur);
                    needed[ing.itemId] = cur + 1;
                }
                if (!valid) continue;

                foreach (KeyValuePair<string, int> kv in needed)
                {
                    if (inv.GetItemCount(kv.Key) < kv.Value)
                    {
                        valid = false;
                        break;
                    }
                }

                if (valid)
                {
                    ready.Add(recipe);
                }
            }
            return ready;
        }

        public bool TryAutoFillRecipe(CombinationRecipeSO recipe)
        {
            if (recipe == null || recipe.ingredients == null || recipe.ingredients.Length < 2)
            {
                return false;
            }

            for (int i = 0; i < _ingredients.Length; i++)
            {
                _ingredients[i] = i < recipe.ingredients.Length ? recipe.ingredients[i] : null;
            }
            RefreshSlots();
            RefreshPreview();
            return true;
        }

        private void HandleCraftableRecipeClicked(int index)
        {
            if (index < 0 || index >= _craftableRecipes.Count) return;
            if (TryAutoFillRecipe(_craftableRecipes[index]) && feedbackText != null)
            {
                feedbackText.text = $"Ingredientes cargados: {_craftableRecipes[index].resultItem.displayName}";
            }
        }

        private void RefreshCraftableRecipes()
        {
            _craftableRecipes.Clear();
            InventoryManager inv = InventoryManager.Instance;
            string activeBook = inv != null ? inv.ActiveCombinationBookId : string.Empty;
            if (recipeDatabase != null && inv != null)
            {
                _craftableRecipes.AddRange(GetCraftableRecipes(recipeDatabase, inv, activeBook));
            }

            if (craftableSummaryText != null)
            {
                craftableSummaryText.text = _craftableRecipes.Count > 0
                    ? $"Recetas listas ({_craftableRecipes.Count}) — Toca para cargar:"
                    : "Recetas listas (0) — Junta más materiales o activa un Libro.";
            }

            int btnCount = craftableButtons != null ? craftableButtons.Length : 0;
            for (int i = 0; i < btnCount; i++)
            {
                bool has = i < _craftableRecipes.Count;
                if (craftableButtons[i] != null)
                {
                    craftableButtons[i].gameObject.SetActive(has);
                }
                if (has && craftableIcons != null && i < craftableIcons.Length && craftableIcons[i] != null)
                {
                    Sprite sp = _craftableRecipes[i].resultItem != null ? _craftableRecipes[i].resultItem.icon : null;
                    craftableIcons[i].enabled = sp != null;
                    craftableIcons[i].sprite = sp;
                    craftableIcons[i].preserveAspect = true;
                }
                if (has && craftableLabels != null && i < craftableLabels.Length && craftableLabels[i] != null)
                {
                    craftableLabels[i].text = _craftableRecipes[i].resultItem.displayName;
                }
            }
        }
    }
}
