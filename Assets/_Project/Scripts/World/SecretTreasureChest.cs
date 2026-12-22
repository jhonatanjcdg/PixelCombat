using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class SecretTreasureChest : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemDataSO[] rewardItems;
        [SerializeField] private int[] rewardQuantities;
        [SerializeField] private int bonusGold = 250;
        [SerializeField] private int bonusGems = 10;

        private bool _opened;

        public string InteractPrompt => _opened ? "Cofre Secreto Vacío" : "[E] Abrir Cofre Secreto";
        public Transform Transform => transform;

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null && GameManager.Instance.CurrentSaveData.secretChestOpened)
            {
                _opened = true;
            }
        }

        public void Configure(ItemDataSO[] items, int[] quantities)
        {
            rewardItems = items;
            rewardQuantities = quantities;
        }

        public void Interact(GameObject interactor)
        {
            if (_opened) return;

            InventoryManager inv = InventoryManager.Instance;
            if (rewardItems != null && rewardItems.Length > 0)
            {
                var toAdd = new System.Collections.Generic.List<InventoryItemDelta>(rewardItems.Length);
                for (int i = 0; i < rewardItems.Length; i++)
                {
                    ItemDataSO item = rewardItems[i];
                    int qty = (rewardQuantities != null && i < rewardQuantities.Length) ? Mathf.Max(1, rewardQuantities[i]) : 1;
                    if (item != null) toAdd.Add(new InventoryItemDelta(item, qty));
                }

                if (toAdd.Count > 0)
                {
                    if (inv == null || !inv.TryExecuteTransaction(null, toAdd, out _))
                    {
                        EventBus.Publish(new CoopToastMessageEvent("Mochila llena: libera espacio para abrir el Cofre Secreto."));
                        return;
                    }
                }
            }

            _opened = true;
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                save.gold += bonusGold;
                save.gems += bonusGems;
                save.secretChestOpened = true;
                GameManager.Instance.SaveGame();
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            }
        }
    }
}
