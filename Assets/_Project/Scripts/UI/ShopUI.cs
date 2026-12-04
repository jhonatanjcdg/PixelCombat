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
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("Buy Offers (up to 9)")]
        [SerializeField] private UnityEngine.UI.Button[] offerButtons;
        [SerializeField] private TextMeshProUGUI[] offerLabels;

        [Header("Sell First Backpack Item")]
        [SerializeField] private UnityEngine.UI.Button sellSelectedButton;
        [SerializeField] private TextMeshProUGUI sellLabel;

        private MerchantCatalogSO _activeCatalog;

        private void Awake()
        {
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
            if (currencyBalanceText == null) return;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            int gold = save != null ? save.gold : 0;
            int tokens = save != null ? save.survivalTokens : 0;
            currencyBalanceText.text = $"Oro: {gold}  |  Tokens Supervivencia: {tokens}";
        }

        private void RefreshOffers()
        {
            if (_activeCatalog == null || offerButtons == null) return;

            string curr = _activeCatalog.currencyType == MerchantCurrencyType.Gold ? "Oro" : "Tokens";
            for (int i = 0; i < offerButtons.Length; i++)
            {
                bool has = _activeCatalog.offers != null && i < _activeCatalog.offers.Count && _activeCatalog.offers[i].item != null;
                if (offerButtons[i] != null) offerButtons[i].gameObject.SetActive(has);

                if (has && offerLabels != null && i < offerLabels.Length && offerLabels[i] != null)
                {
                    ShopOfferEntry offer = _activeCatalog.offers[i];
                    int qty = Mathf.Max(1, offer.quantity);
                    offerLabels[i].text = $"{qty}x {offer.item.displayName} — {offer.price} {curr}";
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
