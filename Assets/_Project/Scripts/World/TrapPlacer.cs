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

        private void OnEnable()
        {
            CoopRuntimeBridge.OnApplyNetworkTrapPlaced = SpawnTrapById;
        }

        private void OnDisable()
        {
            if (CoopRuntimeBridge.OnApplyNetworkTrapPlaced == SpawnTrapById)
            {
                CoopRuntimeBridge.OnApplyNetworkTrapPlaced = null;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool TryPlaceFromHotbar(ItemDataSO item, PlayerController player)
        {
            if (item == null || player == null || item.category != ItemCategory.Trap) return false;

            GameObject prefab = ResolveTrapPrefab(item.itemId);
            if (prefab == null) return false;

            Vector3 spawnPos = new(player.transform.position.x + (player.FacingDirection * 1.4f), 0f, 0f);
            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.OnCoopRequestPlaceTrap != null)
            {
                CoopRuntimeBridge.OnCoopRequestPlaceTrap(item.itemId, spawnPos);
            }
            else
            {
                Instantiate(prefab, spawnPos, Quaternion.identity);
            }

            EventBus.Publish(new TrapPlacedEvent(item.itemId));
            return true;
        }

        public void SpawnTrapById(string itemId, Vector3 spawnPos)
        {
            GameObject prefab = ResolveTrapPrefab(itemId);
            if (prefab != null)
            {
                Instantiate(prefab, spawnPos, Quaternion.identity);
            }
        }

        private GameObject ResolveTrapPrefab(string itemId)
        {
            return itemId switch
            {
                "wood_wall" => woodWallPrefab,
                "spike_trap" => spikeTrapPrefab,
                "torch" => torchPrefab,
                _ => null
            };
        }
    }
}
