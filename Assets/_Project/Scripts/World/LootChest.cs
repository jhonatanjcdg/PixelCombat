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

        public string InteractPrompt => _opened ? "Cofre Abierto" : "[E] Abrir Cofre";
        public Transform Transform => transform;

        public void Configure(ItemDataSO[] items)
        {
            possibleItems = items;
        }

        public void Interact(GameObject interactor)
        {
            if (_opened) return;
            _opened = true;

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
            GameManager.Instance?.SaveGame();
        }
    }
}
