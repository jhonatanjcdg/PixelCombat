using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Pixel Survival Game 2 style Direct Creation Table ("MESA DE CREACIÓN"):
    /// - Left block: compact vertical Equipment column + Trash/Close buttons + 5x5 Backpack grid.
    /// - Right block: 5 icon category tabs (active green, inactive wood/orange),
    ///   5x4 parchment icon grid (bright if craftable, dimmed if missing materials),
    ///   and compact bottom crafting strip with ingredient counters (x/y) + direct green CREAR button (100% success).
    /// </summary>
    public sealed class CombinationUI : MonoBehaviour
    {
        private enum CreationCategory
        {
            WeaponsAndTools = 0,
            ArmorAndHelmets = 1,
            ShieldsAndRings = 2,
            PotionsAndTraps = 3,
            MaterialsAndMisc = 4
        }

        [Header("Data & Preserved References")]
        [SerializeField] private RecipeDatabaseSO recipeDatabase;
        [SerializeField] private Button closeButton;

        [Header("Legacy Serialized Fields (Preserved for Scene Compatibility)")]
        [SerializeField] private Button[] ingredientButtons;
        [SerializeField] private Image[] ingredientIcons;
        [SerializeField] private Button scrollButton;
        [SerializeField] private Image scrollIcon;
        [SerializeField] private Sprite scrollEmptySilhouette;
        [SerializeField] private Image resultIcon;
        [SerializeField] private Image resultBorderImage;
        [SerializeField] private Image successRateFillImage;
        [SerializeField] private TextMeshProUGUI previewNameText;
        [SerializeField] private TextMeshProUGUI successRateText;
        [SerializeField] private TextMeshProUGUI bookStatusText;
        [SerializeField] private TextMeshProUGUI feedbackText;
        [SerializeField] private Button combineButton;
        [SerializeField] private Button clearButton;
        [SerializeField] private Button[] pickerButtons;
        [SerializeField] private Image[] pickerIcons;
        [SerializeField] private TextMeshProUGUI[] pickerCounts;
        [SerializeField] private TextMeshProUGUI craftableSummaryText;
        [SerializeField] private Button[] craftableButtons;
        [SerializeField] private Image[] craftableIcons;
        [SerializeField] private TextMeshProUGUI[] craftableLabels;
        [SerializeField] private Transform recipeBookContent;
        [SerializeField] private TMP_InputField searchInputField;
        [SerializeField] private Button filterToggleButton;
        [SerializeField] private TextMeshProUGUI filterToggleLabel;

        [Header("Theme Assets")]
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private Sprite greenButtonSprite;
        [SerializeField] private Sprite mutedButtonSprite;
        [SerializeField] private Sprite chipBgSprite;
        [SerializeField] private TMP_FontAsset sharedFont;

        private CombinationSystem _system;
        private CreationCategory _activeCategory = CreationCategory.WeaponsAndTools;
        private CombinationRecipeSO _selectedRecipe;
        private bool _builtLayout;
        private bool _trashMode;

        // Runtime UI references
        private readonly Button[] _equipButtons = new Button[7];
        private readonly Image[] _equipIcons = new Image[7];
        private readonly Button[] _backpackButtons = new Button[25];
        private readonly Image[] _backpackIcons = new Image[25];
        private readonly TextMeshProUGUI[] _backpackCounts = new TextMeshProUGUI[25];

        private readonly Button[] _categoryTabs = new Button[5];
        private readonly Image[] _categoryTabBgs = new Image[5];
        private readonly Image[] _categoryTabIcons = new Image[5];

        private readonly List<Button> _recipeSlots = new();
        private readonly List<Image> _recipeSlotBgs = new();
        private readonly List<Image> _recipeSlotIcons = new();
        private readonly List<CombinationRecipeSO> _slotRecipes = new();
        private readonly Dictionary<CombinationRecipeSO, List<(ItemDataSO item, int need)>> _groupedIngredientsCache = new();
        private readonly Dictionary<CombinationRecipeSO, bool> _craftableCache = new();

        private string _searchQuery = string.Empty;
        private bool _readyOnlyFilter;
        private TMP_InputField _runtimeSearchInput;
        private Button _runtimeFilterButton;
        private TextMeshProUGUI _runtimeFilterLabel;
        private TextMeshProUGUI _recipeCountText;
        private ScrollRect _recipeScrollRect;
        private RectTransform _recipeGridContent;

        private Image _selectedResultIcon;
        private TextMeshProUGUI _selectedNameText;
        private Transform _ingredientsRow;
        private Button _directCraftButton;
        private Image _directCraftBg;
        private TextMeshProUGUI _directCraftLabel;
        private TextMeshProUGUI _statusBannerText;
        private Button _trashToggleBtn;
        private Image _trashToggleBg;
        private readonly List<GameObject> _ingredientChips = new();
        private readonly List<CombinationRecipeSO> _categoryRecipes = new();
        private RectTransform _recipePreview;
        private GridLayoutGroup _craftGrid;
        private Sprite _trashIcon;
        private Sprite[] _equipSilhouettes;

        private void Awake()
        {
            _system = new CombinationSystem(recipeDatabase);
            ResolveSharedAssets();
            BuildCreationTableLayout();
            UIStyleToolkit.ApplyUniformModalTheme(this);
        }

        private void OnEnable()
        {
            if (_system == null && recipeDatabase != null) _system = new CombinationSystem(recipeDatabase);
            _trashMode = false;
            UIModalManager.Instance?.NotifyModalEnabled(gameObject);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<EquipmentChangedEvent>(OnEquipmentChanged);
            EventBus.Subscribe<ActiveBookChangedEvent>(OnBookChanged);
            RefreshAll();
        }

        private void OnDisable()
        {
            InventoryDragController.Instance?.EndDrag();
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EquipmentChangedEvent>(OnEquipmentChanged);
            EventBus.Unsubscribe<ActiveBookChangedEvent>(OnBookChanged);
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshAll();
        private void OnEquipmentChanged(EquipmentChangedEvent evt) => RefreshEquipmentColumn();
        private void OnBookChanged(ActiveBookChangedEvent evt) => RefreshAll();

        private void ResolveSharedAssets()
        {
            if (sharedFont == null)
            {
                var anyTmp = GetComponentInChildren<TextMeshProUGUI>(true);
                if (anyTmp != null) sharedFont = anyTmp.font;
            }
            if (cardFrameSprite == null)
            {
                var anyImg = GetComponent<Image>();
                if (anyImg != null) cardFrameSprite = anyImg.sprite;
            }
            var invUi = FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
            if (invUi != null)
            {
                _equipSilhouettes = invUi.GetEquipSilhouettes();
                var icon = invUi.transform.Find("DetailBar/TrashSellZone/TrashIcon")?.GetComponent<Image>();
                if (icon != null) _trashIcon = icon.sprite;
            }
        }

        private void BuildCreationTableLayout()
        {
            if (_builtLayout) return;
            _builtLayout = true;

            // Remove all old combination-era children (MAT 1/2/3, Scroll, Limpiar, Search, etc.)
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var legacy = transform.GetChild(i).gameObject;
                legacy.SetActive(false);
                if (Application.isPlaying) Destroy(legacy);
                else DestroyImmediate(legacy);
            }

            var rootRt = GetComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(960f, 500f);
            var rootImg = GetComponent<Image>();
            if (rootImg != null) UIStyleToolkit.ApplySlicedSprite(rootImg, cardFrameSprite, UIStyleToolkit.WoodOuterBg, 1.25f);

            // Inner dark wood plate
            var innerPlate = CreatePanel("InnerWoodPlate", transform, UIStyleToolkit.WoodInnerBg, cardFrameSprite);
            var innerRt = innerPlate.GetComponent<RectTransform>();
            StretchFull(innerRt, 8f, 8f);

            // Header bar
            var header = CreateEmpty("Header", innerPlate.transform);
            var hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -6f);
            hRt.sizeDelta = new Vector2(-20f, 38f);

            var titleTmp = CreateText("Title", header.transform, "MESA DE CREACIÓN", 24f, FontStyles.Bold, UIStyleToolkit.GoldHeaderText, TextAlignmentOptions.MidlineLeft);
            var tRt = titleTmp.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.45f, 1f);
            tRt.offsetMin = new Vector2(6f, 0f);
            tRt.offsetMax = Vector2.zero;

            _statusBannerText = CreateText("StatusBanner", header.transform, "Selecciona una receta", 17f, FontStyles.Normal, UIStyleToolkit.ParchmentBright, TextAlignmentOptions.MidlineRight);
            var sbRt = _statusBannerText.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.45f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.offsetMin = Vector2.zero;
            sbRt.offsetMax = new Vector2(-58f, 0f);

            closeButton = UIStyleToolkit.CreateStyledButton(
                "CloseXBtn", header.transform, mutedButtonSprite != null ? mutedButtonSprite : cardFrameSprite,
                new Color32(180, 36, 36, 255), "X", sharedFont, 18f, out _);
            var closeRt = (RectTransform)closeButton.transform;
            closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-2f, 0f);
            closeRt.sizeDelta = new Vector2(44f, 38f);
            closeButton.onClick.AddListener(() =>
            {
                if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
                else gameObject.SetActive(false);
            });

            // Main body container (below header)
            var body = CreateEmpty("Body", innerPlate.transform);
            var bRt = body.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.offsetMin = new Vector2(10f, 10f);
            bRt.offsetMax = new Vector2(-10f, -48f);

            BuildLeftBackpackBlock(body.transform);
            BuildRightCreationBlock(body.transform);
        }

        private void BuildLeftBackpackBlock(Transform parent)
        {
            var leftBlock = CreatePanel("LeftBlock", parent, UIStyleToolkit.WoodCardBg, cardFrameSprite);
            var lbRt = leftBlock.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(0.49f, 1f);
            lbRt.offsetMin = Vector2.zero;
            lbRt.offsetMax = new Vector2(-4f, 0f);

            var backpackTitle = CreateText("BackpackHeader", leftBlock.transform, "MOCHILA Y EQUIPO", 19f,
                FontStyles.Bold, UIStyleToolkit.GoldHeaderText, TextAlignmentOptions.MidlineLeft);
            var titleRt = backpackTitle.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = Vector2.one;
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -8f);
            titleRt.sizeDelta = new Vector2(-24f, 24f);

            // Narrow equipment and discard controls beside the backpack.
            var equipCol = CreateEmpty("EquipAndActions", leftBlock.transform);
            var ecRt = equipCol.GetComponent<RectTransform>();
            ecRt.anchorMin = new Vector2(0f, 0f);
            ecRt.anchorMax = new Vector2(0f, 1f);
            ecRt.pivot = new Vector2(0f, 0.5f);
            ecRt.anchoredPosition = new Vector2(10f, -13f);
            ecRt.sizeDelta = new Vector2(56f, -48f);

            for (int i = 0; i < 7; i++)
            {
                int slotIdx = i;
                var slotGo = UIStyleToolkit.CreateSquareSlot(
                    $"Equip_{i}", equipCol.transform, 44f, cardFrameSprite, sharedFont,
                    out Button btn, out Image iconImg, out TextMeshProUGUI cntTmp, UIStyleToolkit.ParchmentSlotBg);
                var sRt = slotGo.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0.5f, 1f);
                sRt.anchorMax = new Vector2(0.5f, 1f);
                sRt.pivot = new Vector2(0.5f, 1f);
                sRt.anchoredPosition = new Vector2(0f, -i * 49f);
                if (cntTmp != null) cntTmp.gameObject.SetActive(false);

                _equipButtons[i] = btn;
                _equipIcons[i] = iconImg;
                btn.gameObject.AddComponent<InventorySlotDragHandler>().Configure(DragSlotKind.Equipment, i);
                btn.onClick.AddListener(() => HandleEquipClicked(slotIdx));
            }

            _trashToggleBtn = UIStyleToolkit.CreateStyledButton(
                "TrashBtn", equipCol.transform, mutedButtonSprite != null ? mutedButtonSprite : cardFrameSprite,
                new Color32(0xB8, 0x4A, 0x1E, 0xFF), _trashIcon != null ? "" : "TIRAR", sharedFont, 12f, out _);
            var trRt = _trashToggleBtn.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0.5f, 0f);
            trRt.anchorMax = new Vector2(0.5f, 0f);
            trRt.pivot = new Vector2(0.5f, 0f);
            trRt.anchoredPosition = Vector2.zero;
            trRt.sizeDelta = new Vector2(56f, 34f);
            _trashToggleBg = _trashToggleBtn.GetComponent<Image>();
            _trashToggleBtn.onClick.AddListener(ToggleTrashMode);
            if (_trashIcon != null)
            {
                var trashIcon = new GameObject("TrashIcon", typeof(RectTransform), typeof(Image));
                trashIcon.transform.SetParent(_trashToggleBtn.transform, false);
                StretchFull((RectTransform)trashIcon.transform, 6f, 4f);
                var image = trashIcon.GetComponent<Image>();
                image.sprite = _trashIcon;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            BindDragEvent(_trashToggleBtn.gameObject.AddComponent<EventTrigger>(), EventTriggerType.Drop, _ =>
            {
                var drag = InventoryDragController.Instance;
                if (drag == null || !drag.IsDragging) return;
                drag.MarkDropHandled();
                if (drag.SourceKind == DragSlotKind.Backpack) DiscardBackpackSlot(drag.SourceIndex);
                else if (drag.SourceKind == DragSlotKind.Equipment && _statusBannerText != null)
                    _statusBannerText.text = "Mueve el equipo a la mochila antes de descartarlo.";
            });

            // 5x5 Backpack Grid
            var bpContainer = CreateEmpty("BackpackGrid", leftBlock.transform);
            var bpRt = bpContainer.GetComponent<RectTransform>();
            bpRt.anchorMin = new Vector2(0f, 0f);
            bpRt.anchorMax = new Vector2(1f, 1f);
            bpRt.offsetMin = new Vector2(76f, 12f);
            bpRt.offsetMax = new Vector2(-12f, -38f);

            var grid = bpContainer.AddComponent<GridLayoutGroup>();
            grid.spacing = new Vector2(6f, 6f);
            grid.cellSize = (bpRt.rect.size - grid.spacing * 4f) / 5f;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperLeft;

            for (int i = 0; i < 25; i++)
            {
                int slotIdx = i;
                UIStyleToolkit.CreateSquareSlot(
                    $"Bag_{i}", bpContainer.transform, 64f, cardFrameSprite, sharedFont,
                    out Button btn, out Image iconImg, out TextMeshProUGUI cntTmp, UIStyleToolkit.ParchmentSlotBg);
                if (cntTmp != null) cntTmp.fontSize = 12.5f;
                _backpackButtons[i] = btn;
                _backpackIcons[i] = iconImg;
                _backpackCounts[i] = cntTmp;
                btn.gameObject.AddComponent<InventorySlotDragHandler>().Configure(DragSlotKind.Backpack, i);
                btn.onClick.AddListener(() => HandleBackpackSlotClicked(slotIdx));
            }
        }

        private void BuildRightCreationBlock(Transform parent)
        {
            var rightBlock = CreatePanel("RightCreationBlock", parent, UIStyleToolkit.WoodCardBg, cardFrameSprite);
            var rbRt = rightBlock.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0.49f, 0f);
            rbRt.anchorMax = new Vector2(1f, 1f);
            rbRt.offsetMin = new Vector2(4f, 0f);
            rbRt.offsetMax = Vector2.zero;

            // Top Row: 5 Category Icon Tabs
            var tabsRow = CreateEmpty("CategoryTabs", rightBlock.transform);
            var tabsRt = tabsRow.GetComponent<RectTransform>();
            tabsRt.anchorMin = new Vector2(0f, 1f);
            tabsRt.anchorMax = new Vector2(1f, 1f);
            tabsRt.pivot = new Vector2(0.5f, 1f);
            tabsRt.anchoredPosition = new Vector2(0f, -8f);
            tabsRt.sizeDelta = new Vector2(-24f, 48f);

            var tabsHlg = tabsRow.AddComponent<HorizontalLayoutGroup>();
            tabsHlg.spacing = 6f;
            tabsHlg.childControlWidth = true;
            tabsHlg.childControlHeight = true;
            tabsHlg.childForceExpandWidth = true;
            tabsHlg.childForceExpandHeight = true;

            for (int i = 0; i < 5; i++)
            {
                int catIdx = i;
                var tabGo = new GameObject($"CatTab_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                tabGo.transform.SetParent(tabsRow.transform, false);
                var bg = tabGo.GetComponent<Image>();
                UIStyleToolkit.ApplySlicedSprite(bg, cardFrameSprite, UIStyleToolkit.TabWoodInactiveTint, 1.2f);
                var btn = tabGo.GetComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => SelectCategory((CreationCategory)catIdx));

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(tabGo.transform, false);
                var icRt = iconGo.GetComponent<RectTransform>();
                StretchFull(icRt, 8f, 7f);
                var icImg = iconGo.GetComponent<Image>();
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                icImg.sprite = ResolveCategoryTabIcon((CreationCategory)i);
                icImg.enabled = icImg.sprite != null;

                _categoryTabs[i] = btn;
                _categoryTabBgs[i] = bg;
                _categoryTabIcons[i] = icImg;
            }

            // Compact filter & search bar (search, ready-only toggle, and dynamic recipe count X/Y)
            var filterBar = CreateEmpty("FilterBar", rightBlock.transform);
            var fbRt = filterBar.GetComponent<RectTransform>();
            fbRt.anchorMin = new Vector2(0f, 1f);
            fbRt.anchorMax = new Vector2(1f, 1f);
            fbRt.pivot = new Vector2(0.5f, 1f);
            fbRt.anchoredPosition = new Vector2(0f, -62f);
            fbRt.sizeDelta = new Vector2(-24f, 28f);

            var searchGo = CreatePanel("SearchBox", filterBar.transform, new Color(0.11f, 0.14f, 0.21f, 0.95f), cardFrameSprite);
            var sRt = searchGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.56f, 1f);
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = new Vector2(-4f, 0f);

            var placeholderTmp = CreateText("Placeholder", searchGo.transform, "Buscar receta o material...", 12f, FontStyles.Italic, new Color(0.70f, 0.78f, 0.88f, 0.75f), TextAlignmentOptions.MidlineLeft);
            StretchFull(placeholderTmp.rectTransform, 8f, 2f);
            var inputTextTmp = CreateText("Text", searchGo.transform, string.Empty, 12f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
            StretchFull(inputTextTmp.rectTransform, 8f, 2f);
            _runtimeSearchInput = searchGo.AddComponent<TMP_InputField>();
            _runtimeSearchInput.textViewport = sRt;
            _runtimeSearchInput.textComponent = inputTextTmp;
            _runtimeSearchInput.placeholder = placeholderTmp;
            _runtimeSearchInput.onValueChanged.AddListener(q =>
            {
                _searchQuery = q != null ? q.Trim() : string.Empty;
                RefreshCategoryView();
                RefreshSelectedRecipeBar();
            });

            _runtimeFilterButton = UIStyleToolkit.CreateStyledButton(
                "ReadyFilterBtn", filterBar.transform, mutedButtonSprite != null ? mutedButtonSprite : cardFrameSprite,
                UIStyleToolkit.TabWoodInactiveTint, "Todas", sharedFont, 12f, out _runtimeFilterLabel);
            var rfRt = (RectTransform)_runtimeFilterButton.transform;
            rfRt.anchorMin = new Vector2(0.56f, 0f);
            rfRt.anchorMax = new Vector2(0.80f, 1f);
            rfRt.offsetMin = new Vector2(2f, 0f);
            rfRt.offsetMax = new Vector2(-2f, 0f);
            _runtimeFilterButton.onClick.AddListener(() =>
            {
                _readyOnlyFilter = !_readyOnlyFilter;
                if (_runtimeFilterLabel != null)
                {
                    _runtimeFilterLabel.text = _readyOnlyFilter ? "Listas" : "Todas";
                }
                RefreshCategoryView();
                RefreshSelectedRecipeBar();
            });

            _recipeCountText = CreateText("RecipeCount", filterBar.transform, "0/0", 12f, FontStyles.Bold, UIStyleToolkit.GoldHeaderText, TextAlignmentOptions.MidlineRight);
            var rcRt = _recipeCountText.rectTransform;
            rcRt.anchorMin = new Vector2(0.80f, 0f);
            rcRt.anchorMax = new Vector2(1f, 1f);
            rcRt.offsetMin = Vector2.zero;
            rcRt.offsetMax = new Vector2(-2f, 0f);

            // Middle: Scrollable 5-column Craftable Items Visual Icon Grid (supports all 25+ recipes per category)
            var scrollGo = new GameObject("CraftScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(rightBlock.transform, false);
            var scrollBg = scrollGo.GetComponent<Image>();
            scrollBg.color = new Color(0f, 0f, 0f, 0.08f);
            var scRt = scrollGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(12f, 116f);
            scRt.offsetMax = new Vector2(-12f, -94f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpRt = viewportGo.GetComponent<RectTransform>();
            StretchFull(vpRt, 0f, 0f);

            var gridGo = CreateEmpty("CraftGridContent", viewportGo.transform);
            _recipeGridContent = gridGo.GetComponent<RectTransform>();
            _recipeGridContent.anchorMin = new Vector2(0f, 1f);
            _recipeGridContent.anchorMax = new Vector2(1f, 1f);
            _recipeGridContent.pivot = new Vector2(0.5f, 1f);
            _recipeGridContent.anchoredPosition = Vector2.zero;
            _recipeGridContent.sizeDelta = new Vector2(0f, 200f);

            var grid = gridGo.AddComponent<GridLayoutGroup>();
            _craftGrid = grid;
            grid.spacing = new Vector2(6f, 6f);
            float colWidth = Mathf.Max(52f, (scRt.rect.width - grid.spacing.x * 4f) / 5f);
            grid.cellSize = new Vector2(colWidth, 64f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperLeft;

            var fitter = gridGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _recipeScrollRect = scrollGo.GetComponent<ScrollRect>();
            _recipeScrollRect.viewport = vpRt;
            _recipeScrollRect.content = _recipeGridContent;
            _recipeScrollRect.horizontal = false;
            _recipeScrollRect.vertical = true;
            _recipeScrollRect.scrollSensitivity = 28f;
            _recipeScrollRect.movementType = ScrollRect.MovementType.Clamped;

            EnsureRecipeSlotCount(25);

            // Bottom Strip: HorizontalLayoutGroup with Left (Name + 3 Ingredient Chips) & Right (Green CREAR Button)
            var bottomBar = CreatePanel("CraftDetailBar", rightBlock.transform, UIStyleToolkit.WoodInnerBg, cardFrameSprite);
            var bbRt = bottomBar.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 0f);
            bbRt.pivot = new Vector2(0.5f, 0f);
            bbRt.anchoredPosition = new Vector2(0f, 8f);
            bbRt.sizeDelta = new Vector2(-24f, 100f);

            var bbHlg = bottomBar.AddComponent<HorizontalLayoutGroup>();
            bbHlg.padding = new RectOffset(8, 8, 6, 6);
            bbHlg.spacing = 8f;
            bbHlg.childAlignment = TextAnchor.MiddleLeft;
            bbHlg.childControlWidth = true;
            bbHlg.childControlHeight = true;
            bbHlg.childForceExpandWidth = false;
            bbHlg.childForceExpandHeight = false;

            // Left info container (Name on top, Ingredients row below)
            var leftInfo = CreateEmpty("CraftInfoCol", bottomBar.transform);
            var liLe = leftInfo.AddComponent<LayoutElement>();
            liLe.minWidth = liLe.preferredWidth = 0f;
            liLe.flexibleWidth = 1f;
            liLe.preferredHeight = liLe.minHeight = 88f;
            var liVlg = leftInfo.AddComponent<VerticalLayoutGroup>();
            liVlg.spacing = 2f;
            liVlg.childAlignment = TextAnchor.UpperLeft;
            liVlg.childControlWidth = true;
            liVlg.childControlHeight = true;
            liVlg.childForceExpandWidth = true;
            liVlg.childForceExpandHeight = false;

            // Short categories have room for a larger preview of the selected result.
            var preview = CreatePanel("RecipePreview", rightBlock.transform, UIStyleToolkit.WoodCardBg, cardFrameSprite);
            _recipePreview = (RectTransform)preview.transform;
            _recipePreview.anchorMin = Vector2.zero;
            _recipePreview.anchorMax = Vector2.one;
            _recipePreview.offsetMin = new Vector2(12f, 116f);
            var previewIcon = new GameObject("ResultIcon", typeof(RectTransform), typeof(Image));
            previewIcon.transform.SetParent(preview.transform, false);
            StretchFull((RectTransform)previewIcon.transform, 20f, 20f);
            _selectedResultIcon = previewIcon.GetComponent<Image>();
            _selectedResultIcon.preserveAspect = true;
            _selectedResultIcon.raycastTarget = false;
            preview.SetActive(false);

            _selectedNameText = CreateText("SelectedName", leftInfo.transform, "Selecciona un objeto", 14f, FontStyles.Bold, UIStyleToolkit.GoldHeaderText, TextAlignmentOptions.MidlineLeft);
            _selectedNameText.textWrappingMode = TextWrappingModes.Normal;
            _selectedNameText.enableAutoSizing = true;
            _selectedNameText.fontSizeMin = 10f;
            _selectedNameText.fontSizeMax = 16f;
            var snLe = _selectedNameText.gameObject.AddComponent<LayoutElement>();
            snLe.minWidth = snLe.preferredWidth = 0f;
            snLe.preferredHeight = snLe.minHeight = 44f;

            // Ingredients horizontal row (3 compact chips max, never overlapping CREAR)
            var ingRow = CreateEmpty("IngredientsRow", leftInfo.transform);
            _ingredientsRow = ingRow.transform;
            var irLe = ingRow.AddComponent<LayoutElement>();
            irLe.preferredHeight = 42f;
            irLe.minHeight = 42f;
            var irHlg = ingRow.AddComponent<HorizontalLayoutGroup>();
            irHlg.spacing = 8f;
            irHlg.childAlignment = TextAnchor.MiddleLeft;
            irHlg.childControlWidth = true;
            irHlg.childControlHeight = true;
            irHlg.childForceExpandWidth = false;
            irHlg.childForceExpandHeight = false;

            // Direct green CREAR button cleanly separated on the right
            _directCraftButton = UIStyleToolkit.CreateStyledButton(
                "DirectCraftBtn", bottomBar.transform, greenButtonSprite != null ? greenButtonSprite : cardFrameSprite,
                UIStyleToolkit.ReadyGreenTint, "CREAR", sharedFont, 14f, out _directCraftLabel);
            if (_directCraftLabel != null) _directCraftLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var dcLe = _directCraftButton.gameObject.AddComponent<LayoutElement>();
            dcLe.preferredWidth = 104f;
            dcLe.minWidth = 104f;
            dcLe.preferredHeight = 60f;
            dcLe.minHeight = 60f;
            _directCraftBg = _directCraftButton.GetComponent<Image>();
            _directCraftButton.onClick.AddListener(HandleDirectCraftClicked);
            BindDragEvent(_directCraftButton.gameObject.AddComponent<EventTrigger>(), EventTriggerType.Drop, _ =>
            {
                var drag = InventoryDragController.Instance;
                if (drag == null || !drag.IsDragging || drag.SourceKind != DragSlotKind.CraftRecipe) return;
                drag.MarkDropHandled();
                int index = drag.SourceIndex;
                if (index < 0 || index >= _slotRecipes.Count || _slotRecipes[index] == null
                    || _slotRecipes[index].resultItem != drag.DraggedItem) return;
                _selectedRecipe = _slotRecipes[index];
                if (CanCraftRecipe(InventoryManager.Instance, _selectedRecipe)) HandleDirectCraftClicked();
                else
                {
                    RefreshCategoryView();
                    RefreshSelectedRecipeBar();
                    if (_statusBannerText != null) _statusBannerText.text = "Faltan materiales para esta receta.";
                }
            });
        }

        private static void BindDragEvent(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            trigger.triggers.Add(entry);
        }

        private void MatchDraggedIngredient(CombinationRecipeSO recipe)
        {
            var drag = InventoryDragController.Instance;
            if (drag == null || !drag.IsDragging || drag.SourceKind != DragSlotKind.Backpack || recipe == null) return;
            drag.MarkDropHandled();
            if (recipe.ingredients == null || Array.IndexOf(recipe.ingredients, drag.DraggedItem) < 0)
            {
                if (_statusBannerText != null) _statusBannerText.text = "Este material no forma parte de la receta.";
                return;
            }

            _selectedRecipe = recipe;
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
            if (_statusBannerText != null) _statusBannerText.text = UIPlatformHints.FormatInteractPrompt("Material reconocido. Pulsa CREAR para confirmar.");
        }

        private Sprite ResolveCategoryTabIcon(CreationCategory cat)
        {
            if (recipeDatabase == null || recipeDatabase.combinationRecipes == null) return null;
            for (int i = 0; i < recipeDatabase.combinationRecipes.Count; i++)
            {
                var rec = recipeDatabase.combinationRecipes[i];
                if (rec != null && rec.resultItem != null && rec.resultItem.icon != null && MatchesCategory(rec.resultItem.category, cat))
                {
                    return rec.resultItem.icon;
                }
            }
            return null;
        }

        private static bool MatchesCategory(ItemCategory itemCat, CreationCategory tab)
        {
            return tab switch
            {
                CreationCategory.WeaponsAndTools => itemCat == ItemCategory.Weapon || itemCat == ItemCategory.Tool,
                CreationCategory.ArmorAndHelmets => itemCat == ItemCategory.Armor || itemCat == ItemCategory.Helmet,
                CreationCategory.ShieldsAndRings => itemCat == ItemCategory.Shield || itemCat == ItemCategory.Ring,
                CreationCategory.PotionsAndTraps => itemCat == ItemCategory.Consumable || itemCat == ItemCategory.Trap,
                _ => itemCat == ItemCategory.Material || itemCat == ItemCategory.Egg || itemCat == ItemCategory.Book ||
                     itemCat == ItemCategory.Scroll || itemCat == ItemCategory.Key || itemCat == ItemCategory.Card
            };
        }

        private void SelectCategory(CreationCategory cat)
        {
            _activeCategory = cat;
            _selectedRecipe = null;
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
        }

        public void RefreshAll()
        {
            if (!_builtLayout) return;
            RefreshEquipmentColumn();
            RefreshBackpackGrid();
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
        }

        public void ClearSlots()
        {
            _selectedRecipe = null;
            RefreshSelectedRecipeBar();
        }

        public bool TryAutoFillRecipe(CombinationRecipeSO recipe)
        {
            if (recipe == null || recipe.resultItem == null) return false;
            for (int c = 0; c < 5; c++)
            {
                if (MatchesCategory(recipe.resultItem.category, (CreationCategory)c))
                {
                    _activeCategory = (CreationCategory)c;
                    break;
                }
            }
            _selectedRecipe = recipe;
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
            return true;
        }

        public int VisibleRecipeCount => _categoryRecipes.Count;
        public int ActiveSlotCount => _slotRecipes.Count;

        public void InitializeForTests(RecipeDatabaseSO db)
        {
            recipeDatabase = db;
            _system = new CombinationSystem(db);
            BuildCreationTableLayout();
            RefreshAll();
        }

        public void SelectCategoryForTests(int categoryIndex)
        {
            SelectCategory((CreationCategory)Mathf.Clamp(categoryIndex, 0, 4));
        }

        public void SetSearchAndFilterForTests(string query, bool readyOnly)
        {
            _searchQuery = query != null ? query.Trim() : string.Empty;
            _readyOnlyFilter = readyOnly;
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
        }

        private void RefreshEquipmentColumn()
        {
            EquipmentManager eq = EquipmentManager.Instance;
            for (int i = 0; i < _equipIcons.Length; i++)
            {
                if (_equipIcons[i] == null) continue;
                ItemDataSO equipped = eq != null ? eq.GetEquipped((EquipmentSlot)i) : null;
                if (equipped != null && equipped.icon != null)
                {
                    _equipIcons[i].sprite = equipped.icon;
                    _equipIcons[i].color = Color.white;
                    _equipIcons[i].enabled = true;
                }
                else
                {
                    Sprite sil = _equipSilhouettes != null && i < _equipSilhouettes.Length ? _equipSilhouettes[i] : null;
                    _equipIcons[i].sprite = sil;
                    _equipIcons[i].color = new Color(0.44f, 0.28f, 0.14f, 0.48f);
                    _equipIcons[i].enabled = sil != null;
                }
            }
        }

        private void RefreshBackpackGrid()
        {
            InventoryManager inv = InventoryManager.Instance;
            for (int i = 0; i < 25; i++)
            {
                InventorySlot slot = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, i) : default;
                bool hasItem = !slot.IsEmpty;
                if (_backpackIcons[i] != null)
                {
                    _backpackIcons[i].sprite = hasItem ? slot.item.icon : null;
                    _backpackIcons[i].enabled = hasItem && slot.item.icon != null;
                    _backpackIcons[i].color = Color.white;
                }
                if (_backpackCounts[i] != null)
                {
                    _backpackCounts[i].text = hasItem && slot.quantity > 1 ? slot.quantity.ToString() : string.Empty;
                }
            }

            if (_trashToggleBg != null)
            {
                _trashToggleBg.color = _trashMode ? new Color32(0xE0, 0x3A, 0x26, 0xFF) : new Color32(0xB8, 0x4A, 0x1E, 0xFF);
            }
        }

        private void EnsureRecipeSlotCount(int targetCount)
        {
            if (_recipeGridContent == null) return;
            while (_recipeSlots.Count < targetCount)
            {
                int idx = _recipeSlots.Count;
                var slotGo = UIStyleToolkit.CreateSquareSlot(
                    $"CraftItem_{idx}", _recipeGridContent, 64f, cardFrameSprite, sharedFont,
                    out Button btn, out Image iconImg, out TextMeshProUGUI cntTmp, UIStyleToolkit.ParchmentSlotBg);
                if (cntTmp != null) cntTmp.gameObject.SetActive(false);

                _recipeSlots.Add(btn);
                _recipeSlotBgs.Add(slotGo.GetComponent<Image>());
                _recipeSlotIcons.Add(iconImg);
                _slotRecipes.Add(null);

                btn.onClick.AddListener(() => HandleRecipeSlotClicked(idx));
                var trigger = slotGo.AddComponent<EventTrigger>();
                BindDragEvent(trigger, EventTriggerType.BeginDrag, data =>
                {
                    if (idx < _slotRecipes.Count && _slotRecipes[idx] is CombinationRecipeSO recipe && data is PointerEventData pointer)
                        InventoryDragController.Instance?.BeginDrag(DragSlotKind.CraftRecipe, idx, recipe.resultItem, 1, pointer);
                });
                BindDragEvent(trigger, EventTriggerType.Drag, data =>
                {
                    if (data is PointerEventData pointer) InventoryDragController.Instance?.UpdatePosition(pointer);
                });
                BindDragEvent(trigger, EventTriggerType.EndDrag, _ => InventoryDragController.Instance?.EndDrag());
                BindDragEvent(trigger, EventTriggerType.Drop, _ =>
                {
                    if (idx < _slotRecipes.Count) MatchDraggedIngredient(_slotRecipes[idx]);
                });
            }
        }

        private void RefreshCategoryView()
        {
            for (int i = 0; i < 5; i++)
            {
                if (_categoryTabBgs[i] != null)
                {
                    _categoryTabBgs[i].color = ((int)_activeCategory == i)
                        ? UIStyleToolkit.ReadyGreenTint
                        : UIStyleToolkit.TabWoodInactiveTint;
                }
            }

            _categoryRecipes.Clear();
            _craftableCache.Clear();
            InventoryManager inv = InventoryManager.Instance;
            string activeBook = inv != null ? inv.ActiveCombinationBookId : string.Empty;
            int totalInCategory = 0;
            bool hasQuery = !string.IsNullOrEmpty(_searchQuery);

            if (recipeDatabase != null && recipeDatabase.combinationRecipes != null)
            {
                for (int i = 0; i < recipeDatabase.combinationRecipes.Count; i++)
                {
                    var rec = recipeDatabase.combinationRecipes[i];
                    if (rec == null || rec.resultItem == null) continue;
                    if (!MatchesCategory(rec.resultItem.category, _activeCategory)) continue;
                    totalInCategory++;

                    bool ready = CanCraftRecipe(inv, rec, activeBook);
                    _craftableCache[rec] = ready;

                    if (_readyOnlyFilter && !ready) continue;
                    if (hasQuery && !MatchesRecipeSearch(rec, _searchQuery)) continue;

                    _categoryRecipes.Add(rec);
                }
            }

            // Sort craftable items first, then alphabetically (using cached craftability)
            _categoryRecipes.Sort((a, b) =>
            {
                bool aReady = _craftableCache.TryGetValue(a, out bool ar) && ar;
                bool bReady = _craftableCache.TryGetValue(b, out bool br) && br;
                if (aReady != bReady) return aReady ? -1 : 1;
                return CompareByResultName(a, b);
            });

            if (_recipeCountText != null)
            {
                _recipeCountText.text = $"{_categoryRecipes.Count}/{totalInCategory}";
            }

            if ((_selectedRecipe == null || !_categoryRecipes.Contains(_selectedRecipe)) && _categoryRecipes.Count > 0)
            {
                _selectedRecipe = _categoryRecipes[0];
            }

            EnsureRecipeSlotCount(_categoryRecipes.Count);

            for (int i = 0; i < _recipeSlots.Count; i++)
            {
                if (i < _categoryRecipes.Count)
                {
                    CombinationRecipeSO rec = _categoryRecipes[i];
                    _slotRecipes[i] = rec;
                    bool canCraft = _craftableCache.TryGetValue(rec, out bool r) && r;
                    bool isSelected = _selectedRecipe == rec;

                    _recipeSlots[i].interactable = true;
                    _recipeSlots[i].gameObject.SetActive(true);
                    if (_recipeSlotIcons[i] != null)
                    {
                        _recipeSlotIcons[i].sprite = rec.resultItem.icon;
                        _recipeSlotIcons[i].enabled = rec.resultItem.icon != null;
                        _recipeSlotIcons[i].color = canCraft ? Color.white : new Color(0.45f, 0.36f, 0.28f, 0.72f);
                    }
                    if (_recipeSlotBgs[i] != null)
                    {
                        _recipeSlotBgs[i].color = isSelected
                            ? new Color32(0xFF, 0xEA, 0x8A, 0xFF)
                            : (canCraft ? UIStyleToolkit.ParchmentSlotBg : UIStyleToolkit.ParchmentMutedRowBg);
                    }
                }
                else
                {
                    _slotRecipes[i] = null;
                    _recipeSlots[i].interactable = false;
                    _recipeSlots[i].gameObject.SetActive(false);
                    if (_recipeSlotIcons[i] != null) _recipeSlotIcons[i].enabled = false;
                    if (_recipeSlotBgs[i] != null) _recipeSlotBgs[i].color = new Color32(123, 109, 141, 80);
                }
            }

            if (_recipePreview != null)
            {
                _recipePreview.gameObject.SetActive(false);
            }
        }

        private static bool MatchesRecipeSearch(CombinationRecipeSO rec, string query)
        {
            if (rec == null || string.IsNullOrEmpty(query)) return true;
            if (rec.resultItem != null && !string.IsNullOrEmpty(rec.resultItem.displayName) &&
                rec.resultItem.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            if (rec.ingredients != null)
            {
                for (int i = 0; i < rec.ingredients.Length; i++)
                {
                    ItemDataSO ing = rec.ingredients[i];
                    if (ing != null && !string.IsNullOrEmpty(ing.displayName) &&
                        ing.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void RefreshSelectedRecipeBar()
        {
            for (int i = 0; i < _ingredientChips.Count; i++)
            {
                if (_ingredientChips[i] == null) continue;
                _ingredientChips[i].SetActive(false);
                if (Application.isPlaying) Destroy(_ingredientChips[i]);
                else DestroyImmediate(_ingredientChips[i]);
            }
            _ingredientChips.Clear();

            if (_selectedRecipe == null || _selectedRecipe.resultItem == null)
            {
                if (_selectedResultIcon != null) _selectedResultIcon.enabled = false;
                if (_selectedNameText != null) _selectedNameText.text = "Sin recetas en esta categoría";
                if (_directCraftButton != null) _directCraftButton.interactable = false;
                if (_directCraftBg != null) _directCraftBg.color = UIStyleToolkit.MutedBtnTint;
                return;
            }

            InventoryManager inv = InventoryManager.Instance;
            string activeBook = inv != null ? inv.ActiveCombinationBookId : string.Empty;
            bool canCraft = CombinationSystem.CanCraftRecipe(inv, _selectedRecipe, activeBook, out string blockReason);

            if (_selectedResultIcon != null)
            {
                _selectedResultIcon.sprite = _selectedRecipe.resultItem.icon;
                _selectedResultIcon.enabled = _selectedRecipe.resultItem.icon != null;
            }

            if (_selectedNameText != null)
            {
                _selectedNameText.text = !canCraft && !string.IsNullOrEmpty(blockReason) && blockReason.Contains("Libro")
                    ? $"{_selectedRecipe.resultItem.displayName} ({blockReason})"
                    : _selectedRecipe.resultItem.displayName;
            }

            var grouped = GetGroupedIngredients(_selectedRecipe);
            for (int i = 0; i < grouped.Count; i++)
            {
                var (ing, need) = grouped[i];
                int owned = inv != null ? inv.GetItemCount(ing) : 0;
                var chip = CreateCompactMaterialChip(_ingredientsRow, ing.icon, owned, need);
                BindDragEvent(chip.AddComponent<EventTrigger>(), EventTriggerType.Drop, _ =>
                {
                    if (InventoryDragController.Instance?.DraggedItem == ing) MatchDraggedIngredient(_selectedRecipe);
                });
                _ingredientChips.Add(chip);
            }

            if (_directCraftButton != null) _directCraftButton.interactable = canCraft;
            if (_directCraftBg != null) _directCraftBg.color = canCraft ? Color.white : UIStyleToolkit.MutedBtnTint;
        }

        private GameObject CreateCompactMaterialChip(Transform parent, Sprite icon, int owned, int need)
        {
            var go = new GameObject("MatChip", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var goRt = go.GetComponent<RectTransform>();
            goRt.sizeDelta = new Vector2(92f, 42f);
            var le = go.GetComponent<LayoutElement>();
            le.minWidth = 92f;
            le.preferredWidth = 92f;
            le.minHeight = 42f;
            le.preferredHeight = 42f;

            var bg = go.GetComponent<Image>();
            ModalVisualTheme.ApplyMaterialChip(bg);

            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(go.transform, false);
            var icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(6f, 0f);
            icRt.sizeDelta = new Vector2(27f, 27f);
            var icImg = icGo.GetComponent<Image>();
            icImg.sprite = icon;
            icImg.preserveAspect = true;
            icImg.enabled = icon != null;

            bool ok = owned >= need;
            Color txtCol = ok ? new Color32(160, 237, 179, 255) : new Color32(255, 170, 155, 255);
            var cnt = CreateText("Count", go.transform, $"{owned}/{need}", 16f, FontStyles.Bold, txtCol, TextAlignmentOptions.Center);
            cnt.enableAutoSizing = true;
            cnt.fontSizeMin = 12f;
            cnt.fontSizeMax = 16f;
            cnt.textWrappingMode = TextWrappingModes.NoWrap;
            var cRt = cnt.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0f);
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(35f, 3f);
            cRt.offsetMax = new Vector2(-5f, -3f);

            return go;
        }

        private void HandleRecipeSlotClicked(int idx)
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            if (idx < 0 || idx >= _slotRecipes.Count) return;
            if (_slotRecipes[idx] == null) return;
            _selectedRecipe = _slotRecipes[idx];
            RefreshCategoryView();
            RefreshSelectedRecipeBar();
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.7f);
        }

        private void HandleDirectCraftClicked()
        {
            if (_selectedRecipe == null || _system == null) return;
            InventoryManager inv = InventoryManager.Instance;
            CombinationAttemptResult res = _system.TryDirectCraft(inv, _selectedRecipe);
            if (_statusBannerText != null) _statusBannerText.text = res.Message;
            if (res.Success)
            {
                AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.9f);
                RefreshAll();
            }
            else
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.65f);
            }
        }

        private void HandleBackpackSlotClicked(int slotIdx)
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;
            InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, slotIdx);
            if (slot.IsEmpty) return;

            if (_trashMode)
            {
                DiscardBackpackSlot(slotIdx);
            }
            else if (_statusBannerText != null)
            {
                _statusBannerText.text = $"{slot.item.displayName} x{slot.quantity}";
            }
        }

        private void DiscardBackpackSlot(int slotIdx)
        {
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance?.CurrentSaveData;
            if (inv == null || !inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, slotIdx, save,
                    out int goldEarned, out ItemDataSO soldItem, out int qty)) return;

            _trashMode = false;
            if (_statusBannerText != null)
                _statusBannerText.text = goldEarned > 0
                    ? $"Vendido {qty}x {soldItem.displayName} (+{goldEarned} oro)"
                    : $"Descartado {qty}x {soldItem.displayName}";
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
            RefreshAll();
        }

        private void HandleEquipClicked(int equipIdx)
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            EquipmentManager eq = EquipmentManager.Instance;
            ItemDataSO equipped = eq != null ? eq.GetEquipped((EquipmentSlot)equipIdx) : null;
            if (_statusBannerText != null)
            {
                _statusBannerText.text = equipped != null ? $"Equipado: {equipped.displayName}" : "Ranura vacía";
            }
        }

        private void ToggleTrashMode()
        {
            if (InventoryDragController.ShouldSuppressClick) return;
            _trashMode = !_trashMode;
            if (_statusBannerText != null)
            {
                _statusBannerText.text = _trashMode
                    ? "Modo Basura activo: toca un ítem de la mochila para venderlo"
                    : "Selecciona una receta";
            }
            RefreshBackpackGrid();
        }

        private List<(ItemDataSO item, int need)> GetGroupedIngredients(CombinationRecipeSO recipe)
        {
            if (recipe == null) return new List<(ItemDataSO item, int need)>();
            if (!_groupedIngredientsCache.TryGetValue(recipe, out var list))
            {
                list = GroupIngredients(recipe);
                _groupedIngredientsCache[recipe] = list;
            }
            return list;
        }

        private static bool CanCraftRecipe(InventoryManager inv, CombinationRecipeSO recipe)
        {
            string activeBook = inv != null ? inv.ActiveCombinationBookId : string.Empty;
            return CombinationSystem.CanCraftRecipe(inv, recipe, activeBook, out _);
        }

        private static bool CanCraftRecipe(InventoryManager inv, CombinationRecipeSO recipe, string activeBookId)
        {
            return CombinationSystem.CanCraftRecipe(inv, recipe, activeBookId, out _);
        }

        private static List<(ItemDataSO item, int need)> GroupIngredients(CombinationRecipeSO recipe)
        {
            var list = new List<(ItemDataSO item, int need)>();
            if (recipe == null || recipe.ingredients == null) return list;
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                ItemDataSO ing = recipe.ingredients[i];
                if (ing == null) continue;
                int found = -1;
                for (int j = 0; j < list.Count; j++)
                {
                    if (list[j].item == ing) { found = j; break; }
                }
                if (found >= 0) list[found] = (ing, list[found].need + 1);
                else list.Add((ing, 1));
            }
            return list;
        }

        public static List<CombinationRecipeSO> GetCraftableRecipes(RecipeDatabaseSO db, InventoryManager inv, string activeBookId)
        {
            var ready = new List<CombinationRecipeSO>();
            if (db == null || inv == null || db.combinationRecipes == null) return ready;
            for (int i = 0; i < db.combinationRecipes.Count; i++)
            {
                CombinationRecipeSO recipe = db.combinationRecipes[i];
                if (CanCraftRecipe(inv, recipe, activeBookId)) ready.Add(recipe);
            }
            ready.Sort(CompareByResultName);
            return ready;
        }

        public static List<CombinationRecipeSO> BuildSortedFilteredRecipes(
            RecipeDatabaseSO db,
            InventoryManager inv,
            string activeBookId,
            string searchQuery,
            bool readyOnly,
            out HashSet<CombinationRecipeSO> readySet)
        {
            readySet = new HashSet<CombinationRecipeSO>();
            var results = new List<CombinationRecipeSO>();
            if (db == null || db.combinationRecipes == null) return results;

            for (int i = 0; i < db.combinationRecipes.Count; i++)
            {
                CombinationRecipeSO rec = db.combinationRecipes[i];
                if (rec == null || rec.resultItem == null) continue;
                bool isReady = CanCraftRecipe(inv, rec, activeBookId);
                if (isReady) readySet.Add(rec);
                if (readyOnly && !isReady) continue;
                if (!string.IsNullOrEmpty(searchQuery) &&
                    rec.resultItem.displayName.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) < 0) continue;
                results.Add(rec);
            }

            var rs = readySet;
            results.Sort((a, b) =>
            {
                bool ar = rs.Contains(a);
                bool br = rs.Contains(b);
                if (ar != br) return ar ? -1 : 1;
                return CompareByResultName(a, b);
            });
            return results;
        }

        private static int CompareByResultName(CombinationRecipeSO a, CombinationRecipeSO b)
        {
            string an = a?.resultItem != null ? a.resultItem.displayName : string.Empty;
            string bn = b?.resultItem != null ? b.resultItem.displayName : string.Empty;
            return string.Compare(an, bn, StringComparison.OrdinalIgnoreCase);
        }

        private GameObject CreatePanel(string name, Transform parent, Color color, Sprite spr)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            UIStyleToolkit.ApplySlicedSprite(img, spr, color, 1.25f);
            return go;
        }

        private static GameObject CreateEmpty(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) tmp.font = sharedFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
