using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class ShopUI : MonoBehaviour
    {
        [SerializeField] private MerchantCatalogSO defaultCatalog;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI currencyBalanceText;
        [SerializeField] private TextMeshProUGUI goldCountText;
        [SerializeField] private TextMeshProUGUI tokenCountText;
        [SerializeField] private TextMeshProUGUI gemCountText;
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("Buy Offers")]
        [SerializeField] private RectTransform[] offerRows;
        [SerializeField] private UnityEngine.UI.Button[] offerButtons;
        [SerializeField] private TextMeshProUGUI[] offerLabels;
        [SerializeField] private UnityEngine.UI.Image[] offerItemIcons;
        [SerializeField] private UnityEngine.UI.Image[] offerBorders;
        [SerializeField] private TextMeshProUGUI[] offerPriceTexts;
        [SerializeField] private UnityEngine.UI.Image[] offerCurrencyIcons;
        [SerializeField] private Sprite goldCoinSprite;
        [SerializeField] private Sprite survivalTokenSprite;

        [Header("Sell First Backpack Item")]
        [SerializeField] private UnityEngine.UI.Button sellSelectedButton;
        [SerializeField] private TextMeshProUGUI sellLabel;
        [SerializeField] private UnityEngine.UI.Image sellItemIcon;

        private MerchantCatalogSO _activeCatalog;

        private TextMeshProUGUI _sellPrice;

        private void Awake()
        {
            if (goldCoinSprite == null) goldCoinSprite = UIStyleToolkit.GetKit()?.gold;
            if (survivalTokenSprite == null) survivalTokenSprite = UIStyleToolkit.GetKit()?.token;
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (sellLabel != null)
            {
                _sellPrice = IconUI.Label(IconUI.Area(sellLabel.transform, "SellPrice", .74f, 0, 1, 1), 18);
                _sellPrice.color = UIStyleToolkit.GoldHeaderText;
                IconUI.Leading(_sellPrice, goldCoinSprite, 24);
            }
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (sellSelectedButton != null) sellSelectedButton.onClick.AddListener(HandleSellFirstMaterial);

            if (offerButtons != null)
            {
                for (int i = 0; i < offerButtons.Length; i++)
                {
                    int idx = i;
                    if (offerButtons[i] != null) offerButtons[i].onClick.AddListener(() => BuyOffer(idx));
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<EconomyChangedEvent>(OnEconomyChanged);
            if (_activeCatalog == null) _activeCatalog = defaultCatalog;
            RefreshAll();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EconomyChangedEvent>(OnEconomyChanged);
        }

        public void OpenWithCatalog(MerchantCatalogSO catalog)
        {
            _activeCatalog = catalog != null ? catalog : defaultCatalog;
            gameObject.SetActive(true);
            RefreshAll();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshSellHint();
        private void OnEconomyChanged(EconomyChangedEvent evt) => RefreshBalance();

        public void RefreshAll()
        {
            if (_activeCatalog == null) return;

            if (titleText != null) titleText.text = _activeCatalog.merchantTitle.Replace("Tokens", "Fichas");
            RefreshBalance();
            RefreshOffers();
            RefreshSellHint();
        }

        private void RefreshBalance()
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            int gold = save != null ? save.gold : 0;
            int tokens = save != null ? save.survivalTokens : 0;
            int gems = save != null ? save.gems : 0;

            if (goldCountText != null) goldCountText.text = gold.ToString();
            if (tokenCountText != null) tokenCountText.text = tokens.ToString();
            if (gemCountText != null) gemCountText.text = gems.ToString();

            if (currencyBalanceText != null)
            {
                currencyBalanceText.text = $"Oro: {gold}  |  Fichas: {tokens}";
            }
        }

        private void RefreshOffers()
        {
            if (_activeCatalog == null || offerButtons == null) return;

            // Balance the last two rows when the catalog has ten offers.
            int count = _activeCatalog.offers?.Count ?? 0;
            if (offerRows != null && offerRows.Length == 4 && offerButtons.Length >= 10)
            {
                offerButtons[8].transform.SetParent(offerRows[count > 9 ? 3 : 2], false);
                offerButtons[8].transform.SetSiblingIndex(count > 9 ? 0 : 2);
                for (int row = 0; row < offerRows.Length; row++)
                    offerRows[row].gameObject.SetActive(row * 3 < count);
            }

            bool isGold = _activeCatalog.currencyType == MerchantCurrencyType.Gold;
            string curr = isGold ? "Oro" : "Fichas";
            Sprite currSprite = isGold ? goldCoinSprite : survivalTokenSprite;
            bool hasPriceTexts = offerPriceTexts != null && offerPriceTexts.Length > 0;

            for (int i = 0; i < offerButtons.Length; i++)
            {
                bool has = _activeCatalog.offers != null && i < _activeCatalog.offers.Count && _activeCatalog.offers[i].item != null;
                if (offerButtons[i] != null) offerButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                ShopOfferEntry offer = _activeCatalog.offers[i];
                int qty = Mathf.Max(1, offer.quantity);

                if (offerItemIcons != null && i < offerItemIcons.Length && offerItemIcons[i] != null)
                {
                    offerItemIcons[i].enabled = offer.item.icon != null;
                    offerItemIcons[i].sprite = offer.item.icon;
                    offerItemIcons[i].preserveAspect = true;
                }

                if (offerBorders != null && i < offerBorders.Length && offerBorders[i] != null)
                {
                    offerBorders[i].color = UIStylePalette.GetRarityColor(offer.item.rarity);
                }

                if (offerLabels != null && i < offerLabels.Length && offerLabels[i] != null)
                {
                    string hex = UIStylePalette.GetRarityHex(offer.item.rarity);
                    offerLabels[i].text = hasPriceTexts
                        ? (qty > 1 ? $"<b><color=#{hex}>{qty}x {offer.item.displayName}</color></b>" : $"<b><color=#{hex}>{offer.item.displayName}</color></b>")
                        : $"{qty}x {offer.item.displayName} — {offer.price} {curr}";
                }

                if (offerPriceTexts != null && i < offerPriceTexts.Length && offerPriceTexts[i] != null)
                {
                    offerPriceTexts[i].text = $"{offer.price}";
                    offerPriceTexts[i].color = isGold
                        ? new Color(1f, 0.87f, 0.34f, 1f)
                        : new Color(0.32f, 0.94f, 0.82f, 1f);
                }

                if (offerCurrencyIcons != null && i < offerCurrencyIcons.Length && offerCurrencyIcons[i] != null)
                {
                    offerCurrencyIcons[i].enabled = currSprite != null;
                    offerCurrencyIcons[i].sprite = currSprite;
                    offerCurrencyIcons[i].preserveAspect = true;
                }
            }
        }

        private void RefreshSellHint()
        {
            if (sellSelectedButton == null) return;
            bool allow = _activeCatalog != null && _activeCatalog.allowSellBackpack;
            sellSelectedButton.gameObject.SetActive(allow);
            if (!allow || sellLabel == null) return;

            int sellIdx = FindFirstSellableBackpackSlot(out ItemDataSO item);
            if (sellItemIcon != null)
            {
                sellItemIcon.enabled = sellIdx >= 0 && item != null && item.icon != null;
                sellItemIcon.sprite = sellIdx >= 0 && item != null ? item.icon : null;
                sellItemIcon.preserveAspect = true;
            }
            bool available = sellIdx >= 0 && item != null;
            if (_sellPrice != null)
            {
                _sellPrice.gameObject.SetActive(available);
                var margin = sellLabel.margin;
                margin.z = available ? 110 : 0;
                sellLabel.margin = margin;
                if (available) _sellPrice.text = $"+{EconomySystem.ComputeSafeSellPrice(item, GetCatalogUnitBuyPrice(item))}";
            }
            sellLabel.text = available ? $"Vender 1x {item.displayName}" : "Sin ítems vendibles en Mochila";
        }

        private void BuyOffer(int index) => BuyOfferQuantity(index, 1);

        public bool BuyOfferQuantity(int index, int bundleCount)
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            bool ok = EconomySystem.TryBuyQuantity(_activeCatalog, index, bundleCount, InventoryManager.Instance, save, out string msg);
            if (feedbackText != null) feedbackText.text = msg?.Replace("Tokens", "Fichas");
            if (ok)
            {
                GameManager.Instance?.SaveGame();
                RefreshBalance();
            }
            return ok;
        }

        private int GetCatalogUnitBuyPrice(ItemDataSO item)
        {
            if (item == null || _activeCatalog == null || _activeCatalog.offers == null
                || _activeCatalog.currencyType != MerchantCurrencyType.Gold) return 0;

            int lowest = 0;
            foreach (ShopOfferEntry offer in _activeCatalog.offers)
            {
                if (offer.item != item) continue;
                int unit = Mathf.Max(1, offer.price / Mathf.Max(1, offer.quantity));
                if (lowest == 0 || unit < lowest) lowest = unit;
            }
            return lowest;
        }

        public bool SellSlotQuantity(int backpackSlotIndex, int quantity)
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            InventoryManager inv = InventoryManager.Instance;
            ItemDataSO item = inv != null ? inv.GetSlot(InventoryContainerType.Backpack, backpackSlotIndex).item : null;
            bool ok = EconomySystem.TrySellFromSlot(backpackSlotIndex, quantity, inv, save, out string msg,
                catalogUnitBuyPrice: GetCatalogUnitBuyPrice(item));
            if (feedbackText != null) feedbackText.text = msg?.Replace("Tokens", "Fichas");
            if (ok)
            {
                GameManager.Instance?.SaveGame();
                RefreshAll();
            }
            return ok;
        }

        public bool RecoverBasicStarterTools()
        {
            if (InventoryManager.Instance == null) return false;
            bool ok = InventoryManager.Instance.TryRecoverBasicStarterTools(out string msg);
            if (feedbackText != null) feedbackText.text = msg?.Replace("Tokens", "Fichas");
            if (ok)
            {
                GameManager.Instance?.SaveGame();
                RefreshAll();
            }
            return ok;
        }

        private void HandleSellFirstMaterial()
        {
            int slotIdx = FindFirstSellableBackpackSlot(out _);
            if (slotIdx < 0) return;
            SellSlotQuantity(slotIdx, 1);
        }

        private int FindFirstSellableBackpackSlot(out ItemDataSO foundItem)
        {
            foundItem = null;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return -1;

            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.Backpack, i);
                if (!s.IsEmpty && !inv.IsItemLocked(s.item.itemId)
                    && EconomySystem.ComputeSafeSellPrice(s.item, GetCatalogUnitBuyPrice(s.item)) > 0)
                {
                    foundItem = s.item;
                    return i;
                }
            }
            return -1;
        }
    }
}
