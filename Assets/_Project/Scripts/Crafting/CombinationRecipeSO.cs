using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    [CreateAssetMenu(menuName = "PixelFrontier/CombinationRecipe")]
    public class CombinationRecipeSO : ScriptableObject
    {
        public string recipeId;
        public ItemDataSO[] ingredients; // 2 or 3 elements
        public bool isOrderSensitive = false;
        public ItemDataSO resultItem;
        public int resultQuantity = 1;
        [Range(5, 100)] public int baseSuccessRate = 75;
        public string requiredBookId; // Optional
    }
}
