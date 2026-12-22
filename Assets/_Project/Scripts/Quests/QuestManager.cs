using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Quests
{
    /// <summary>
    /// Tracks and persists the 5-quest tutorial chain (GDD §6.6).
    /// Listens to EventBus gameplay events so all progression works across scenes.
    /// </summary>
    public sealed class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        [SerializeField] private QuestDataSO[] questChain;

        private readonly Dictionary<string, QuestProgressSaveData> _progressMap = new();
        private readonly HashSet<string> _completedIds = new();
        private string _activeQuestId = string.Empty;
        private bool _subscribed;

        public QuestDataSO[] QuestChain => questChain;
        public string ActiveQuestId => _activeQuestId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Subscribe<CombinationResultEvent>(HandleCombinationResult);
            EventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Subscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Subscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Subscribe<SurvivalNightCompletedEvent>(HandleSurvivalNightCompleted);
            EventBus.Subscribe<ItemSmeltedEvent>(HandleItemSmelted);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Unsubscribe<CombinationResultEvent>(HandleCombinationResult);
            EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Unsubscribe<ArenaTimerChangedEvent>(HandleArenaTimerChanged);
            EventBus.Unsubscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Unsubscribe<SurvivalNightCompletedEvent>(HandleSurvivalNightCompleted);
            EventBus.Unsubscribe<ItemSmeltedEvent>(HandleItemSmelted);
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
            else
            {
                EnsureFirstActiveQuest();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeForTests(QuestDataSO[] quests)
        {
            questChain = quests;
            _progressMap.Clear();
            _completedIds.Clear();
            _activeQuestId = string.Empty;
            EnsureFirstActiveQuest();
            SubscribeEvents();
        }

        public bool IsQuestCompleted(string questId)
        {
            return !string.IsNullOrEmpty(questId) && _completedIds.Contains(questId);
        }

        public QuestDataSO GetCurrentQuest()
        {
            if (questChain == null || questChain.Length == 0) return null;

            for (int i = 0; i < questChain.Length; i++)
            {
                QuestDataSO q = questChain[i];
                if (q != null && q.questId == _activeQuestId && !_completedIds.Contains(q.questId))
                {
                    return q;
                }
            }

            for (int i = 0; i < questChain.Length; i++)
            {
                QuestDataSO q = questChain[i];
                if (q != null && !_completedIds.Contains(q.questId))
                {
                    _activeQuestId = q.questId;
                    return q;
                }
            }

            return null;
        }

        public QuestProgressSaveData GetProgress(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return default;
            if (_progressMap.TryGetValue(questId, out QuestProgressSaveData data))
            {
                return data;
            }

            return new QuestProgressSaveData { questId = questId };
        }

        public bool AreObjectivesReady(QuestDataSO quest, InventoryManager inventory)
        {
            if (quest == null || _completedIds.Contains(quest.questId)) return false;

            QuestProgressSaveData p = GetProgress(quest.questId);
            switch (quest.objectiveType)
            {
                case QuestObjectiveType.FirstShelter:
                    bool hasCraftedWall = p.stepC >= 1;
                    return p.stepA >= 1 && p.stepB >= 1 && hasCraftedWall;

                case QuestObjectiveType.GelatinHunt:
                    int killsNeeded = Mathf.Max(1, quest.targetCount);
                    bool killsDone = p.stepA >= killsNeeded;
                    bool hasTurnIn = quest.requiredTurnInItem == null ||
                                     (inventory != null && inventory.GetItemCount(quest.requiredTurnInItem) >= quest.requiredTurnInCount);
                    return killsDone && hasTurnIn;

                case QuestObjectiveType.ArtOfFurnace:
                    bool pretzelDone = p.stepA >= 1;
                    bool smeltDone = !quest.requiresSmeltCopperStep || p.stepB >= 1;
                    return pretzelDone && smeltDone;

                case QuestObjectiveType.ArenaBaptism:
                    return p.stepA >= 1;

                case QuestObjectiveType.SurviveNightWithTraps:
                    return p.stepA >= 1 && p.stepB >= 2;

                default:
                    return false;
            }
        }

        public string GetProgressSummary(QuestDataSO quest, InventoryManager inventory)
        {
            if (quest == null) return "¡Todas las misiones tutoriales completadas!";

            QuestProgressSaveData p = GetProgress(quest.questId);
            return quest.objectiveType switch
            {
                QuestObjectiveType.FirstShelter =>
                    $"Árbol ({Mathf.Min(p.stepA, 1)}/1) · Roca ({Mathf.Min(p.stepB, 1)}/1) · Muro de Madera ({Mathf.Min(p.stepC, 1)}/1)",
                QuestObjectiveType.GelatinHunt =>
                    $"Slimes ({Mathf.Min(p.stepA, quest.targetCount)}/{quest.targetCount}) · Gelatinas ({(inventory != null && quest.requiredTurnInItem != null ? Mathf.Min(inventory.GetItemCount(quest.requiredTurnInItem), quest.requiredTurnInCount) : 0)}/{quest.requiredTurnInCount})",
                QuestObjectiveType.ArtOfFurnace => quest.requiresSmeltCopperStep
                    ? $"Lingote de Cobre fundido ({Mathf.Min(p.stepB, 1)}/1) · Pretzel con Libro I ({Mathf.Min(p.stepA, 1)}/1)"
                    : $"Pretzel con Libro I ({Mathf.Min(p.stepA, 1)}/1)",
                QuestObjectiveType.ArenaBaptism =>
                    $"Jefe de Arena Praderas ({Mathf.Min(p.stepA, 1)}/1)",
                QuestObjectiveType.SurviveNightWithTraps =>
                    $"Trampas colocadas ({Mathf.Min(p.stepB, 2)}/2) · Noche sobrevivida ({Mathf.Min(p.stepA, 1)}/1)",
                _ => string.Empty
            };
        }

        public bool TryCompleteCurrentQuest(InventoryManager inventory)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null || !AreObjectivesReady(current, inventory))
            {
                return false;
            }

            var toRemove = new List<InventoryItemDelta>(1);
            if (current.requiredTurnInItem != null && current.requiredTurnInCount > 0)
            {
                if (inventory == null || inventory.GetItemCount(current.requiredTurnInItem) < current.requiredTurnInCount)
                {
                    return false;
                }
                toRemove.Add(new InventoryItemDelta(current.requiredTurnInItem, current.requiredTurnInCount));
            }

            var toAdd = new List<InventoryItemDelta>();
            if (current.rewardItems != null)
            {
                for (int i = 0; i < current.rewardItems.Length; i++)
                {
                    ItemDataSO item = current.rewardItems[i];
                    int qty = (current.rewardQuantities != null && i < current.rewardQuantities.Length)
                        ? Mathf.Max(1, current.rewardQuantities[i])
                        : 1;
                    if (item != null)
                    {
                        toAdd.Add(new InventoryItemDelta(item, qty));
                    }
                }
            }

            if (toAdd.Count > 0)
            {
                if (inventory == null || !inventory.TryExecuteTransaction(toRemove, toAdd, out _))
                {
                    EventBus.Publish(new QuestsUpdatedEvent("Mochila llena: libera espacio para reclamar la recompensa."));
                    return false;
                }
            }
            else if (toRemove.Count > 0)
            {
                if (inventory == null || !inventory.TryExecuteTransaction(toRemove, null, out _))
                {
                    return false;
                }
            }

            // Grant economy & progression unlocks
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (save != null)
            {
                save.gold += Mathf.Max(0, current.rewardGold);
                save.survivalTokens += Mathf.Max(0, current.rewardSurvivalTokens);
                save.gems += Mathf.Max(0, current.rewardGems);
                if (current.unlocksSmelter)
                {
                    save.smelterUnlocked = true;
                }

                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            }

            _completedIds.Add(current.questId);
            QuestProgressSaveData prog = GetProgress(current.questId);
            prog.questId = current.questId;
            prog.completed = true;
            _progressMap[current.questId] = prog;

            _activeQuestId = string.Empty;
            EnsureFirstActiveQuest();

            SyncAndSave();
            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
            EventBus.Publish(new QuestsUpdatedEvent($"¡Misión completada: {current.title}!"));
            return true;
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;

            save.completedQuestIds.Clear();
            foreach (string id in _completedIds)
            {
                save.completedQuestIds.Add(id);
            }

            save.activeQuestIds.Clear();
            if (!string.IsNullOrEmpty(_activeQuestId))
            {
                save.activeQuestIds.Add(_activeQuestId);
            }

            save.questProgress.Clear();
            foreach (KeyValuePair<string, QuestProgressSaveData> kvp in _progressMap)
            {
                save.questProgress.Add(kvp.Value);
            }

            ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            _progressMap.Clear();
            _completedIds.Clear();
            _activeQuestId = string.Empty;

            if (save != null)
            {
                if (save.completedQuestIds != null)
                {
                    for (int i = 0; i < save.completedQuestIds.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(save.completedQuestIds[i]))
                        {
                            _completedIds.Add(save.completedQuestIds[i]);
                        }
                    }
                }

                if (save.questProgress != null)
                {
                    for (int i = 0; i < save.questProgress.Count; i++)
                    {
                        QuestProgressSaveData p = save.questProgress[i];
                        if (!string.IsNullOrEmpty(p.questId))
                        {
                            _progressMap[p.questId] = p;
                        }
                    }
                }

                if (save.activeQuestIds != null && save.activeQuestIds.Count > 0)
                {
                    _activeQuestId = save.activeQuestIds[0];
                }
            }

            EnsureFirstActiveQuest();
            ExtendedQuestTracker.Instance?.LoadFromPlayerData(save);
            EventBus.Publish(new QuestsUpdatedEvent());
        }

        private void HandleResourceHarvested(ResourceHarvestedEvent evt)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null || current.objectiveType != QuestObjectiveType.FirstShelter) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            bool changed = false;
            if (evt.DropItemId == "wood" || evt.NodeName == "Tree")
            {
                if (p.stepA < 1) { p.stepA = 1; changed = true; }
            }
            else if (evt.DropItemId == "stone" || evt.NodeName == "Rock")
            {
                if (p.stepB < 1) { p.stepB = 1; changed = true; }
            }

            if (changed)
            {
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void HandleCombinationResult(CombinationResultEvent evt)
        {
            if (!evt.Success) return;
            QuestDataSO current = GetCurrentQuest();
            if (current == null) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            bool changed = false;

            if (current.objectiveType == QuestObjectiveType.FirstShelter && evt.ResultItemId == "wood_wall")
            {
                if (p.stepC < 1) { p.stepC = 1; changed = true; }
            }
            else if (current.objectiveType == QuestObjectiveType.ArtOfFurnace &&
                     evt.ResultItemId == "survival_pretzel" &&
                     PixelFrontier.Crafting.CombinationSystem.NormalizeBookId(evt.UsedBookId) == "book_1")
            {
                if (p.stepA < 1) { p.stepA = 1; changed = true; }
            }

            if (changed)
            {
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            bool changed = false;

            if (current.objectiveType == QuestObjectiveType.GelatinHunt && evt.EnemyId == "slime")
            {
                if (p.stepA < current.targetCount)
                {
                    p.stepA++;
                    changed = true;
                }
            }
            else if (current.objectiveType == QuestObjectiveType.ArenaBaptism && evt.IsBoss)
            {
                bool validMode = !evt.Mode.HasValue || evt.Mode.Value == PixelFrontier.World.GameModeType.Arena;
                bool validWorld = string.IsNullOrEmpty(evt.WorldId) ||
                                  string.Equals(evt.WorldId, "world_grasslands_arena", System.StringComparison.OrdinalIgnoreCase);
                bool validBoss = string.IsNullOrEmpty(evt.EnemyId) ||
                                 string.Equals(evt.EnemyId, "boss_slime_king", System.StringComparison.OrdinalIgnoreCase);
                if (validMode && validWorld && validBoss && p.stepA < 1)
                {
                    p.stepA = 1;
                    changed = true;
                }
            }

            if (changed)
            {
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void HandleArenaTimerChanged(ArenaTimerChangedEvent evt)
        {
            if (!evt.Victory) return;
            QuestDataSO current = GetCurrentQuest();
            if (current == null || current.objectiveType != QuestObjectiveType.ArenaBaptism) return;

            bool validMode = !evt.Mode.HasValue || evt.Mode.Value == PixelFrontier.World.GameModeType.Arena;
            bool validWorld = string.IsNullOrEmpty(evt.WorldId) ||
                              string.Equals(evt.WorldId, "world_grasslands_arena", System.StringComparison.OrdinalIgnoreCase);
            if (!validMode || !validWorld) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            if (p.stepA < 1)
            {
                p.stepA = 1;
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void HandleTrapPlaced(TrapPlacedEvent evt)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null || current.objectiveType != QuestObjectiveType.SurviveNightWithTraps) return;

            bool isSurvival = evt.Mode.HasValue
                ? evt.Mode.Value == PixelFrontier.World.GameModeType.Survival
                : (!Application.isPlaying ||
                   UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "05_Survival" ||
                   (PixelFrontier.World.WorldSelectionState.SelectedWorld != null &&
                    PixelFrontier.World.WorldSelectionState.SelectedWorld.mode == PixelFrontier.World.GameModeType.Survival));
            if (!isSurvival) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            p.stepB++;
            _progressMap[current.questId] = p;
            SyncProgressAndNotify();
        }

        private void HandleSurvivalNightCompleted(SurvivalNightCompletedEvent evt)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null || current.objectiveType != QuestObjectiveType.SurviveNightWithTraps) return;

            QuestProgressSaveData p = GetProgress(current.questId);
            if (p.stepA < 1)
            {
                p.stepA = 1;
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void HandleItemSmelted(ItemSmeltedEvent evt)
        {
            QuestDataSO current = GetCurrentQuest();
            if (current == null || current.objectiveType != QuestObjectiveType.ArtOfFurnace) return;
            if (evt.ResultItemId != "copper_ingot") return;

            QuestProgressSaveData p = GetProgress(current.questId);
            if (p.stepB < 1)
            {
                p.stepB = 1;
                _progressMap[current.questId] = p;
                SyncProgressAndNotify();
            }
        }

        private void EnsureFirstActiveQuest()
        {
            if (questChain == null) return;
            if (!string.IsNullOrEmpty(_activeQuestId) && !_completedIds.Contains(_activeQuestId))
            {
                return;
            }

            for (int i = 0; i < questChain.Length; i++)
            {
                QuestDataSO q = questChain[i];
                if (q != null && !_completedIds.Contains(q.questId))
                {
                    _activeQuestId = q.questId;
                    if (!_progressMap.ContainsKey(q.questId))
                    {
                        _progressMap[q.questId] = new QuestProgressSaveData { questId = q.questId };
                    }
                    return;
                }
            }

            _activeQuestId = string.Empty;
        }

        private void SyncProgressAndNotify()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
            }
            EventBus.Publish(new QuestsUpdatedEvent());
        }

        private void SyncAndSave()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                GameManager.Instance.SaveGame();
            }
        }
    }
}
