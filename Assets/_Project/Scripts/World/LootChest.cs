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

        private ItemDataSO _forgeReward;
        public void ConfigureForgeReward(ItemDataSO item) => _forgeReward = item;
        private bool _opened;
        public bool Opened => _opened;
        private int _coopChestIndex = -1;

        public string InteractPrompt => _opened ? "Cofre Abierto" :
            _forgeReward != null ? "[E] Cofre de planos" : "[E] Abrir Cofre";
        public Transform Transform => transform;

        private void OnEnable()
        {
            _coopChestIndex = CoopCombatRegistry.RegisterChest(this);
            EntityRegistry.RegisterChest(this);
        }

        private void OnDisable()
        {
            EntityRegistry.UnregisterChest(this);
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

            ItemDataSO chosen = null;
            int chosenQty = 0;
            if (grantLocalRewards && possibleItems != null && possibleItems.Length > 0)
            {
                chosen = possibleItems[Random.Range(0, possibleItems.Length)];
                chosenQty = chosen != null ? Random.Range(1, 3) : 0;

                if (chosen != null && InventoryManager.Instance != null &&
                    !CoopRuntimeBridge.IsCoopSessionActive &&
                    !InventoryManager.Instance.CanFitItem(chosen, chosenQty))
                {
                    EventBus.Publish(new CoopToastMessageEvent("Mochila llena: libera espacio para abrir el cofre."));
                    return;
                }
            }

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

            if (_forgeReward != null) AdventureSession.GrantMaterial(_forgeReward, 2, transform.position);
            if (chosen != null && InventoryManager.Instance != null)
            {
                int remaining = InventoryManager.Instance.AddItem(chosen, chosenQty);
                if (remaining > 0)
                {
                    PickupItem.SpawnDynamicDrop(chosen, remaining, transform.position + new Vector3(0f, 0.5f, 0f), new Vector2(0f, 3.2f), isLocalDropper: false);
                }
            }

            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            VFXManager.Instance?.SpawnChestOpen(transform.position, new Color(1.0f, 0.86f, 0.30f, 1f));
            GameManager.Instance?.SaveGame();
        }
    }
}
