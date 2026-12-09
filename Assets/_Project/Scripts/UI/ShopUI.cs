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

        [Header("Buy Offers (up to 9 Visual Cards)")]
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

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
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

            if (titleText != null) titleText.text = _activeCatalog.merchantTitle;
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
                currencyBalanceText.text = $"Oro: {gold}  |  Tokens: {tokens}";
            }
        }

        private void RefreshOffers()
        {
            if (_activeCatalog == null || offerButtons == null) return;

            bool isGold = _activeCatalog.currencyType == MerchantCurrencyType.Gold;
            string curr = isGold ? "Oro" : "Tokens";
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
            sellLabel.text = sellIdx >= 0
                ? $"Vender 1x {item.displayName} (+{Mathf.Max(1, item.sellPrice)} Oro)"
                : "Sin ítems vendibles en Mochila";
        }

        private void BuyOffer(int index)
        {
            if (_activeCatalog == null || _activeCatalog.offers == null || index < 0 || index >= _activeCatalog.offers.Count) return;

            ShopOfferEntry offer = _activeCatalog.offers[index];
            if (offer.item == null || InventoryManager.Instance == null || GameManager.Instance == null) return;

            PlayerSaveData save = GameManager.Instance.CurrentSaveData;
            if (save == null) return;

            if (_activeCatalog.currencyType == MerchantCurrencyType.Gold)
            {
                if (save.gold < offer.price)
                {
                    if (feedbackText != null) feedbackText.text = "Oro insuficiente.";
                    return;
                }
                save.gold -= offer.price;
            }
            else
            {
                if (save.survivalTokens < offer.price)
                {
                    if (feedbackText != null) feedbackText.text = "Tokens de Supervivencia insuficientes.";
                    return;
                }
                save.survivalTokens -= offer.price;
            }

            int qty = Mathf.Max(1, offer.quantity);
            InventoryManager.Instance.AddItem(offer.item, qty);
            GameManager.Instance.SaveGame();
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));

            if (feedbackText != null) feedbackText.text = $"Compraste {qty}x {offer.item.displayName}.";
            RefreshBalance();
        }

        private void HandleSellFirstMaterial()
        {
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (inv == null || save == null) return;

            int slotIdx = FindFirstSellableBackpackSlot(out ItemDataSO item);
            if (slotIdx < 0 || item == null) return;

            if (!inv.RemoveFromSlot(InventoryContainerType.Backpack, slotIdx, 1)) return;
            int price = Mathf.Max(1, item.sellPrice);
            save.gold += price;
            GameManager.Instance.SaveGame();
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));

            if (feedbackText != null) feedbackText.text = $"Vendiste 1x {item.displayName} por {price} Oro.";
            RefreshAll();
        }

        private static int FindFirstSellableBackpackSlot(out ItemDataSO foundItem)
        {
            foundItem = null;
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return -1;

            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.Backpack, i);
                if (!s.IsEmpty && s.item.sellPrice > 0)
                {
                    foundItem = s.item;
                    return i;
                }
            }
            return -1;
        }
    }
}
