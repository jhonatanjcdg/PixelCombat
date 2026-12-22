using System;
using System.Collections.Generic;

namespace PixelFrontier.Crafting
{
    public sealed class RecipeAuditReport
    {
        public List<string> CircularRecipeIds { get; } = new();
        public List<string> UnreachableRecipes { get; } = new();
        public List<string> InvalidRecipes { get; } = new();

        public bool HasIssues =>
            CircularRecipeIds.Count > 0 ||
            UnreachableRecipes.Count > 0 ||
            InvalidRecipes.Count > 0;
    }

    /// <summary>
    /// Phase 4 automatic recipe dependency analyzer: detects circular dependencies,
    /// unreachable materials, and invalid/uncraftable recipes.
    /// </summary>
    public static class RecipeDependencyValidator
    {
        public static RecipeAuditReport Analyze(RecipeDatabaseSO db, IEnumerable<string> baseObtainableItemIds)
        {
            var report = new RecipeAuditReport();
            if (db == null) return report;

            var obtainable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (baseObtainableItemIds != null)
            {
                foreach (string id in baseObtainableItemIds)
                {
                    if (!string.IsNullOrWhiteSpace(id)) obtainable.Add(id.Trim());
                }
            }

            // Build item -> crafting edges for cycle detection
            var itemDependencies = new Dictionary<string, List<(string recipeId, List<string> inputs)>>(StringComparer.OrdinalIgnoreCase);

            if (db.combinationRecipes != null)
            {
                for (int i = 0; i < db.combinationRecipes.Count; i++)
                {
                    CombinationRecipeSO r = db.combinationRecipes[i];
                    if (r == null) continue;
                    string rid = !string.IsNullOrEmpty(r.recipeId) ? r.recipeId : r.name;
                    if (r.resultItem == null || string.IsNullOrEmpty(r.resultItem.itemId) || r.ingredients == null || r.resultQuantity <= 0)
                    {
                        report.InvalidRecipes.Add(rid);
                        continue;
                    }

                    var inputs = new List<string>(r.ingredients.Length);
                    bool missingId = false;
                    for (int j = 0; j < r.ingredients.Length; j++)
                    {
                        if (r.ingredients[j] == null) continue;
                        if (string.IsNullOrEmpty(r.ingredients[j].itemId))
                        {
                            missingId = true;
                            break;
                        }
                        inputs.Add(r.ingredients[j].itemId);
                    }
                    if (missingId || inputs.Count < 2 || inputs.Count > 3)
                    {
                        report.InvalidRecipes.Add(rid);
                        continue;
                    }

                    if (!itemDependencies.TryGetValue(r.resultItem.itemId, out var list))
                    {
                        list = new List<(string, List<string>)>();
                        itemDependencies[r.resultItem.itemId] = list;
                    }
                    list.Add((rid, inputs));
                }
            }

            if (db.smeltingRecipes != null)
            {
                for (int i = 0; i < db.smeltingRecipes.Count; i++)
                {
                    SmeltingRecipeSO s = db.smeltingRecipes[i];
                    if (s == null) continue;
                    string sid = !string.IsNullOrEmpty(s.recipeId) ? s.recipeId : s.name;
                    if (!SmeltingSystem.IsValidRecipe(s) || string.IsNullOrEmpty(s.resultItem.itemId)
                        || string.IsNullOrEmpty(s.oreItem.itemId) || string.IsNullOrEmpty(s.coalItem.itemId))
                    {
                        report.InvalidRecipes.Add(sid);
                        continue;
                    }

                    var inputs = new List<string> { s.oreItem.itemId, s.coalItem.itemId };
                    if (!itemDependencies.TryGetValue(s.resultItem.itemId, out var list))
                    {
                        list = new List<(string, List<string>)>();
                        itemDependencies[s.resultItem.itemId] = list;
                    }
                    list.Add((sid, inputs));
                }
            }

            // 1. Cycle detection (only when an item depends on itself without an alternative base source)
            var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 0=unvisited, 1=visiting, 2=done
            foreach (string outItem in itemDependencies.Keys)
            {
                if (obtainable.Contains(outItem)) continue;
                DetectCycle(outItem, itemDependencies, obtainable, state, report.CircularRecipeIds);
            }

            // 2. Fixed-point reachability
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (KeyValuePair<string, List<(string recipeId, List<string> inputs)>> kv in itemDependencies)
                {
                    if (obtainable.Contains(kv.Key)) continue;
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        List<string> inputs = kv.Value[i].inputs;
                        bool allOk = true;
                        for (int j = 0; j < inputs.Count; j++)
                        {
                            if (!obtainable.Contains(inputs[j])) { allOk = false; break; }
                        }
                        if (allOk)
                        {
                            obtainable.Add(kv.Key);
                            changed = true;
                            break;
                        }
                    }
                }
            }

            // 3. Report any recipe whose inputs never became obtainable
            foreach (KeyValuePair<string, List<(string recipeId, List<string> inputs)>> kv in itemDependencies)
            {
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    (string recipeId, List<string> inputs) = kv.Value[i];
                    for (int j = 0; j < inputs.Count; j++)
                    {
                        if (!obtainable.Contains(inputs[j]))
                        {
                            if (!report.UnreachableRecipes.Contains(recipeId))
                            {
                                report.UnreachableRecipes.Add(recipeId);
                            }
                            break;
                        }
                    }
                }
            }

            return report;
        }

        private static bool DetectCycle(
            string itemId,
            Dictionary<string, List<(string recipeId, List<string> inputs)>> graph,
            HashSet<string> baseObtainable,
            Dictionary<string, int> state,
            List<string> circularRecipes)
        {
            if (baseObtainable.Contains(itemId)) return false;
            if (!graph.TryGetValue(itemId, out var recipes)) return false;

            if (state.TryGetValue(itemId, out int st))
            {
                return st == 1;
            }

            state[itemId] = 1;
            bool hasCycle = false;
            for (int i = 0; i < recipes.Count; i++)
            {
                (string recipeId, List<string> inputs) = recipes[i];
                for (int j = 0; j < inputs.Count; j++)
                {
                    if (DetectCycle(inputs[j], graph, baseObtainable, state, circularRecipes))
                    {
                        if (!circularRecipes.Contains(recipeId)) circularRecipes.Add(recipeId);
                        hasCycle = true;
                    }
                }
            }
            state[itemId] = 2;
            return hasCycle;
        }
    }
}
