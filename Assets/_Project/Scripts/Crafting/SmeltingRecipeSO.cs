using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Crafting
{
    [CreateAssetMenu(menuName = "PixelFrontier/SmeltingRecipe")]
    public class SmeltingRecipeSO : ScriptableObject
    {
        public string recipeId;
        public string displayName;
        public ItemDataSO oreItem;
        public int oreQuantity = 5;
        public ItemDataSO coalItem;
        public int coalQuantity = 1;
        public ItemDataSO resultItem;
        public int resultQuantity = 1;
        public float smeltDurationSeconds = 10f;
    }
}
