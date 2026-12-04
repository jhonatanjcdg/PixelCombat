using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class TrapPlacer : MonoBehaviour
    {
        public static TrapPlacer Instance { get; private set; }

        [SerializeField] private GameObject woodWallPrefab;
        [SerializeField] private GameObject spikeTrapPrefab;
        [SerializeField] private GameObject torchPrefab;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool TryPlaceFromHotbar(ItemDataSO item, PlayerController player)
        {
            if (item == null || player == null || item.category != ItemCategory.Trap) return false;

            GameObject prefab = item.itemId switch
            {
                "wood_wall" => woodWallPrefab,
                "spike_trap" => spikeTrapPrefab,
                "torch" => torchPrefab,
                _ => null
            };

            if (prefab == null) return false;

            Vector3 spawnPos = new(player.transform.position.x + (player.FacingDirection * 1.4f), 0f, 0f);
            Instantiate(prefab, spawnPos, Quaternion.identity);
            EventBus.Publish(new TrapPlacedEvent(item.itemId));
            return true;
        }
    }
}
