using System;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    public enum ChestTier
    {
        Silver = 0,
        Gold = 1,
        Master = 2
    }

    [Serializable]
    public struct ChestLootEntry
    {
        public ItemDataSO item;
        public int quantity;
        public float weight;
    }

    [CreateAssetMenu(menuName = "PixelFrontier/TownChestLootConfig")]
    public class TownChestLootConfigSO : ScriptableObject
    {
        public ItemDataSO silverKeyItem;
        public ItemDataSO goldKeyItem;
        public ItemDataSO masterKeyItem;

        public ChestLootEntry[] silverTable;
        public ChestLootEntry[] goldTable;
        public ChestLootEntry[] masterTable;
    }
}
