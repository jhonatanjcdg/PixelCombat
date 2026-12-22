using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Inventory
{
    /// <summary>
    /// Town Chest opening logic (GDD §6.5):
    /// - Silver Chest: weighted common/uncommon drops
    /// - Gold Chest: weighted rare/epic drops
    /// - Master Chest: strict uniform equal probability across all entries
    /// </summary>
    public sealed class TownChestSystem
    {
        private readonly TownChestLootConfigSO _config;

        public TownChestSystem(TownChestLootConfigSO config)
        {
            _config = config;
        }

        public ItemDataSO GetRequiredKey(ChestTier tier)
        {
            if (_config == null) return null;
            return tier switch
            {
                ChestTier.Silver => _config.silverKeyItem,
                ChestTier.Gold => _config.goldKeyItem,
                ChestTier.Master => _config.masterKeyItem,
                _ => null
            };
        }

        public ChestLootEntry[] GetTable(ChestTier tier)
        {
            if (_config == null) return null;
            return tier switch
            {
                ChestTier.Silver => _config.silverTable,
                ChestTier.Gold => _config.goldTable,
                ChestTier.Master => _config.masterTable,
                _ => null
            };
        }

        public static ChestLootEntry RollUniformMaster(ChestLootEntry[] table, float roll0To1)
        {
            if (table == null || table.Length == 0) return default;
            float clamped = Mathf.Clamp(roll0To1, 0f, 0.999999f);
            int index = Mathf.Clamp(Mathf.FloorToInt(clamped * table.Length), 0, table.Length - 1);
            return table[index];
        }

        public static ChestLootEntry RollWeighted(ChestLootEntry[] table, float roll0To1)
        {
            if (table == null || table.Length == 0) return default;

            float totalWeight = 0f;
            for (int i = 0; i < table.Length; i++)
            {
                totalWeight += Mathf.Max(0.01f, table[i].weight);
            }

            float target = Mathf.Clamp01(roll0To1) * totalWeight;
            float accum = 0f;
            for (int i = 0; i < table.Length; i++)
            {
                accum += Mathf.Max(0.01f, table[i].weight);
                if (target <= accum)
                {
                    return table[i];
                }
            }

            return table[table.Length - 1];
        }

        public bool TryOpenChest(
            ChestTier tier,
            InventoryManager inventory,
            out ItemDataSO rewardItem,
            out int rewardQuantity,
            out string statusMessage)
        {
            return TryOpenChestDeterministic(tier, inventory, UnityEngine.Random.value, out rewardItem, out rewardQuantity, out statusMessage);
        }

        public bool TryOpenChestDeterministic(
            ChestTier tier,
            InventoryManager inventory,
            float roll0To1,
            out ItemDataSO rewardItem,
            out int rewardQuantity,
            out string statusMessage)
        {
            rewardItem = null;
            rewardQuantity = 0;

            if (_config == null || inventory == null)
            {
                statusMessage = "Sistema de cofres no disponible.";
                return false;
            }

            ItemDataSO key = GetRequiredKey(tier);
            ChestLootEntry[] table = GetTable(tier);
            if (key == null || table == null || table.Length == 0)
            {
                statusMessage = "Tabla de botín vacía.";
                return false;
            }

            if (inventory.GetItemCount(key) < 1)
            {
                statusMessage = $"Necesitas 1x {key.displayName}.";
                return false;
            }

            ChestLootEntry entry = tier == ChestTier.Master
                ? RollUniformMaster(table, roll0To1)
                : RollWeighted(table, roll0To1);

            rewardItem = entry.item;
            rewardQuantity = Mathf.Max(1, entry.quantity);

            var toRemove = new[] { new InventoryItemDelta(key, 1) };
            var toAdd = rewardItem != null
                ? new[] { new InventoryItemDelta(rewardItem, rewardQuantity) }
                : System.Array.Empty<InventoryItemDelta>();

            if (!inventory.TryExecuteTransaction(toRemove, toAdd, out _))
            {
                rewardItem = null;
                rewardQuantity = 0;
                statusMessage = "Mochila llena: libera espacio antes de abrir el cofre.";
                return false;
            }

            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            GameManager.Instance?.SaveGame();
            statusMessage = rewardItem != null
                ? $"¡Obtuviste {rewardQuantity}x {rewardItem.displayName}!"
                : "Cofre abierto.";
            return true;
        }
    }
}
