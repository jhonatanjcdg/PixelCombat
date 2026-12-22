using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    [CreateAssetMenu(menuName = "PixelFrontier/ItemDatabase")]
    public class ItemDatabaseSO : ScriptableObject
    {
        public List<ItemDataSO> items = new();

        private Dictionary<string, ItemDataSO> _lookup;

        public ItemDataSO GetItemById(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;

            if (_lookup == null)
            {
                RebuildLookup();
            }

            if (_lookup.TryGetValue(itemId, out ItemDataSO item)) return item;
            // Older Vanguard saves used this ID for the starter sword.
            return itemId == "wood_sword" && _lookup.TryGetValue("wooden_sword", out item) ? item : null;
        }

        public void RebuildLookup()
        {
            _lookup = new Dictionary<string, ItemDataSO>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                ItemDataSO item = items[i];
                if (item != null && !string.IsNullOrEmpty(item.itemId))
                {
                    _lookup[item.itemId] = item;
                }
            }
        }

        private void OnEnable()
        {
            _lookup = null;
        }
    }
}
