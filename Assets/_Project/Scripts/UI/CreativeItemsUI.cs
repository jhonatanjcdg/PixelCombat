using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public enum CreativeCategoryFilter
    {
        All = 0,
        Materials = 1,
        Equipment = 2,
        Potions = 3,
        Traps = 4,
        Eggs = 5,
        Special = 6
    }

    /// <summary>
    /// Creative / Testing Item Catalog displaying EVERY ItemDataSO from ItemDatabaseSO with pixel art icon,
    /// rarity border, category tabs, quick +1 / +10 grant buttons, and a currency boost shortcut.
    /// </summary>
    public sealed class CreativeItemsUI : MonoBehaviour
    {
        [Header("Data & Header")]
        [SerializeField] private ItemDatabaseSO itemDatabase;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button currencyBoostButton;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI currencySummaryText;
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI tokenCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;

        [Header("Category Tabs (7) & Search (v0.7.0)")]
        [SerializeField] private Button[] categoryButtons;
        [SerializeField] private TMP_InputField searchInputField;
        [SerializeField] private Button clearSearchButton;

        [Header("Scroll Grid")]
        [SerializeField] private Transform itemsListContainer;
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private TMP_FontAsset sharedFont;

        private CreativeCategoryFilter _activeFilter = CreativeCategoryFilter.All;
        private string _searchQuery = string.Empty;
        private readonly List<GameObject> _spawnedRows = new();
        private InventoryManager _overrideInventory;
        private GameManager _overrideGameManager;

        private static readonly Color TabActiveColor = new(0.24f, 0.50f, 0.78f, 1f);
        private static readonly Color TabInactiveColor = new(0.15f, 0.19f, 0.28f, 1f);

        public static bool? TestOverrideCreativeAllowed { get; set; }
        public static bool IsCreativeModeAllowed => TestOverrideCreativeAllowed ?? (Application.isEditor || Debug.isDebugBuild);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCreativeStatics()
        {
            TestOverrideCreativeAllowed = null;
        }

        public CreativeCategoryFilter ActiveFilter => _activeFilter;
        public string LastStatusMessage { get; private set; } = string.Empty;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);
            if (currencyBoostButton != null) currencyBoostButton.onClick.AddListener(HandleCurrencyBoostClicked);
            if (searchInputField != null) searchInputField.onValueChanged.AddListener(SetSearchQuery);
            if (clearSearchButton != null) clearSearchButton.onClick.AddListener(ClearSearch);

            if (categoryButtons != null)
            {
                for (int i = 0; i < categoryButtons.Length; i++)
                {
                    int idx = i;
                    if (categoryButtons[i] != null)
                    {
                        categoryButtons[i].onClick.AddListener(() => SelectCategory((CreativeCategoryFilter)idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<EconomyChangedEvent>(HandleEconomyChanged);
            RefreshCurrencyText();
            RebuildItemList();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<EconomyChangedEvent>(HandleEconomyChanged);
        }

        public void InitializeForTests(ItemDatabaseSO db, InventoryManager inv = null, GameManager gm = null)
        {
            itemDatabase = db;
            _overrideInventory = inv;
            _overrideGameManager = gm;
        }

        private InventoryManager ResolveInventory()
        {
            return _overrideInventory != null
                ? _overrideInventory
                : (InventoryManager.Instance != null ? InventoryManager.Instance : FindAnyObjectByType<InventoryManager>());
        }

        private GameManager ResolveGameManager()
        {
            return _overrideGameManager != null
                ? _overrideGameManager
                : (GameManager.Instance != null ? GameManager.Instance : FindAnyObjectByType<GameManager>());
        }

        public void ClosePanel()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        public void SelectCategory(CreativeCategoryFilter filter)
        {
            _activeFilter = filter;
            UpdateTabVisuals();
            RebuildItemList();
        }

        public void SetSearchQuery(string query)
        {
            _searchQuery = query != null ? query.Trim() : string.Empty;
            RebuildItemList();
        }

        public void ClearSearch()
        {
            _searchQuery = string.Empty;
            if (searchInputField != null) searchInputField.SetTextWithoutNotify(string.Empty);
            RebuildItemList();
        }

        public bool GrantItem(ItemDataSO item, int quantity)
        {
            if (!IsCreativeModeAllowed)
            {
                SetStatus("Catálogo creativo deshabilitado en versión de publicación.");
                return false;
            }

            InventoryManager inv = ResolveInventory();
            if (item == null || quantity <= 0 || inv == null)
            {
                SetStatus("No se pudo entregar el ítem.");
                return false;
            }

            int remaining = inv.AddItem(item, quantity);
            int added = quantity - remaining;
            if (added > 0)
            {
                GameManager gm = ResolveGameManager();
                if (gm != null && gm.CurrentSaveData != null)
                {
                    inv.SaveToPlayerData(gm.CurrentSaveData);
                    gm.SaveGame();
                }
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
                SetStatus($"Añadido +{added}x {item.displayName} a tu mochila.");
                return true;
            }

            SetStatus($"Mochila llena: no hay espacio para {item.displayName}.");
            return false;
        }

        public bool GrantCurrencyBoost(int gold = 1000, int tokens = 100, int gems = 100)
        {
            if (!IsCreativeModeAllowed)
            {
                SetStatus("Catálogo creativo deshabilitado en versión de publicación.");
                return false;
            }

            GameManager gm = ResolveGameManager();
            if (gm == null || gm.CurrentSaveData == null)
            {
                SetStatus("Partida no disponible.");
                return false;
            }

            PlayerSaveData save = gm.CurrentSaveData;
            save.gold += Mathf.Max(0, gold);
            save.survivalTokens += Mathf.Max(0, tokens);
            save.gems += Mathf.Max(0, gems);
            gm.SaveGame();
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 0.85f);
            RefreshCurrencyText();
            SetStatus($"Recursos añadidos: +{gold} Oro, +{tokens} fichas, +{gems} Gemas.");
            return true;
        }

        public List<ItemDataSO> GetFilteredItems(CreativeCategoryFilter filter, string searchOverride = null)
        {
            var result = new List<ItemDataSO>();
            ItemDatabaseSO db = ResolveDatabase();
            if (db == null || db.items == null) return result;

            string query = searchOverride != null ? searchOverride.Trim() : _searchQuery;
            bool hasQuery = !string.IsNullOrEmpty(query);

            for (int i = 0; i < db.items.Count; i++)
            {
                ItemDataSO item = db.items[i];
                if (item == null || !MatchesFilter(item, filter)) continue;
                if (hasQuery && !MatchesSearch(item, query)) continue;
                result.Add(item);
            }
            return result;
        }

        public static bool MatchesSearch(ItemDataSO item, string query)
        {
            if (item == null || string.IsNullOrWhiteSpace(query)) return true;
            if (!string.IsNullOrEmpty(item.displayName) && item.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(item.itemId) && item.itemId.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(item.description) && item.description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static bool MatchesFilter(ItemDataSO item, CreativeCategoryFilter filter)
        {
            if (item == null) return false;
            return filter switch
            {
                CreativeCategoryFilter.All => true,
                CreativeCategoryFilter.Materials => item.category == ItemCategory.Material,
                CreativeCategoryFilter.Equipment => item.IsEquippable,
                CreativeCategoryFilter.Potions => item.category == ItemCategory.Consumable,
                CreativeCategoryFilter.Traps => item.category == ItemCategory.Trap,
                CreativeCategoryFilter.Eggs => item.category == ItemCategory.Egg,
                CreativeCategoryFilter.Special => item.category == ItemCategory.Key ||
                                                  item.category == ItemCategory.Book ||
                                                  item.category == ItemCategory.Scroll ||
                                                  item.category == ItemCategory.Card,
                _ => true
            };
        }

        private void HandleCurrencyBoostClicked()
        {
            GrantCurrencyBoost(1000, 100, 100);
        }

        private void HandleEconomyChanged(EconomyChangedEvent evt)
        {
            RefreshCurrencyText();
        }

        private void RefreshCurrencyText()
        {
            PlayerSaveData save = ResolveGameManager()?.CurrentSaveData;
            int gold = save != null ? save.gold : 0;
            int tokens = save != null ? save.survivalTokens : 0;
            int gems = save != null ? save.gems : 0;

            if (goldCountText != null) goldCountText.text = gold.ToString();
            if (tokenCountText != null) tokenCountText.text = tokens.ToString();
            if (gemCountText != null) gemCountText.text = gems.ToString();
            if (currencySummaryText != null)
            {
                currencySummaryText.text = $"Oro: {gold}   |   Fichas: {tokens}   |   Gemas: {gems}";
            }
        }

        private void UpdateTabVisuals()
        {
            if (categoryButtons == null) return;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                if (categoryButtons[i] != null && categoryButtons[i].TryGetComponent(out Image img))
                {
                    img.color = i == (int)_activeFilter ? TabActiveColor : TabInactiveColor;
                }
            }
        }

        private void RebuildItemList()
        {
            UpdateTabVisuals();
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null) Destroy(_spawnedRows[i]);
            }
            _spawnedRows.Clear();

            if (itemsListContainer == null) return;

            List<ItemDataSO> items = GetFilteredItems(_activeFilter);
            for (int i = 0; i < items.Count; i++)
            {
                BuildItemRow(items[i], i);
            }
        }

        private void BuildItemRow(ItemDataSO item, int index)
        {
            var row = new GameObject($"CatalogItem_{index}_{item.itemId}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(itemsListContainer, false);
            var bg = row.GetComponent<Image>();
            bg.color = new Color(0.11f, 0.14f, 0.22f, 0.98f);

            var le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 62f;
            le.minHeight = 62f;

            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 6, 6);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Rarity-bordered icon box
            var iconFrame = new GameObject("IconFrame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconFrame.transform.SetParent(row.transform, false);
            var ifImg = iconFrame.GetComponent<Image>();
            if (cardFrameSprite != null) { ifImg.sprite = cardFrameSprite; ifImg.type = Image.Type.Sliced; }
            ifImg.color = UIStylePalette.GetRarityColor(item.rarity);
            var ifLe = iconFrame.GetComponent<LayoutElement>();
            ifLe.preferredWidth = 50f; ifLe.minWidth = 50f;
            ifLe.preferredHeight = 50f; ifLe.minHeight = 50f;

            var innerBg = new GameObject("InnerBg", typeof(RectTransform), typeof(Image));
            innerBg.transform.SetParent(iconFrame.transform, false);
            var ibRt = innerBg.GetComponent<RectTransform>();
            ibRt.anchorMin = Vector2.zero; ibRt.anchorMax = Vector2.one;
            ibRt.offsetMin = new Vector2(3f, 3f); ibRt.offsetMax = new Vector2(-3f, -3f);
            innerBg.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.16f, 1f);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(innerBg.transform, false);
            var icRt = iconGo.GetComponent<RectTransform>();
            icRt.anchorMin = Vector2.zero; icRt.anchorMax = Vector2.one;
            icRt.offsetMin = new Vector2(4f, 4f); icRt.offsetMax = new Vector2(-4f, -4f);
            var icImg = iconGo.GetComponent<Image>();
            icImg.sprite = item.icon;
            icImg.preserveAspect = true;
            icImg.enabled = item.icon != null;

            // Name + Stats/Desc
            var txtGo = new GameObject("InfoText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            txtGo.transform.SetParent(row.transform, false);
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) tmp.font = sharedFont;
            string hex = UIStylePalette.GetRarityHex(item.rarity);
            string statTag = BuildCompactStatLine(item);
            tmp.text = $"<b><color=#{hex}>{item.displayName}</color></b>\n<size=85%><color=#B4C2D8>{statTag}</color></size>";
            tmp.fontSize = 18f;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = Color.white;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = 18f;
            var txtLe = txtGo.GetComponent<LayoutElement>();
            txtLe.preferredWidth = 0f;
            txtLe.flexibleWidth = 1f;
            txtLe.preferredHeight = 50f;

            ItemDataSO captured = item;
            CreateGrantButton(row.transform, "+1", new Color(0.18f, 0.54f, 0.36f, 1f), 76f, () => GrantItem(captured, 1));
            CreateGrantButton(row.transform, "+10", new Color(0.20f, 0.44f, 0.72f, 1f), 84f, () => GrantItem(captured, 10));

            _spawnedRows.Add(row);
        }

        private void CreateGrantButton(Transform parent, string label, Color bg, float width, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width;
            le.preferredHeight = 44f;

            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            button.onClick.AddListener(onClick);

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) tmp.font = sharedFont;
            tmp.text = label;
            tmp.fontSize = 17f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
        }

        private static string BuildCompactStatLine(ItemDataSO item)
        {
            if (item.IsEquippable)
            {
                var parts = new List<string>();
                if (item.bonusATK != 0) parts.Add($"+{item.bonusATK} ATK");
                if (item.bonusDEF != 0) parts.Add($"+{item.bonusDEF} DEF");
                if (item.bonusHP != 0) parts.Add($"+{item.bonusHP} HP");
                if (item.bonusMP != 0) parts.Add($"+{item.bonusMP} MP");
                if (parts.Count > 0) return string.Join(" · ", parts);
            }
            return !string.IsNullOrWhiteSpace(item.description) ? item.description.Replace("Hotbar", "barra rápida") : UIStylePalette.GetRarityName(item.rarity);
        }

        private ItemDatabaseSO ResolveDatabase()
        {
            if (itemDatabase != null) return itemDatabase;
            return InventoryManager.Instance != null ? InventoryManager.Instance.ItemDatabase : null;
        }

        private void SetStatus(string msg)
        {
            LastStatusMessage = msg ?? string.Empty;
            if (statusText != null) statusText.text = LastStatusMessage;
        }
    }
}
