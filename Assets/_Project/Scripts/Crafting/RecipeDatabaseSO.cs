using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    [CreateAssetMenu(menuName = "PixelFrontier/RecipeDatabase")]
    public class RecipeDatabaseSO : ScriptableObject
    {
        public List<CombinationRecipeSO> combinationRecipes = new();
        public List<SmeltingRecipeSO> smeltingRecipes = new();

        public SmeltingRecipeSO GetSmeltingRecipeById(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return null;
            for (int i = 0; i < smeltingRecipes.Count; i++)
            {
                SmeltingRecipeSO r = smeltingRecipes[i];
                if (r != null && r.recipeId == recipeId)
                {
                    return r;
                }
            }
            return null;
        }
    }
}
