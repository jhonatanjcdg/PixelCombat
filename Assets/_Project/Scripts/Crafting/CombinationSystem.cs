using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    public readonly struct CombinationPreview
    {
        public bool IsKnown { get; }
        public CombinationRecipeSO Recipe { get; }
        public ItemDataSO ResultItem { get; }
        public int ResultQuantity { get; }
        public int BaseSuccessRate { get; }
        public int ScrollBonus { get; }
        public int BookBonus { get; }
        public int TotalSuccessRate { get; }
        public bool MissingRequiredBook { get; }

        public CombinationPreview(
            bool isKnown,
            CombinationRecipeSO recipe,
            ItemDataSO resultItem,
            int resultQuantity,
            int baseSuccessRate,
            int scrollBonus,
            int bookBonus,
            int totalSuccessRate,
            bool missingRequiredBook)
        {
            IsKnown = isKnown;
            Recipe = recipe;
            ResultItem = resultItem;
            ResultQuantity = resultQuantity;
            BaseSuccessRate = baseSuccessRate;
            ScrollBonus = scrollBonus;
            BookBonus = bookBonus;
            TotalSuccessRate = totalSuccessRate;
            MissingRequiredBook = missingRequiredBook;
        }
    }

    public readonly struct CombinationAttemptResult
    {
        public bool Executed { get; }
        public bool Success { get; }
        public ItemDataSO ResultItem { get; }
        public int ResultQuantity { get; }
        public int RollUsed { get; }
        public int TargetRate { get; }
        public string Message { get; }

        public CombinationAttemptResult(
            bool executed,
            bool success,
            ItemDataSO resultItem,
            int resultQuantity,
            int rollUsed,
            int targetRate,
            string message)
        {
            Executed = executed;
            Success = success;
            ResultItem = resultItem;
            ResultQuantity = resultQuantity;
            RollUsed = rollUsed;
            TargetRate = targetRate;
            Message = message;
        }
    }

    /// <summary>
    /// Implements GDD 6.1 Combination Crafting:
    /// 2-3 ingredient slots + optional Scroll (+35%) + Book (+50%), capped at 100%.
    /// </summary>
    public sealed class CombinationSystem
    {
        public const int ScrollSuccessBonus = 35;
        public const int BookSuccessBonus = 50;
        public const int MaxSuccessRate = 100;

        private readonly RecipeDatabaseSO _recipeDatabase;
        private readonly List<ItemDataSO> _tempProvided = new(3);
        private readonly List<ItemDataSO> _tempExpected = new(3);

        public CombinationSystem(RecipeDatabaseSO recipeDatabase)
        {
            _recipeDatabase = recipeDatabase;
        }

        public CombinationPreview Preview(ItemDataSO[] ingredients, bool hasScroll, string activeBookId)
        {
            if (_recipeDatabase == null || ingredients == null)
            {
                return new CombinationPreview(false, null, null, 0, 0, 0, 0, 0, false);
            }

            CollectNonNull(ingredients, _tempProvided);
            if (_tempProvided.Count < 2 || _tempProvided.Count > 3)
            {
                return new CombinationPreview(false, null, null, 0, 0, 0, 0, 0, false);
            }

            CombinationRecipeSO matched = FindMatchingRecipe(ingredients, _tempProvided);
            if (matched == null || matched.resultItem == null)
            {
                return new CombinationPreview(false, null, null, 0, 0, 0, 0, 0, false);
            }

            bool requiresBook = !string.IsNullOrEmpty(matched.requiredBookId);
            bool bookActive = !string.IsNullOrEmpty(activeBookId);
            bool bookMatches = !requiresBook || string.Equals(activeBookId, matched.requiredBookId, StringComparison.Ordinal);

            int scrollBonus = hasScroll ? ScrollSuccessBonus : 0;
            int bookBonus = (bookActive && bookMatches) ? BookSuccessBonus : 0;
            int totalRate = Mathf.Clamp(matched.baseSuccessRate + scrollBonus + bookBonus, 0, MaxSuccessRate);

            return new CombinationPreview(
                isKnown: true,
                recipe: matched,
                resultItem: matched.resultItem,
                resultQuantity: Mathf.Max(1, matched.resultQuantity),
                baseSuccessRate: matched.baseSuccessRate,
                scrollBonus: scrollBonus,
                bookBonus: bookBonus,
                totalSuccessRate: totalRate,
                missingRequiredBook: requiresBook && !bookMatches);
        }

        public CombinationAttemptResult TryDirectCraft(InventoryManager inventory, CombinationRecipeSO recipe)
        {
            if (inventory == null || recipe == null || recipe.resultItem == null || recipe.ingredients == null)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, 0, "Receta o inventario no disponible.");
            }

            _tempProvided.Clear();
            CollectNonNull(recipe.ingredients, _tempProvided);
            if (_tempProvided.Count == 0 || !HasAllIngredients(inventory, _tempProvided))
            {
                return new CombinationAttemptResult(false, false, recipe.resultItem, 0, 0, 100, "Faltan materiales.");
            }

            for (int i = 0; i < _tempProvided.Count; i++)
            {
                inventory.RemoveItem(_tempProvided[i], 1);
            }

            int qty = Mathf.Max(1, recipe.resultQuantity);
            inventory.AddItem(recipe.resultItem, qty);
            RecordDiscoveredRecipe(recipe.recipeId);

            string msg = $"¡Creaste {qty}x {recipe.resultItem.displayName}!";
            string activeBook = inventory.ActiveCombinationBookId;
            EventBus.Publish(new CombinationResultEvent(true, recipe.resultItem.displayName, qty, msg, recipe.resultItem.itemId, activeBook));
            return new CombinationAttemptResult(true, true, recipe.resultItem, qty, 0, 100, msg);
        }

        public CombinationAttemptResult TryCombine(
            InventoryManager inventory,
            ItemDataSO[] ingredients,
            ItemDataSO scrollItem,
            string activeBookId)
        {
            int roll = UnityEngine.Random.Range(0, 100);
            return TryCombineDeterministic(inventory, ingredients, scrollItem, activeBookId, roll);
        }

        public CombinationAttemptResult TryCombineDeterministic(
            InventoryManager inventory,
            ItemDataSO[] ingredients,
            ItemDataSO scrollItem,
            string activeBookId,
            int roll0To99)
        {
            if (inventory == null)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, 0, "Inventario no disponible.");
            }

            bool hasScroll = scrollItem != null && scrollItem.category == ItemCategory.Scroll;
            CombinationPreview preview = Preview(ingredients, hasScroll, activeBookId);

            if (!preview.IsKnown)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, 0, "Receta desconocida.");
            }

            if (preview.MissingRequiredBook)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, preview.TotalSuccessRate,
                    "Requiere activar el Libro de Combinación correspondiente desde la Hotbar.");
            }

            // Validate required counts (handles duplicate ingredients like Madera + Madera).
            CollectNonNull(ingredients, _tempProvided);
            if (!HasAllIngredients(inventory, _tempProvided))
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, preview.TotalSuccessRate,
                    "Faltan ingredientes en el inventario.");
            }

            if (hasScroll && inventory.GetItemCount(scrollItem) < 1)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, preview.TotalSuccessRate,
                    "No tienes Pergamino de Combinación en el inventario.");
            }

            // Consume ingredients and scroll.
            for (int i = 0; i < _tempProvided.Count; i++)
            {
                inventory.RemoveItem(_tempProvided[i], 1);
            }
            if (hasScroll)
            {
                inventory.RemoveItem(scrollItem, 1);
            }

            int clampedRoll = Mathf.Clamp(roll0To99, 0, 99);
            bool success = clampedRoll < preview.TotalSuccessRate;

            if (success)
            {
                inventory.AddItem(preview.ResultItem, preview.ResultQuantity);
                RecordDiscoveredRecipe(preview.Recipe.recipeId);
                string msg = $"¡Éxito! Creaste {preview.ResultQuantity}x {preview.ResultItem.displayName}.";
                EventBus.Publish(new CombinationResultEvent(
                    true,
                    preview.ResultItem.displayName,
                    preview.ResultQuantity,
                    msg,
                    preview.ResultItem.itemId,
                    activeBookId));
                return new CombinationAttemptResult(true, true, preview.ResultItem, preview.ResultQuantity, clampedRoll, preview.TotalSuccessRate, msg);
            }
            else
            {
                string msg = $"Combinación fallida ({preview.TotalSuccessRate}% de éxito). Ingredientes consumidos.";
                EventBus.Publish(new CombinationResultEvent(false, preview.ResultItem.displayName, 0, msg));
                return new CombinationAttemptResult(true, false, null, 0, clampedRoll, preview.TotalSuccessRate, msg);
            }
        }

        private CombinationRecipeSO FindMatchingRecipe(ItemDataSO[] rawSlots, List<ItemDataSO> provided)
        {
            List<CombinationRecipeSO> recipes = _recipeDatabase.combinationRecipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                CombinationRecipeSO recipe = recipes[i];
                if (recipe == null || recipe.ingredients == null || recipe.ingredients.Length != provided.Count)
                {
                    continue;
                }

                if (recipe.isOrderSensitive)
                {
                    if (MatchesOrdered(rawSlots, recipe.ingredients))
                    {
                        return recipe;
                    }
                }
                else
                {
                    CollectNonNull(recipe.ingredients, _tempExpected);
                    if (_tempExpected.Count == provided.Count && MatchesUnordered(provided, _tempExpected))
                    {
                        return recipe;
                    }
                }
            }
            return null;
        }

        private static bool MatchesOrdered(ItemDataSO[] rawSlots, ItemDataSO[] expected)
        {
            int eIdx = 0;
            for (int i = 0; i < rawSlots.Length && eIdx < expected.Length; i++)
            {
                if (rawSlots[i] == null) continue;
                if (rawSlots[i] != expected[eIdx]) return false;
                eIdx++;
            }
            return eIdx == expected.Length;
        }

        private static bool MatchesUnordered(List<ItemDataSO> provided, List<ItemDataSO> expected)
        {
            // Max 3 elements; simple matched-bitmask check avoids allocations.
            int usedMask = 0;
            for (int i = 0; i < provided.Count; i++)
            {
                bool found = false;
                for (int j = 0; j < expected.Count; j++)
                {
                    if ((usedMask & (1 << j)) == 0 && provided[i] == expected[j])
                    {
                        usedMask |= (1 << j);
                        found = true;
                        break;
                    }
                }
                if (!found) return false;
            }
            return true;
        }

        private static void CollectNonNull(ItemDataSO[] source, List<ItemDataSO> target)
        {
            target.Clear();
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] != null)
                {
                    target.Add(source[i]);
                }
            }
        }

        private static bool HasAllIngredients(InventoryManager inventory, List<ItemDataSO> required)
        {
            for (int i = 0; i < required.Count; i++)
            {
                ItemDataSO item = required[i];
                int needed = 0;
                for (int j = 0; j < required.Count; j++)
                {
                    if (required[j] == item) needed++;
                }
                if (inventory.GetItemCount(item) < needed)
                {
                    return false;
                }
            }
            return true;
        }

        private static void RecordDiscoveredRecipe(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (save != null && !save.discoveredRecipeIds.Contains(recipeId))
            {
                save.discoveredRecipeIds.Add(recipeId);
            }
        }
    }
}
