using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    /// <summary>
    /// Phase 4 Balanced Economy:
    /// - Rarity & utility-based pricing
    /// - Strict anti-arbitrage (sellPrice strictly below buyPrice)
    /// - Atomic bulk buy/sell transactions (no dupes, no charge without delivery)
    /// - Deterministic rotating merchant offers
    /// </summary>
    public static class EconomySystem
    {
        public static float GetRarityPriceMultiplier(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Uncommon => 1.35f,
                ItemRarity.Rare => 2.00f,
                ItemRarity.Epic => 3.20f,
                ItemRarity.Legendary => 5.00f,
                ItemRarity.Mythic => 8.00f,
                _ => 1.00f
            };
        }

        public static int ComputeRecommendedBuyPrice(ItemDataSO item)
        {
            if (item == null) return 0;
            int utility = 10
                + item.bonusATK * 4
                + item.bonusDEF * 4
                + item.bonusHP / 2
                + item.bonusMP
                + item.healAmount / 3
                + item.toolTier * 25;
            return Mathf.Max(5, Mathf.RoundToInt(utility * GetRarityPriceMultiplier(item.rarity)));
        }

        public static int ComputeSafeSellPrice(ItemDataSO item, int catalogUnitBuyPrice = 0)
        {
            if (item == null || item.sellPrice <= 0) return 0;
            if (catalogUnitBuyPrice > 0)
            {
                int cap = catalogUnitBuyPrice / 2;
                return Mathf.Min(item.sellPrice, cap);
            }
            return item.sellPrice;
        }

        public static bool ValidateCatalogNoArbitrage(MerchantCatalogSO catalog, out List<string> violations)
        {
            violations = new List<string>();
            if (catalog == null || catalog.offers == null) return true;
            if (catalog.currencyType != MerchantCurrencyType.Gold) return true;

            for (int i = 0; i < catalog.offers.Count; i++)
            {
                ShopOfferEntry offer = catalog.offers[i];
                if (offer.item == null || offer.price <= 0) continue;
                int qty = Mathf.Max(1, offer.quantity);
                int totalSellValue = Mathf.Max(0, offer.item.sellPrice) * qty;
                if (totalSellValue >= offer.price)
                {
                    violations.Add($"{catalog.name}[{i}] {offer.item.itemId}: sell={totalSellValue} >= buy={offer.price}");
                }
            }
            return violations.Count == 0;
        }

        public static List<ShopOfferEntry> GetRotatingOffers(MerchantCatalogSO catalog, int rotationSeed, int maxCount)
        {
            var result = new List<ShopOfferEntry>();
            if (catalog == null || catalog.offers == null || catalog.offers.Count == 0 || maxCount <= 0)
                return result;

            var pool = new List<ShopOfferEntry>(catalog.offers.Count);
            for (int i = 0; i < catalog.offers.Count; i++)
            {
                if (catalog.offers[i].item != null) pool.Add(catalog.offers[i]);
            }

            var rng = new System.Random(rotationSeed);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int swapIdx = rng.Next(i + 1);
                (pool[i], pool[swapIdx]) = (pool[swapIdx], pool[i]);
            }

            int take = Mathf.Min(maxCount, pool.Count);
            for (int i = 0; i < take; i++)
            {
                result.Add(pool[i]);
            }
            return result;
        }

        public static bool TryBuyQuantity(
            MerchantCatalogSO catalog,
            int offerIndex,
            int bundleCount,
            InventoryManager inv,
            PlayerSaveData save,
            out string statusMessage)
        {
            if (catalog == null || catalog.offers == null || offerIndex < 0 || offerIndex >= catalog.offers.Count)
            {
                statusMessage = "Oferta no disponible.";
                return false;
            }
            ShopOfferEntry offer = catalog.offers[offerIndex];
            if (offer.item == null || inv == null || save == null)
            {
                statusMessage = "Tienda o inventario no disponible.";
                return false;
            }

            long bundles = Mathf.Max(1, bundleCount);
            long quantity = Mathf.Max(1, offer.quantity) * bundles;
            long cost = Mathf.Max(0, offer.price) * bundles;
            if (quantity > int.MaxValue || cost > int.MaxValue)
            {
                statusMessage = "La cantidad o el coste de la compra supera el límite permitido.";
                return false;
            }
            int totalQty = (int)quantity;
            int totalCost = (int)cost;

            if (!inv.CanFitItem(offer.item, totalQty))
            {
                statusMessage = "Mochila llena: libera espacio para comprar.";
                return false;
            }

            if (catalog.currencyType == MerchantCurrencyType.Gold)
            {
                if (save.gold < totalCost)
                {
                    statusMessage = "Oro insuficiente.";
                    return false;
                }
                save.gold -= totalCost;
            }
            else
            {
                if (save.survivalTokens < totalCost)
                {
                    statusMessage = "Tokens de Supervivencia insuficientes.";
                    return false;
                }
                save.survivalTokens -= totalCost;
            }

            int leftover = inv.AddItem(offer.item, totalQty);
            if (leftover > 0)
            {
                // Safety refund if external state prevented full delivery
                if (catalog.currencyType == MerchantCurrencyType.Gold) save.gold += totalCost;
                else save.survivalTokens += totalCost;
                statusMessage = "No se pudo completar la entrega.";
                return false;
            }

            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            statusMessage = $"Compraste {totalQty}x {offer.item.displayName}.";
            return true;
        }

        public static bool TrySellFromSlot(
            int backpackSlotIndex,
            int requestedQty,
            InventoryManager inv,
            PlayerSaveData save,
            out string statusMessage,
            int catalogUnitBuyPrice = 0)
        {
            if (inv == null || save == null)
            {
                statusMessage = "Inventario no disponible.";
                return false;
            }
            InventorySlot slot = inv.GetSlot(InventoryContainerType.Backpack, backpackSlotIndex);
            if (slot.IsEmpty)
            {
                statusMessage = "Ranura vacía.";
                return false;
            }
            if (inv.IsItemLocked(slot.item.itemId))
            {
                statusMessage = $"Objeto bloqueado: {slot.item.displayName}.";
                return false;
            }

            int unitSell = ComputeSafeSellPrice(slot.item, catalogUnitBuyPrice);
            if (unitSell <= 0)
            {
                statusMessage = $"{slot.item.displayName} no se puede vender.";
                return false;
            }

            int qty = Mathf.Clamp(requestedQty, 1, slot.quantity);
            if (!inv.RemoveFromSlot(InventoryContainerType.Backpack, backpackSlotIndex, qty))
            {
                statusMessage = "No se pudo retirar el objeto de la mochila.";
                return false;
            }

            int earned = unitSell * qty;
            save.gold += earned;
            EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            statusMessage = $"Vendiste {qty}x {slot.item.displayName} por {earned} Oro.";
            return true;
        }
    }
}
