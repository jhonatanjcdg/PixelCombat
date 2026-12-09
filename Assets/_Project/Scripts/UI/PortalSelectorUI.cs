using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.UI
{
    public sealed class PortalSelectorUI : MonoBehaviour
    {
        [SerializeField] private WorldConfigSO[] availableWorlds;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button activateButton;
        [SerializeField] private UnityEngine.UI.Button[] worldButtons;
        [SerializeField] private TextMeshProUGUI[] worldButtonLabels;
        [SerializeField] private TextMeshProUGUI selectedDetailsText;

        private WorldConfigSO _selectedWorld;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
            CoopCombatRegistry.RegisterWorlds(availableWorlds);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (activateButton != null) activateButton.onClick.AddListener(HandleActivateClicked);

            if (worldButtons != null)
            {
                for (int i = 0; i < worldButtons.Length; i++)
                {
                    int idx = i;
                    if (worldButtons[i] != null)
                    {
                        worldButtons[i].onClick.AddListener(() => SelectWorld(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            UIModalManager.Instance?.NotifyModalEnabled(gameObject);
            RefreshList();
            if (availableWorlds != null && availableWorlds.Length > 0)
            {
                SelectWorld(0);
            }
        }

        public void RefreshList()
        {
            int len = worldButtons != null ? worldButtons.Length : 0;
            for (int i = 0; i < len; i++)
            {
                bool has = availableWorlds != null && i < availableWorlds.Length && availableWorlds[i] != null;
                if (worldButtons[i] != null) worldButtons[i].gameObject.SetActive(has);
                if (has && worldButtonLabels != null && i < worldButtonLabels.Length && worldButtonLabels[i] != null)
                {
                    WorldConfigSO w = availableWorlds[i];
                    string modeTag = w.mode switch
                    {
                        GameModeType.Exploration => "<color=#66E088>[Exploración]</color>",
                        GameModeType.Arena => "<color=#FF9966>[Arena]</color>",
                        GameModeType.Survival => "<color=#77CCFF>[Supervivencia]</color>",
                        _ => "[Modo]"
                    };
                    worldButtonLabels[i].text = $"{modeTag} {w.displayName} (Nv.{w.recommendedLevel})";
                }
            }
        }

        private void SelectWorld(int index)
        {
            if (availableWorlds == null || index < 0 || index >= availableWorlds.Length) return;
            _selectedWorld = availableWorlds[index];
            if (selectedDetailsText != null && _selectedWorld != null)
            {
                selectedDetailsText.text = $"{_selectedWorld.displayName}\nModo: {_selectedWorld.mode}  |  Nivel rec.: {_selectedWorld.recommendedLevel}";
            }
        }

        private void HandleActivateClicked()
        {
            if (_selectedWorld == null || string.IsNullOrEmpty(_selectedWorld.sceneName)) return;

            if (CoopRuntimeBridge.IsCoopSessionActive && !CoopRuntimeBridge.IsHost)
            {
                if (selectedDetailsText != null)
                {
                    selectedDetailsText.text = "Solo el Host puede abrir portales";
                }
                EventBus.Publish(new CoopToastMessageEvent("Solo el Host puede abrir portales"));
                return;
            }

            WorldSelectionState.SelectedWorld = _selectedWorld;
            WorldSelectionState.SessionGoldEarned = 0;

            if (GameManager.Instance != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                if (save != null)
                {
                    InventoryManager.Instance?.SaveToPlayerData(save);
                    EquipmentManager.Instance?.SaveToPlayerData(save);
                    SmeltingSystem.Instance?.SaveToPlayerData(save);
                    PetHatchery.Instance?.SaveToPlayerData(save);
                    QuestManager.Instance?.SaveToPlayerData(save);
                    save.lastSceneName = _selectedWorld.sceneName;
                }
                GameManager.Instance.SaveGame();
            }

            // v0.7.1 Independent Co-op Town Portal: Host opens the physical Town Portal WITHOUT force-teleporting teammates!
            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.IsHost &&
                CoopRuntimeBridge.OnHostOpenTownPortal != null &&
                CoopRuntimeBridge.OnHostOpenTownPortal(_selectedWorld.worldId, _selectedWorld.defaultSeed, _selectedWorld.sceneName, _selectedWorld.displayName))
            {
                gameObject.SetActive(false);
                return;
            }

            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(_selectedWorld.sceneName, useFade: true);
            }
            else
            {
                SceneManager.LoadScene(_selectedWorld.sceneName);
            }
        }
    }
}
