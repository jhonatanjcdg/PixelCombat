using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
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
        PortalAltar,
        PetHatchery,
        ChestVault,
        Merchant,
        MedicinalGarden = 9,
        FishingPier = 10,
        CodexLectern = 11,
        TownHallBoard = 12,
        PetCollectionBoard = 13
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
        private SpriteRenderer _portalSpriteRenderer;
        private Color _basePortalColor = Color.white;

        private bool IsInTownHubScene => SceneManager.GetActiveScene().name == "02_TownHub";

        private void Awake()
        {
            _portalSpriteRenderer = GetComponent<SpriteRenderer>();
            if (_portalSpriteRenderer != null) _basePortalColor = _portalSpriteRenderer.color;
        }

        private void OnEnable()
        {
            if (stationKind == StationKind.Portal)
            {
                EventBus.Subscribe<CoopWorldStateSyncedEvent>(HandleWorldStateSynced);
                RefreshPortalVisual();
            }
        }

        private void OnDisable()
        {
            if (stationKind == StationKind.Portal)
            {
                EventBus.Unsubscribe<CoopWorldStateSyncedEvent>(HandleWorldStateSynced);
            }
        }

        private void HandleWorldStateSynced(CoopWorldStateSyncedEvent evt)
        {
            RefreshPortalVisual();
        }

        private void RefreshPortalVisual()
        {
            if (_portalSpriteRenderer == null || stationKind != StationKind.Portal) return;
            if (IsInTownHubScene && CoopRuntimeBridge.IsCoopSessionActive)
            {
                _portalSpriteRenderer.color = CoopRuntimeBridge.IsTownPortalOpen
                    ? new Color(0.45f, 1.0f, 0.92f, 1f)
                    : new Color(0.42f, 0.48f, 0.58f, 0.85f);
            }
            else
            {
                _portalSpriteRenderer.color = _basePortalColor;
            }
        }

        public string InteractPrompt
        {
            get
            {
                if (stationKind == StationKind.PortalAltar && CoopRuntimeBridge.IsCoopClient)
                {
                    return "Solo el Host puede activar el Altar";
                }
                if (stationKind == StationKind.Portal && IsInTownHubScene && CoopRuntimeBridge.IsCoopSessionActive)
                {
                    if (!CoopRuntimeBridge.IsTownPortalOpen || string.IsNullOrEmpty(CoopRuntimeBridge.ActiveSceneName))
                    {
                        return "Portal apagado (Host elige mundo en el Altar)";
                    }
                    string label = !string.IsNullOrEmpty(CoopRuntimeBridge.OpenPortalDisplayName)
                        ? CoopRuntimeBridge.OpenPortalDisplayName
                        : CoopRuntimeBridge.ActiveSceneName;
                    return $"[E] Entrar: {label}";
                }
                if (stationKind == StationKind.SmeltingFurnace && IsSmelterLocked())
                {
                    return "Horno bloqueado";
                }
                return $"[E] {stationTitle}";
            }
        }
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
                case StationKind.PortalAltar:
                    if (CoopRuntimeBridge.IsCoopClient)
                    {
                        EventBus.Publish(new CoopToastMessageEvent("Solo el Host puede abrir portales"));
                        break;
                    }
                    if (panelToOpen != null)
                    {
                        PixelFrontier.UI.UIModalManager.OpenPanel(panelToOpen);
                    }
                    break;

                case StationKind.CombinationTable:
                case StationKind.StorageVault:
                case StationKind.PetHatchery:
                case StationKind.ChestVault:
                case StationKind.Merchant:
                case StationKind.MedicinalGarden:
                case StationKind.FishingPier:
                case StationKind.CodexLectern:
                case StationKind.TownHallBoard:
                case StationKind.PetCollectionBoard:
                    if (panelToOpen != null)
                    {
                        PixelFrontier.UI.UIModalManager.OpenPanel(panelToOpen);
                    }
                    break;

                case StationKind.SmeltingFurnace:
                    if (!IsSmelterLocked() && panelToOpen != null)
                    {
                        PixelFrontier.UI.UIModalManager.OpenPanel(panelToOpen);
                    }
                    break;

                case StationKind.Portal:
                    // v0.7.1 Independent Co-op Portals:
                    // - In TownHub (Co-op): ANY player (Host or Client) enters independently ONLY after Host lights the portal!
                    // - Outside TownHub (Return Portal): ANY player returns independently to 02_TownHub without pulling teammates!
                    if (IsInTownHubScene && CoopRuntimeBridge.IsCoopSessionActive)
                    {
                        if (!CoopRuntimeBridge.IsTownPortalOpen || string.IsNullOrEmpty(CoopRuntimeBridge.ActiveSceneName))
                        {
                            EventBus.Publish(new CoopToastMessageEvent("Portal apagado. El Host debe elegir un mundo en el Altar."));
                            break;
                        }

                        WorldConfigSO resolved = CoopCombatRegistry.ResolveWorldById(CoopRuntimeBridge.ActiveWorldId);
                        if (resolved != null) WorldSelectionState.SelectedWorld = resolved;
                        PersistAndLoadSceneIndependent(CoopRuntimeBridge.ActiveSceneName);
                        break;
                    }

                    PersistAndLoadSceneIndependent(targetSceneName);
                    break;

                case StationKind.StarterSupplyCrate:
                    GrantStarterSupplies();
                    break;
            }
        }

        private static bool IsSmelterLocked()
        {
            // v0.7.0: Smelting Furnace is unlocked by default from minute 1 on all new and existing saves!
            return false;
        }

        private void PersistAndLoadSceneIndependent(string destinationScene)
        {
            if (string.IsNullOrEmpty(destinationScene)) return;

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
                if (PetHatchery.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    PetHatchery.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (QuestManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    QuestManager.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (FarmingSystem.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    FarmingSystem.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (TownProgressionSystem.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    TownProgressionSystem.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (ExtendedQuestTracker.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    ExtendedQuestTracker.Instance.SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                if (GameManager.Instance.CurrentSaveData != null)
                {
                    GameManager.Instance.CurrentSaveData.lastSceneName = destinationScene;
                }
                GameManager.Instance.SaveGame();
            }

            // Always transition locally ONLY for this player (Co-op teammates stay undisturbed in their current scene!)
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(destinationScene, useFade: true);
            }
            else if (Application.isPlaying)
            {
                SceneManager.LoadScene(destinationScene);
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
