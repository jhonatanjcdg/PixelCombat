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

        [Header("Full Scrollable Recipe Book (v0.7.0)")]
        [SerializeField] private Transform recipeBookContent;
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private TMP_FontAsset sharedFont;

        private readonly ItemDataSO[] _ingredients = new ItemDataSO[3];
        private ItemDataSO _scrollItem;
        private CombinationSystem _system;
        private readonly List<InventorySlot> _pickerItems = new();
        private readonly List<CombinationRecipeSO> _craftableRecipes = new();
        private readonly List<GameObject> _spawnedRecipeRows = new();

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

            RebuildFullRecipeBook(inv, activeBook);
        }

        private void RebuildFullRecipeBook(InventoryManager inv, string activeBook)
        {
            for (int i = 0; i < _spawnedRecipeRows.Count; i++)
            {
                if (_spawnedRecipeRows[i] != null) Destroy(_spawnedRecipeRows[i]);
            }
            _spawnedRecipeRows.Clear();

            if (recipeBookContent == null || recipeDatabase == null || recipeDatabase.combinationRecipes == null) return;

            var readyList = new List<CombinationRecipeSO>();
            var lockedList = new List<CombinationRecipeSO>();
            var readySet = new HashSet<CombinationRecipeSO>(_craftableRecipes);

            for (int i = 0; i < recipeDatabase.combinationRecipes.Count; i++)
            {
                CombinationRecipeSO rec = recipeDatabase.combinationRecipes[i];
                if (rec == null || rec.resultItem == null || rec.ingredients == null || rec.ingredients.Length < 2) continue;
                if (readySet.Contains(rec)) readyList.Add(rec);
                else lockedList.Add(rec);
            }

            if (craftableSummaryText != null)
            {
                int total = readyList.Count + lockedList.Count;
                craftableSummaryText.text = $"RECETARIO COMPLETO ({readyList.Count} listas / {total} totales) — Verdes listas para cargar en 1 clic:";
            }

            for (int i = 0; i < readyList.Count; i++) BuildRecipeBookRow(readyList[i], true, inv, activeBook, i);
            for (int i = 0; i < lockedList.Count; i++) BuildRecipeBookRow(lockedList[i], false, inv, activeBook, readyList.Count + i);
        }

        private void BuildRecipeBookRow(CombinationRecipeSO recipe, bool isReady, InventoryManager inv, string activeBook, int idx)
        {
            var row = new GameObject($"RecipeRow_{idx}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.LayoutElement));
            row.transform.SetParent(recipeBookContent, false);

            var bg = row.GetComponent<UnityEngine.UI.Image>();
            bg.color = isReady ? new Color(0.10f, 0.25f, 0.17f, 0.98f) : new Color(0.11f, 0.13f, 0.20f, 0.95f);

            var le = row.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 52f; le.minHeight = 52f;

            var hlg = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 4, 4);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;

            // Result icon
            var resBox = new GameObject("ResIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.LayoutElement));
            resBox.transform.SetParent(row.transform, false);
            var resImg = resBox.GetComponent<UnityEngine.UI.Image>();
            resImg.sprite = recipe.resultItem.icon;
            resImg.preserveAspect = true;
            resImg.enabled = recipe.resultItem.icon != null;
            var resLe = resBox.GetComponent<UnityEngine.UI.LayoutElement>();
            resLe.preferredWidth = 38f; resLe.minWidth = 38f; resLe.preferredHeight = 38f;

            // Result name + book tag
            var nameGo = new GameObject("ResName", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(UnityEngine.UI.LayoutElement));
            nameGo.transform.SetParent(row.transform, false);
            var nTmp = nameGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) nTmp.font = sharedFont;
            string hex = UIStylePalette.GetRarityHex(recipe.resultItem.rarity);
            bool needsBook = !string.IsNullOrEmpty(recipe.requiredBookId) &&
                             !string.Equals(recipe.requiredBookId, activeBook, System.StringComparison.Ordinal);
            string bookTag = needsBook ? " <color=#FF8888>[Libro]</color>" : string.Empty;
            nTmp.text = $"<b><color=#{hex}>{recipe.resultItem.displayName}</color></b>{bookTag}\n<size=12><color=#A8BAD6>{recipe.baseSuccessRate}% base</color></size>";
            nTmp.fontSize = 14.5f;
            nTmp.alignment = TextAlignmentOptions.MidlineLeft;
            nTmp.overflowMode = TextOverflowModes.Truncate;
            var nameLe = nameGo.GetComponent<UnityEngine.UI.LayoutElement>();
            nameLe.preferredWidth = 228f; nameLe.minWidth = 200f; nameLe.preferredHeight = 42f;

            // Group ingredients by itemId to show exact have/need with each ingredient's pixel icon!
            var grouped = new List<(ItemDataSO item, int need)>();
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                ItemDataSO ing = recipe.ingredients[i];
                if (ing == null) continue;
                int existingIdx = -1;
                for (int g = 0; g < grouped.Count; g++)
                {
                    if (grouped[g].item.itemId == ing.itemId) { existingIdx = g; break; }
                }
                if (existingIdx >= 0) grouped[existingIdx] = (grouped[existingIdx].item, grouped[existingIdx].need + 1);
                else grouped.Add((ing, 1));
            }

            // Ingredients strip (flexible width)
            var ingStrip = new GameObject("Ingredients", typeof(RectTransform), typeof(UnityEngine.UI.HorizontalLayoutGroup), typeof(UnityEngine.UI.LayoutElement));
            ingStrip.transform.SetParent(row.transform, false);
            var isHlg = ingStrip.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            isHlg.spacing = 10f; isHlg.childAlignment = TextAnchor.MiddleLeft;
            isHlg.childControlWidth = false; isHlg.childControlHeight = false;
            var isLe = ingStrip.GetComponent<UnityEngine.UI.LayoutElement>();
            isLe.flexibleWidth = 1f; isLe.preferredHeight = 40f;

            for (int g = 0; g < grouped.Count; g++)
            {
                ItemDataSO ing = grouped[g].item;
                int need = grouped[g].need;
                int have = inv != null ? inv.GetItemCount(ing.itemId) : 0;
                bool enough = have >= need;

                var chip = new GameObject($"Ing_{g}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                chip.transform.SetParent(ingStrip.transform, false);
                chip.GetComponent<RectTransform>().sizeDelta = new Vector2(104f, 34f);
                chip.GetComponent<UnityEngine.UI.Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.90f);

                var icGo = new GameObject("Ic", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                icGo.transform.SetParent(chip.transform, false);
                var ir = icGo.GetComponent<RectTransform>();
                ir.anchorMin = new Vector2(0f, 0.5f); ir.anchorMax = new Vector2(0f, 0.5f); ir.pivot = new Vector2(0f, 0.5f);
                ir.anchoredPosition = new Vector2(5f, 0f); ir.sizeDelta = new Vector2(26f, 26f);
                var icImg = icGo.GetComponent<UnityEngine.UI.Image>();
                icImg.sprite = ing.icon; icImg.preserveAspect = true; icImg.enabled = ing.icon != null;

                var cntGo = new GameObject("Cnt", typeof(RectTransform), typeof(TextMeshProUGUI));
                cntGo.transform.SetParent(chip.transform, false);
                var cr = cntGo.GetComponent<RectTransform>();
                cr.anchorMin = new Vector2(0f, 0f); cr.anchorMax = new Vector2(1f, 1f);
                cr.offsetMin = new Vector2(34f, 0f); cr.offsetMax = new Vector2(-4f, 0f);
                var cTmp = cntGo.GetComponent<TextMeshProUGUI>();
                if (sharedFont != null) cTmp.font = sharedFont;
                cTmp.text = $"{have}/{need}";
                cTmp.fontSize = 14.5f;
                cTmp.fontStyle = FontStyles.Bold;
                cTmp.alignment = TextAlignmentOptions.MidlineLeft;
                cTmp.color = enough ? new Color(0.42f, 0.95f, 0.60f, 1f) : new Color(1f, 0.44f, 0.44f, 1f);
            }

            // Quick-load button on right
            var btnGo = new GameObject("LoadBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.LayoutElement));
            btnGo.transform.SetParent(row.transform, false);
            var btnImg = btnGo.GetComponent<UnityEngine.UI.Image>();
            btnImg.color = isReady ? new Color(0.16f, 0.58f, 0.34f, 1f) : new Color(0.20f, 0.22f, 0.30f, 0.85f);
            var btnLe = btnGo.GetComponent<UnityEngine.UI.LayoutElement>();
            btnLe.preferredWidth = 104f; btnLe.minWidth = 104f; btnLe.preferredHeight = 38f;

            var btn = btnGo.GetComponent<UnityEngine.UI.Button>();
            btn.interactable = isReady;
            CombinationRecipeSO captured = recipe;
            btn.onClick.AddListener(() =>
            {
                if (TryAutoFillRecipe(captured) && feedbackText != null)
                {
                    feedbackText.text = $"Ingredientes cargados: {captured.resultItem.displayName}";
                }
            });

            var lblGo = new GameObject("Lbl", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            var lTmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) lTmp.font = sharedFont;
            lTmp.text = isReady ? "CARGAR" : "FALTAN";
            lTmp.fontSize = 14f; lTmp.fontStyle = FontStyles.Bold;
            lTmp.alignment = TextAlignmentOptions.Center;
            lTmp.color = isReady ? Color.white : new Color(0.68f, 0.72f, 0.82f, 0.9f);

            _spawnedRecipeRows.Add(row);
        }
    }
}
