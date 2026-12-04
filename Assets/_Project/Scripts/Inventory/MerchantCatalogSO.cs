using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    public enum MerchantCurrencyType
    {
        Gold,
        SurvivalTokens
    }

    [Serializable]
    public struct ShopOfferEntry
    {
        public ItemDataSO item;
        public int price;
        public int quantity;
    }

    [CreateAssetMenu(menuName = "PixelFrontier/MerchantCatalog")]
    public class MerchantCatalogSO : ScriptableObject
    {
        public string merchantTitle = "Mercader";
        public MerchantCurrencyType currencyType = MerchantCurrencyType.Gold;
        public bool allowSellBackpack = true;
        public List<ShopOfferEntry> offers = new();
    }
}
