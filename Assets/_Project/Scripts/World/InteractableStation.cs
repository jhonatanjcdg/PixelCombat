using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.World
{
    public enum StationKind
    {
        CombinationTable,
        SmeltingFurnace,
        StorageVault,
        Portal,
        StarterSupplyCrate,
        PortalAltar
    }

    public sealed class InteractableStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private StationKind stationKind = StationKind.CombinationTable;
        [SerializeField] private string stationTitle = "Mesa de Combinación";
        [SerializeField] private string targetSceneName = "01_VerticalSlice_Test";

        [Header("Optional UI Panel Target")]
        [SerializeField] private GameObject panelToOpen;

        [Header("Starter Crate (Optional)")]
        [SerializeField] private ItemDataSO[] starterItems;
        [SerializeField] private int[] starterQuantities;

        private bool _crateOpened;

        public string InteractPrompt => $"[E] {stationTitle}";
        public Transform Transform => transform;

        public void Configure(StationKind kind, string title, string sceneTarget = null, GameObject panel = null)
        {
            stationKind = kind;
            stationTitle = title;
            if (!string.IsNullOrEmpty(sceneTarget)) targetSceneName = sceneTarget;
            panelToOpen = panel;
        }

        public void Interact(GameObject interactor)
        {
            switch (stationKind)
            {
                case StationKind.CombinationTable:
                case StationKind.SmeltingFurnace:
                case StationKind.StorageVault:
                case StationKind.PortalAltar:
                    if (panelToOpen != null)
                    {
                        panelToOpen.SetActive(true);
                    }
                    break;

                case StationKind.Portal:
                    PersistAndLoadTargetScene();
                    break;

                case StationKind.StarterSupplyCrate:
                    GrantStarterSupplies();
                    break;
            }
        }

        private void PersistAndLoadTargetScene()
        {
            if (GameManager.Instance != null)
            {
                if (InventoryManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    InventoryManager.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (EquipmentManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    EquipmentManager.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (SmeltingSystem.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    SmeltingSystem.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (GameManager.Instance.CurrentSaveData != null)
                {
                    GameManager.Instance.CurrentSaveData.lastSceneName = targetSceneName;
                }
                GameManager.Instance.SaveGame();
            }

            if (!string.IsNullOrEmpty(targetSceneName))
            {
                SceneManager.LoadScene(targetSceneName);
            }
        }

        private void GrantStarterSupplies()
        {
            if (_crateOpened || InventoryManager.Instance == null || starterItems == null)
            {
                return;
            }

            _crateOpened = true;
            for (int i = 0; i < starterItems.Length; i++)
            {
                ItemDataSO item = starterItems[i];
                int qty = (starterQuantities != null && i < starterQuantities.Length) ? starterQuantities[i] : 1;
                if (item != null && qty > 0)
                {
                    InventoryManager.Instance.AddItem(item, qty);
                }
            }

            GameManager.Instance?.SaveGame();
            stationTitle = "Cofre Vacío";
        }
    }
}
