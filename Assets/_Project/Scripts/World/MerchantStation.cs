using PixelFrontier.Inventory;
using PixelFrontier.UI;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class MerchantStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private string merchantName = "Mercader General";
        [SerializeField] private MerchantCatalogSO catalog;
        [SerializeField] private ShopUI shopUI;

        public string InteractPrompt => $"[E] {merchantName}";
        public Transform Transform => transform;

        public void Configure(string title, MerchantCatalogSO merchantCatalog, ShopUI ui)
        {
            merchantName = title;
            catalog = merchantCatalog;
            shopUI = ui;
        }

        public void Interact(GameObject interactor)
        {
            if (shopUI != null && catalog != null)
            {
                shopUI.OpenWithCatalog(catalog);
            }
        }
    }
}
