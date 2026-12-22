using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    public readonly struct MissingIngredientInfo
    {
        public ItemDataSO Item { get; }
        public int MissingQuantity { get; }
        public string SourceHint { get; }

        public MissingIngredientInfo(ItemDataSO item, int missingQuantity, string sourceHint)
        {
            Item = item;
            MissingQuantity = missingQuantity;
            SourceHint = sourceHint;
        }
    }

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
        private readonly List<InventoryItemDelta> _tempRemove = new(4);
        private readonly List<InventoryItemDelta> _tempAdd = new(1);

        public CombinationSystem(RecipeDatabaseSO recipeDatabase)
        {
            _recipeDatabase = recipeDatabase;
        }

        public static string NormalizeBookId(string bookId)
        {
            if (string.IsNullOrWhiteSpace(bookId)) return string.Empty;
            string trimmed = bookId.Trim();
            if (string.Equals(trimmed, "combo_book_1", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "book_1", StringComparison.OrdinalIgnoreCase))
            {
                return "book_1";
            }
            if (string.Equals(trimmed, "combo_book_2", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "book_2", StringComparison.OrdinalIgnoreCase))
            {
                return "book_2";
            }
            return trimmed;
        }

        public static bool HasRequiredBook(CombinationRecipeSO recipe, string activeBookId)
        {
            if (recipe == null) return false;
            string req = NormalizeBookId(recipe.requiredBookId);
            if (string.IsNullOrEmpty(req)) return true;
            return string.Equals(NormalizeBookId(activeBookId), req, StringComparison.Ordinal);
        }

        public static bool CanCraftRecipe(
            InventoryManager inventory,
            CombinationRecipeSO recipe,
            string activeBookId,
            out string blockReason,
            bool checkSpace = false)
        {
            if (inventory == null || recipe == null || recipe.resultItem == null || recipe.resultQuantity <= 0 || recipe.ingredients == null || recipe.ingredients.Length == 0)
            {
                blockReason = "Receta o inventario no disponible.";
                return false;
            }

            if (!HasRequiredBook(recipe, activeBookId))
            {
                string req = NormalizeBookId(recipe.requiredBookId);
                string bookLabel = req == "book_2" ? "Libro II" : "Libro I";
                blockReason = $"Requiere activar {bookLabel} desde la Hotbar.";
                return false;
            }

            var reqList = new List<ItemDataSO>(recipe.ingredients.Length);
            CollectNonNull(recipe.ingredients, reqList);
            if (reqList.Count < 2 || reqList.Count > 3 || !HasAllIngredients(inventory, reqList))
            {
                blockReason = "Faltan materiales.";
                return false;
            }

            if (checkSpace)
            {
                var toRemove = new List<InventoryItemDelta>(reqList.Count);
                for (int i = 0; i < reqList.Count; i++)
                {
                    toRemove.Add(new InventoryItemDelta(reqList[i], 1));
                }
                var toAdd = new[] { new InventoryItemDelta(recipe.resultItem, Mathf.Max(1, recipe.resultQuantity)) };
                if (!inventory.CanFitTransaction(toRemove, toAdd))
                {
                    blockReason = "Mochila llena: libera espacio para recibir el objeto.";
                    return false;
                }
            }

            blockReason = string.Empty;
            return true;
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

            CombinationRecipeSO matched = FindMatchingRecipe(_tempProvided);
            if (matched == null || matched.resultItem == null)
            {
                return new CombinationPreview(false, null, null, 0, 0, 0, 0, 0, false);
            }

            string normalizedRequired = NormalizeBookId(matched.requiredBookId);
            string normalizedActive = NormalizeBookId(activeBookId);
            bool requiresBook = !string.IsNullOrEmpty(normalizedRequired);
            bool bookActive = !string.IsNullOrEmpty(normalizedActive);
            bool bookMatches = !requiresBook || string.Equals(normalizedActive, normalizedRequired, StringComparison.Ordinal);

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

        public CombinationAttemptResult TryDirectCraft(InventoryManager inventory, CombinationRecipeSO recipe, string activeBookIdOverride = null)
        {
            if (inventory == null || recipe == null || recipe.resultItem == null || recipe.ingredients == null)
            {
                return new CombinationAttemptResult(false, false, null, 0, 0, 0, "Receta o inventario no disponible.");
            }

            string activeBook = NormalizeBookId(activeBookIdOverride ?? inventory.ActiveCombinationBookId);
            if (!CanCraftRecipe(inventory, recipe, activeBook, out string blockReason, checkSpace: true))
            {
                return new CombinationAttemptResult(false, false, recipe.resultItem, 0, 0, 100, blockReason);
            }

            _tempProvided.Clear();
            CollectNonNull(recipe.ingredients, _tempProvided);
            _tempRemove.Clear();
            for (int i = 0; i < _tempProvided.Count; i++)
            {
                _tempRemove.Add(new InventoryItemDelta(_tempProvided[i], 1));
            }
            int qty = Mathf.Max(1, recipe.resultQuantity);
            _tempAdd.Clear();
            _tempAdd.Add(new InventoryItemDelta(recipe.resultItem, qty));

            if (!inventory.TryExecuteTransaction(_tempRemove, _tempAdd, out string txError))
            {
                return new CombinationAttemptResult(false, false, recipe.resultItem, 0, 0, 100, txError);
            }

            RecordDiscoveredRecipe(recipe.recipeId);

            string msg = $"¡Creaste {qty}x {recipe.resultItem.displayName}!";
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

            string normalizedBook = NormalizeBookId(activeBookId);
            bool hasScroll = scrollItem != null && scrollItem.category == ItemCategory.Scroll;
            CombinationPreview preview = Preview(ingredients, hasScroll, normalizedBook);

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

            _tempRemove.Clear();
            for (int i = 0; i < _tempProvided.Count; i++)
            {
                _tempRemove.Add(new InventoryItemDelta(_tempProvided[i], 1));
            }
            if (hasScroll)
            {
                _tempRemove.Add(new InventoryItemDelta(scrollItem, 1));
            }
            _tempAdd.Clear();
            _tempAdd.Add(new InventoryItemDelta(preview.ResultItem, preview.ResultQuantity));

            if (!inventory.CanFitTransaction(_tempRemove, _tempAdd))
            {
                return new CombinationAttemptResult(false, false, preview.ResultItem, 0, 0, preview.TotalSuccessRate,
                    "Mochila llena: libera espacio para recibir el objeto.");
            }

            int clampedRoll = Mathf.Clamp(roll0To99, 0, 99);
            bool success = clampedRoll < preview.TotalSuccessRate;

            if (success)
            {
                if (!inventory.TryExecuteTransaction(_tempRemove, _tempAdd, out string txError))
                {
                    return new CombinationAttemptResult(false, false, preview.ResultItem, 0, 0, preview.TotalSuccessRate, txError);
                }
                RecordDiscoveredRecipe(preview.Recipe.recipeId);
                string msg = $"¡Éxito! Creaste {preview.ResultQuantity}x {preview.ResultItem.displayName}.";
                EventBus.Publish(new CombinationResultEvent(
                    true,
                    preview.ResultItem.displayName,
                    preview.ResultQuantity,
                    msg,
                    preview.ResultItem.itemId,
                    normalizedBook));
                return new CombinationAttemptResult(true, true, preview.ResultItem, preview.ResultQuantity, clampedRoll, preview.TotalSuccessRate, msg);
            }
            else
            {
                inventory.TryExecuteTransaction(_tempRemove, null, out _);
                string msg = $"Combinación fallida ({preview.TotalSuccessRate}% de éxito). Ingredientes consumidos.";
                EventBus.Publish(new CombinationResultEvent(false, preview.ResultItem.displayName, 0, msg));
                return new CombinationAttemptResult(true, false, null, 0, clampedRoll, preview.TotalSuccessRate, msg);
            }
        }

        private CombinationRecipeSO FindMatchingRecipe(List<ItemDataSO> provided)
        {
            List<CombinationRecipeSO> recipes = _recipeDatabase.combinationRecipes;
            for (int i = 0; i < recipes.Count; i++)
            {
                CombinationRecipeSO recipe = recipes[i];
                if (recipe == null || recipe.ingredients == null || recipe.resultItem == null || recipe.resultQuantity <= 0)
                {
                    continue;
                }

                CollectNonNull(recipe.ingredients, _tempExpected);
                if (_tempExpected.Count != provided.Count) continue;
                if (recipe.isOrderSensitive
                    ? MatchesOrdered(provided, _tempExpected)
                    : MatchesUnordered(provided, _tempExpected))
                {
                    return recipe;
                }
            }
            return null;
        }

        private static bool MatchesOrdered(List<ItemDataSO> provided, List<ItemDataSO> expected)
        {
            for (int i = 0; i < provided.Count; i++)
            {
                if (provided[i] != expected[i]) return false;
            }
            return true;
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

        public static List<MissingIngredientInfo> GetMissingIngredients(InventoryManager inventory, CombinationRecipeSO recipe)
        {
            var missing = new List<MissingIngredientInfo>();
            if (recipe == null || recipe.ingredients == null) return missing;

            var neededByItem = new Dictionary<ItemDataSO, int>();
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                ItemDataSO ing = recipe.ingredients[i];
                if (ing == null) continue;
                neededByItem[ing] = neededByItem.TryGetValue(ing, out int cur) ? cur + 1 : 1;
            }

            foreach (KeyValuePair<ItemDataSO, int> kv in neededByItem)
            {
                int owned = inventory != null ? inventory.GetItemCount(kv.Key) : 0;
                if (owned < kv.Value)
                {
                    missing.Add(new MissingIngredientInfo(
                        kv.Key,
                        kv.Value - owned,
                        ItemDataSO.ResolveMaterialSourceHint(kv.Key)));
                }
            }
            return missing;
        }

        public static int GetMaxCraftableQuantity(InventoryManager inventory, CombinationRecipeSO recipe, string activeBookId)
        {
            if (inventory == null || recipe == null || recipe.resultItem == null || recipe.resultQuantity <= 0 || recipe.ingredients == null || recipe.ingredients.Length == 0)
                return 0;
            if (!HasRequiredBook(recipe, activeBookId))
                return 0;

            int ingredientCount = 0;
            var neededByItem = new Dictionary<ItemDataSO, int>();
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                ItemDataSO ing = recipe.ingredients[i];
                if (ing == null) continue;
                ingredientCount++;
                neededByItem[ing] = neededByItem.TryGetValue(ing, out int cur) ? cur + 1 : 1;
            }
            if (ingredientCount < 2 || ingredientCount > 3) return 0;

            int maxByIngredients = int.MaxValue;
            foreach (KeyValuePair<ItemDataSO, int> kv in neededByItem)
            {
                int owned = inventory.GetItemCount(kv.Key);
                maxByIngredients = Mathf.Min(maxByIngredients, owned / kv.Value);
            }
            return maxByIngredients == int.MaxValue ? 0 : maxByIngredients;
        }

        public static int TryDirectCraftBatch(
            InventoryManager inventory,
            CombinationRecipeSO recipe,
            int requestedCount,
            string activeBookId,
            PlayerSaveData save,
            out string statusMessage)
        {
            if (inventory == null || recipe == null || recipe.resultItem == null)
            {
                statusMessage = "Receta o inventario inválido.";
                return 0;
            }
            if (!HasRequiredBook(recipe, activeBookId))
            {
                statusMessage = "Activa el libro requerido en tu Hotbar.";
                return 0;
            }

            int maxPossible = GetMaxCraftableQuantity(inventory, recipe, activeBookId);
            int target = Mathf.Min(Mathf.Max(1, requestedCount), maxPossible);
            if (target <= 0)
            {
                statusMessage = "Faltan materiales para fabricar.";
                return 0;
            }

            var toRemove = new List<InventoryItemDelta>(recipe.ingredients.Length);
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                if (recipe.ingredients[i] != null)
                {
                    toRemove.Add(new InventoryItemDelta(recipe.ingredients[i], 1));
                }
            }
            var toAdd = new[] { new InventoryItemDelta(recipe.resultItem, Mathf.Max(1, recipe.resultQuantity)) };

            int crafted = 0;
            for (int c = 0; c < target; c++)
            {
                if (!inventory.TryExecuteTransaction(toRemove, toAdd, out _))
                {
                    break;
                }
                crafted++;
            }

            if (crafted > 0)
            {
                if (save != null && !string.IsNullOrEmpty(recipe.recipeId))
                {
                    save.discoveredRecipeIds ??= new List<string>();
                    if (!save.discoveredRecipeIds.Contains(recipe.recipeId))
                    {
                        save.discoveredRecipeIds.Add(recipe.recipeId);
                    }
                }
                RecordDiscoveredRecipe(recipe.recipeId);
                int quantity = crafted * recipe.resultQuantity;
                statusMessage = $"Fabricado {quantity}x {recipe.resultItem.displayName}.";
                EventBus.Publish(new CombinationResultEvent(true, recipe.resultItem.displayName, quantity,
                    statusMessage, recipe.resultItem.itemId, NormalizeBookId(activeBookId)));
            }
            else
            {
                statusMessage = "Mochila llena: libera espacio para recibir el objeto.";
            }

            return crafted;
        }

        public static bool IsFavoriteRecipe(PlayerSaveData save, string recipeId)
        {
            if (save == null || string.IsNullOrEmpty(recipeId) || save.favoriteRecipeIds == null) return false;
            return save.favoriteRecipeIds.Contains(recipeId);
        }

        public static bool ToggleFavoriteRecipe(PlayerSaveData save, string recipeId)
        {
            if (save == null || string.IsNullOrEmpty(recipeId)) return false;
            save.favoriteRecipeIds ??= new List<string>();
            if (save.favoriteRecipeIds.Contains(recipeId))
            {
                save.favoriteRecipeIds.Remove(recipeId);
                save.SyncRootToActiveCharacterSlot();
                return false;
            }
            save.favoriteRecipeIds.Add(recipeId);
            save.SyncRootToActiveCharacterSlot();
            return true;
        }
    }
}
