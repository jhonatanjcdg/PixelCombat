using System.Collections.Generic;
using UnityEngine.UI;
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
        [SerializeField] private Button closeButton;
        [SerializeField] private Button activateButton;
        [SerializeField] private Button[] worldButtons;
        [SerializeField] private TextMeshProUGUI[] worldButtonLabels;
        [SerializeField] private TextMeshProUGUI selectedDetailsText;

        private WorldConfigSO _selectedWorld;
        private GameModeType _activeModeTab = GameModeType.Exploration;
        private readonly List<WorldConfigSO> _filteredWorlds = new();
        private RectTransform _details;
        private IconRow _enemies, _resources, _boss, _loot, _record;
        private readonly List<EnemyDataSO> _previewEnemies = new(3);
        [SerializeField] private Button[] modeTabs;
        [SerializeField] private Image[] cardBorders;
        [SerializeField] private Image[] lockIcons;
        [SerializeField] private Image[] cardSkies;
        [SerializeField] private Image[] cardLandscapes;
        [SerializeField] private Image previewSky;
        [SerializeField] private Image previewFar;
        [SerializeField] private Image previewMid;
        [SerializeField] private TextMeshProUGUI worldHeading;
        [SerializeField] private TextMeshProUGUI difficultyLabel;
        [SerializeField] private Image[] difficultyStars;

        public GameModeType ActiveModeTab => _activeModeTab;
        public WorldConfigSO SelectedWorld => _selectedWorld;

        private void Awake()
        {
            for (int i = 0; modeTabs != null && i < modeTabs.Length; i++)
            {
                var mode = (GameModeType)i;
                modeTabs[i].onClick.AddListener(() => SetModeTab(mode));
            }
            UIStyleToolkit.ApplyUniformModalTheme(this);
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(activateButton, kit?.play);
            if (selectedDetailsText != null)
            {
                _details = IconUI.Area(selectedDetailsText.transform, "WorldDetails");
                _enemies = new IconRow(IconUI.Area(_details, "Enemies", 0, .8f, 1, 1), 30);
                _resources = new IconRow(IconUI.Area(_details, "Resources", 0, .6f, 1, .8f), 28);
                _boss = new IconRow(IconUI.Area(_details, "Boss", 0, .4f, 1, .6f), 32);
                _loot = new IconRow(IconUI.Area(_details, "Loot", 0, .2f, 1, .4f), 26);
                _record = new IconRow(IconUI.Area(_details, "Record", 0, 0, 1, .2f), 24);
            }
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
            SetModeTab(_activeModeTab);
        }

        public void SetModeTab(GameModeType mode)
        {
            _activeModeTab = mode;
            for (int i = 0; modeTabs != null && i < modeTabs.Length; i++)
            {
                bool active = i == (int)mode;
                modeTabs[i].image.color = active ? new Color32(13, 132, 92, 255) : new Color32(76, 54, 54, 255);
            }
            _selectedWorld = null;
            RefreshList();
        }

        public List<WorldConfigSO> GetWorldsByMode(GameModeType mode)
        {
            var list = new List<WorldConfigSO>();
            if (availableWorlds == null) return list;
            for (int i = 0; i < availableWorlds.Length; i++)
            {
                if (availableWorlds[i] != null && availableWorlds[i].mode == mode)
                {
                    list.Add(availableWorlds[i]);
                }
            }
            return list;
        }

        public void RefreshList()
        {
            _filteredWorlds.Clear();
            _filteredWorlds.AddRange(GetWorldsByMode(_activeModeTab));
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;

            for (int i = 0; worldButtons != null && i < worldButtons.Length; i++)
            {
                bool visible = i < _filteredWorlds.Count;
                var card = cardBorders[i];
                card.gameObject.SetActive(visible);
                // Collapse unused rows so the single survival destination fills the grid.
                if (i % 2 == 0) card.transform.parent.gameObject.SetActive(visible);
                if (!visible) continue;

                var world = _filteredWorlds[i];
                lockIcons[i].gameObject.SetActive(!IsWorldUnlocked(world, save));
                worldButtonLabels[i].text = $"<b>{world.displayName}</b>\nNivel {world.recommendedLevel}";
                SetLayer(cardSkies[i], world.skyBackgroundSprite);
                SetLayer(cardLandscapes[i], world.midParallaxSprite);
            }

            int selection = _filteredWorlds.IndexOf(_selectedWorld);
            SelectWorld(Mathf.Max(0, selection));
        }

        private static void SetLayer(Image layer, Sprite sprite)
        {
            if (layer == null) return;
            layer.sprite = sprite;
            layer.enabled = sprite != null;
        }

        private void SelectWorld(int index)
        {
            _selectedWorld = index >= 0 && index < _filteredWorlds.Count ? _filteredWorlds[index] : null;
            var world = _selectedWorld;
            var save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            bool unlocked = IsWorldUnlocked(world, save);
            if (activateButton != null) activateButton.interactable = unlocked;

            SetLayer(previewSky, world != null ? world.skyBackgroundSprite : null);
            SetLayer(previewFar, world != null ? world.farParallaxSprite : null);
            SetLayer(previewMid, world != null ? world.midParallaxSprite : null);
            if (selectedDetailsText == null) return;
            if (world == null)
            {
                _details.gameObject.SetActive(false);
                selectedDetailsText.text = "No hay destinos disponibles.";
                worldHeading.text = difficultyLabel.text = string.Empty;
                foreach (var star in difficultyStars) star.enabled = false;
                return;
            }

            for (int i = 0; i < cardBorders.Length && i < _filteredWorlds.Count; i++)
                cardBorders[i].color = i == index ? new Color32(255, 207, 95, 255)
                    : lockIcons[i].gameObject.activeSelf ? new Color32(116, 93, 86, 255) : new Color32(47, 193, 135, 255);

            worldHeading.text = $"<b>{world.displayName}</b>\nNivel recomendado: {world.recommendedLevel}";
            difficultyLabel.text = $"Dificultad: {UIPlatformHints.FormatDifficulty(world.recommendedLevel, world.mode)}";
            int rating = UIPlatformHints.DifficultyRank(world.recommendedLevel, world.mode);
            for (int i = 0; i < difficultyStars.Length; i++)
            {
                difficultyStars[i].enabled = true;
                difficultyStars[i].color = i < rating ? Color.white : new Color32(88, 78, 86, 180);
            }

            selectedDetailsText.text = string.Empty;
            _details.gameObject.SetActive(true);
            ShowPreview(world, save, unlocked);
        }

        public static bool IsWorldUnlocked(WorldConfigSO world, PlayerSaveData save)
        {
            if (world == null) return false;

            // Dungeons (Exploration) and Arenas are available from the start.
            // Progression still controls Survival separately below.
            if (world.mode == GameModeType.Exploration || world.mode == GameModeType.Arena)
                return true;

            if (save == null) return world.biomeIdentity == BiomeIdentityType.Grasslands || world.recommendedLevel <= 1;
            int requiredBiomeNumber = (int)world.biomeIdentity + 1;
            return save.highestBiomeUnlocked >= requiredBiomeNumber || world.recommendedLevel <= Mathf.Max(1, save.level + 2);
        }

        public static string BuildAdventureSummary(WorldConfigSO world, PlayerSaveData save)
        {
            if (world == null) return string.Empty;

            return $"{world.displayName} · {UIPlatformHints.FormatModeNameEs(world.mode)}\n" +
                $"Nivel recomendado: {world.recommendedLevel} · Dificultad: {UIPlatformHints.FormatDifficulty(world.recommendedLevel, world.mode)}\n" +
                DescribeWorld(world, save);
        }

        private static string DescribeWorld(WorldConfigSO world, PlayerSaveData save)
        {
            var boss = world.bossPrefab != null ? world.bossPrefab.GetComponent<CombatEntityBase>() : null;
            string bossName = boss != null && boss.EnemyData != null ? boss.EnemyData.displayName : "Sin jefe final";
            string progress = Progress(world, save);
            return $"<color=#FFDB85>Enemigos:</color> {CollectEnemyNames(world)}\n" +
                $"<color=#FFDB85>Recursos:</color> {CollectResourceNames(world)}\n" +
                $"<color=#FFDB85>Jefe:</color> {bossName}\n" +
                $"<color=#FFDB85>Recompensas:</color> {CollectRewardSummary(world)}\n{progress}";
        }

        private static string Progress(WorldConfigSO world, PlayerSaveData save)
        {
            return IsWorldUnlocked(world, save)
                ? $"Mejor resultado: {ResolveBestRecord(world, save)}"
                : $"<color=#FFAA94>Requiere bioma {(int)world.biomeIdentity + 1} o nivel {Mathf.Max(1, world.recommendedLevel - 2)}</color>";
        }

        private static void CollectEnemies(WorldConfigSO world, List<EnemyDataSO> list)
        {
            list.Clear();
            if (world.enemySpawnTable != null)
                foreach (var spawn in world.enemySpawnTable)
                {
                    var enemy = spawn.enemyData;
                    if (enemy != null && !list.Contains(enemy)) list.Add(enemy);
                    if (list.Count == 3) break;
                }
            if (list.Count != 0 || world.enemyPool == null) return;
            foreach (var enemy in world.enemyPool)
            {
                if (enemy != null && !list.Contains(enemy)) list.Add(enemy);
                if (list.Count == 3) break;
            }
        }

        private static string CollectEnemyNames(WorldConfigSO world)
        {
            var list = new List<EnemyDataSO>(3);
            CollectEnemies(world, list);
            return list.Count > 0 ? string.Join(", ", list.ConvertAll(e => e.displayName)) : "Enemigos del bioma";
        }

        private static Sprite Portrait(GameObject prefab)
        {
            return prefab != null ? prefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite : null;
        }

        private void ShowPreview(WorldConfigSO world, PlayerSaveData save, bool unlocked)
        {
            var kit = UIStyleToolkit.GetKit();
            CollectEnemies(world, _previewEnemies);
            foreach (var enemy in _previewEnemies)
                _enemies.Add(Portrait(enemy.prefab), enemy.displayName);
            if (_previewEnemies.Count == 0) _enemies.Add(kit?.sword, "Enemigos del bioma");
            _enemies.Layout();

            var seen = new HashSet<string>();
            if (world.mode == GameModeType.Arena)
                _resources.Add(kit?.sword, "Combate por oleadas");
            else
            {
                if (world.resourcePool != null)
                    foreach (var prefab in world.resourcePool)
                    {
                        var node = prefab != null ? prefab.GetComponent<ResourceNode>() : null;
                        if (node == null || string.IsNullOrWhiteSpace(node.NodeName) || !seen.Add(node.NodeName)) continue;
                        _resources.Add(Portrait(prefab), node.NodeName == "HerbBush" ? "Arbusto de hierbas" : node.NodeName);
                        if (seen.Count == 3) break;
                    }
                if (seen.Count == 0) _resources.Add(kit?.bag, CollectResourceNames(world));
            }
            _resources.Layout();

            var boss = world.bossPrefab != null ? world.bossPrefab.GetComponent<CombatEntityBase>() : null;
            _boss.Add(Portrait(world.bossPrefab), boss != null && boss.EnemyData != null
                ? $"<b>Jefe</b>   {boss.EnemyData.displayName}" : "Sin jefe final", UIStyleToolkit.GoldHeaderText);
            _boss.Layout();
            _loot.Add(kit?.gold, "Oro");
            if (world.mode == GameModeType.Survival) _loot.Add(kit?.token, "Fichas de supervivencia");
            else if (world.biomeIdentity == BiomeIdentityType.InfernoDepths)
            {
                _loot.Add(kit?.star, "Ítems épicos");
                _loot.Add(kit?.sword, "Arma secundaria");
            }
            else if (world.mode == GameModeType.Arena)
            {
                _loot.Add(kit?.chest, "Botín de jefe");
                _loot.Add(kit?.card, "Cartas");
            }
            else
            {
                _loot.Add(kit?.bag, "Materiales");
                _loot.Add(kit?.chest, "Cofres");
            }
            _loot.Layout();
            _record.Add(unlocked ? kit?.star : kit?.lockIcon, Progress(world, save));
            _record.Layout();
        }

        private static string CollectResourceNames(WorldConfigSO world)
        {
            if (world.mode == GameModeType.Arena) return "Combate por oleadas";
            if (world.resourcePool == null || world.resourcePool.Length == 0) return "Madera, Piedra y Menas";
            var names = new List<string>();
            for (int i = 0; i < world.resourcePool.Length && names.Count < 3; i++)
            {
                if (world.resourcePool[i] == null) continue;
                var node = world.resourcePool[i].GetComponent<ResourceNode>();
                if (node == null || string.IsNullOrWhiteSpace(node.NodeName)) continue;
                string name = node.NodeName == "HerbBush" ? "Arbusto de hierbas" : node.NodeName;
                if (!names.Contains(name)) names.Add(name);
            }
            return names.Count > 0 ? string.Join(", ", names) : "Recursos naturales";
        }

        private static string CollectRewardSummary(WorldConfigSO world)
        {
            if (world.mode == GameModeType.Survival) return "Fichas de supervivencia y oro";
            if (world.mode == GameModeType.Exploration)
            {
                if (world.biomeIdentity == BiomeIdentityType.Grasslands) return "Cobre, carbón y huevo de slime";
                if (world.biomeIdentity == BiomeIdentityType.InfernoDepths) return "Forja ígnea y arma secundaria";
                return "Geodas, planos y esencias de forja";
            }
            return world.mode == GameModeType.Arena ? "Oro, Botín de Jefe y Cartas" : "Oro, Materiales y Cofres";
        }

        private static string ResolveBestRecord(WorldConfigSO world, PlayerSaveData save)
        {
            if (save == null) return "Sin registro";
            if (world.mode == GameModeType.Survival)
                return save.highestSurvivalDay > 0 ? $"Día {save.highestSurvivalDay}" : "Sin sobrevivir aún";
            if (world.mode == GameModeType.Exploration &&
                (save.completedExplorationBiomes & (1 << (int)world.biomeIdentity)) != 0) return "Completado";
            return IsWorldUnlocked(world, save) ? "En progreso" : "Bloqueado";
        }

        private void HandleActivateClicked()
        {
            if (_selectedWorld == null || string.IsNullOrEmpty(_selectedWorld.sceneName)) return;

            if (CoopRuntimeBridge.IsCoopSessionActive && !CoopRuntimeBridge.IsHost)
            {
                if (selectedDetailsText != null)
                {
                    _details.gameObject.SetActive(false);
                    selectedDetailsText.text = "Solo el anfitrión puede abrir portales";
                }
                EventBus.Publish(new CoopToastMessageEvent("Solo el anfitrión puede abrir portales"));
                return;
            }

            WorldSelectionState.SelectedWorld = _selectedWorld;
            WorldSelectionState.SessionGoldEarned = 0;

            bool tutorialCompleted = true;
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                var completed = GameManager.Instance.CurrentSaveData.completedQuestIds;
                tutorialCompleted = completed != null && completed.Count >= 5;
            }
            int expeditionSeed = WorldSelectionState.ResolveExpeditionSeed(_selectedWorld, tutorialCompleted);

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
                    FarmingSystem.Instance?.SaveToPlayerData(save);
                    TownProgressionSystem.Instance?.SaveToPlayerData(save);
                    ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
                    save.lastSceneName = _selectedWorld.sceneName;
                }
                GameManager.Instance.SaveGame();
            }

            // v0.7.1 Independent Co-op Town Portal: Host opens the physical Town Portal WITHOUT force-teleporting teammates!
            if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.IsHost &&
                CoopRuntimeBridge.OnHostOpenTownPortal != null &&
                CoopRuntimeBridge.OnHostOpenTownPortal(_selectedWorld.worldId, expeditionSeed, _selectedWorld.sceneName, _selectedWorld.displayName))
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
