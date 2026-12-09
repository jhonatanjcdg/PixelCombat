using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class LootChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemDataSO[] possibleItems;
        [SerializeField] private int minGold = 15;
        [SerializeField] private int maxGold = 40;

        private bool _opened;
        private int _coopChestIndex = -1;

        public string InteractPrompt => _opened ? "Cofre Abierto" : "[E] Abrir Cofre";
        public Transform Transform => transform;

        private void OnEnable()
        {
            _coopChestIndex = CoopCombatRegistry.RegisterChest(this);
        }

        private void OnDisable()
        {
            CoopCombatRegistry.UnregisterChest(_coopChestIndex);
            _coopChestIndex = -1;
        }

        public void Configure(ItemDataSO[] items)
        {
            possibleItems = items;
        }

        public void Interact(GameObject interactor)
        {
            if (_opened) return;

            if (CoopRuntimeBridge.IsCoopSessionActive &&
                CoopRuntimeBridge.OnCoopRequestOpenChest != null &&
                _coopChestIndex >= 0)
            {
                CoopRuntimeBridge.OnCoopRequestOpenChest(_coopChestIndex);
                return;
            }

            ApplyNetworkOpened(grantLocalRewards: true);
        }

        public void ApplyNetworkOpened(bool grantLocalRewards)
        {
            if (_opened) return;
            _opened = true;

            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = new Color(0.65f, 0.65f, 0.65f, 1f);
            }

            if (!grantLocalRewards) return;

            int gold = Random.Range(minGold, maxGold + 1);
            WorldSelectionState.SessionGoldEarned += gold;
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.gold += gold;
            }

            if (possibleItems != null && possibleItems.Length > 0 && InventoryManager.Instance != null)
            {
                ItemDataSO chosen = possibleItems[Random.Range(0, possibleItems.Length)];
                if (chosen != null)
                {
                    InventoryManager.Instance.AddItem(chosen, Random.Range(1, 3));
                }
            }

            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            VFXManager.Instance?.SpawnChestOpen(transform.position, new Color(1.0f, 0.86f, 0.30f, 1f));
            GameManager.Instance?.SaveGame();
        }
    }
}
