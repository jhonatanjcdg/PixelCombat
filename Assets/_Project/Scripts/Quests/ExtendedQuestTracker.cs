using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Quests
{
    /// <summary>
    /// Tracks and validates the 30+ extended ScriptableObject quests (Main, Side, Contracts,
    /// Gathering, Exploration, Co-op, Weekly Challenges) account-wide (Phase 8).
    /// </summary>
    public sealed class ExtendedQuestTracker : MonoBehaviour
    {
        public static ExtendedQuestTracker Instance { get; private set; }

        [SerializeField] private List<QuestDataSO> extendedQuests = new();

        private readonly Dictionary<string, ExtendedQuestProgressData> _progress = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<QuestDataSO> ExtendedQuests => extendedQuests;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Subscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Subscribe<SurvivalNightCompletedEvent>(HandleSurvivalNight);
            EventBus.Subscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Subscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Unsubscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Unsubscribe<SurvivalNightCompletedEvent>(HandleSurvivalNight);
            EventBus.Unsubscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Unsubscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void InitializeForTests(IEnumerable<QuestDataSO> quests)
        {
            extendedQuests.Clear();
            if (quests != null) extendedQuests.AddRange(quests);
            _progress.Clear();
        }

        public ExtendedQuestProgressData GetProgress(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return default;
            return _progress.TryGetValue(questId, out var p) ? p : new ExtendedQuestProgressData { questId = questId };
        }

        public void RecordProgress(QuestObjectiveType type, string targetId = "", int amount = 1)
        {
            if (amount <= 0) return;
            bool anyChanged = false;
            for (int i = 0; i < extendedQuests.Count; i++)
            {
                QuestDataSO q = extendedQuests[i];
                if (q == null || q.objectiveType != type) continue;
                if (!MatchesTarget(q, type, targetId))
                {
                    continue;
                }

                ExtendedQuestProgressData p = GetProgress(q.questId);
                if (p.claimed) continue;

                int prevCount = p.currentCount;
                p.questId = q.questId;
                p.currentCount = Mathf.Min(Mathf.Max(1, q.targetCount), p.currentCount + amount);
                p.completed = p.currentCount >= Mathf.Max(1, q.targetCount);
                _progress[q.questId] = p;
                if (p.currentCount != prevCount) anyChanged = true;
            }

            if (anyChanged)
            {
                if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
                {
                    SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                }
                EventBus.Publish(new QuestsUpdatedEvent());
            }
        }

        private static bool MatchesTarget(QuestDataSO q, QuestObjectiveType type, string targetId)
        {
            if (string.IsNullOrEmpty(q.targetId)) return true;
            if (string.IsNullOrEmpty(targetId)) return false;
            if (string.Equals(q.targetId, targetId, StringComparison.OrdinalIgnoreCase)) return true;
            if (type == QuestObjectiveType.DefeatBoss &&
                targetId.IndexOf(q.targetId, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        public bool CanClaim(QuestDataSO quest) => CanClaim(quest, InventoryManager.Instance);

        public bool CanClaim(QuestDataSO quest, InventoryManager inventory)
        {
            if (quest == null || string.IsNullOrEmpty(quest.questId)) return false;
            ExtendedQuestProgressData p = GetProgress(quest.questId);
            if (!p.completed || p.claimed) return false;
            if (quest.requiredTurnInItem != null && quest.requiredTurnInCount > 0)
            {
                if (inventory == null || inventory.GetItemCount(quest.requiredTurnInItem) < quest.requiredTurnInCount)
                {
                    return false;
                }
            }
            return true;
        }

        public bool TryClaimReward(QuestDataSO quest, PlayerSaveData save) => TryClaimReward(quest, save, InventoryManager.Instance);

        public bool TryClaimReward(QuestDataSO quest, PlayerSaveData save, InventoryManager inventory)
        {
            if (!CanClaim(quest, inventory)) return false;

            var toRemove = new List<InventoryItemDelta>(1);
            if (quest.requiredTurnInItem != null && quest.requiredTurnInCount > 0)
            {
                toRemove.Add(new InventoryItemDelta(quest.requiredTurnInItem, quest.requiredTurnInCount));
            }

            var toAdd = new List<InventoryItemDelta>();
            if (quest.rewardItems != null)
            {
                for (int i = 0; i < quest.rewardItems.Length; i++)
                {
                    ItemDataSO item = quest.rewardItems[i];
                    if (item == null) continue;
                    int qty = (quest.rewardQuantities != null && i < quest.rewardQuantities.Length)
                        ? Mathf.Max(1, quest.rewardQuantities[i])
                        : 1;
                    toAdd.Add(new InventoryItemDelta(item, qty));
                }
            }

            if (toAdd.Count > 0 || toRemove.Count > 0)
            {
                if (inventory == null || !inventory.TryExecuteTransaction(toRemove, toAdd.Count > 0 ? toAdd : null, out _))
                {
                    EventBus.Publish(new QuestsUpdatedEvent("Mochila llena o faltan objetos para reclamar la recompensa."));
                    return false;
                }
            }

            ExtendedQuestProgressData p = GetProgress(quest.questId);
            p.claimed = true;
            _progress[quest.questId] = p;

            if (save != null)
            {
                save.gold += Mathf.Max(0, quest.rewardGold);
                save.survivalTokens += Mathf.Max(0, quest.rewardSurvivalTokens);
                save.gems += Mathf.Max(0, quest.rewardGems);
                SaveToPlayerData(save);
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                if (Application.isPlaying && GameManager.Instance != null && ReferenceEquals(save, GameManager.Instance.CurrentSaveData))
                {
                    GameManager.Instance.SaveGame();
                }
            }
            EventBus.Publish(new QuestsUpdatedEvent($"Misión completada: {quest.title}"));
            return true;
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            save.extendedQuests ??= new List<ExtendedQuestProgressData>();
            save.extendedQuests.Clear();
            foreach (var kv in _progress)
            {
                save.extendedQuests.Add(kv.Value);
            }
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            _progress.Clear();
            if (save == null || save.extendedQuests == null) return;
            for (int i = 0; i < save.extendedQuests.Count; i++)
            {
                var p = save.extendedQuests[i];
                if (!string.IsNullOrEmpty(p.questId))
                {
                    _progress[p.questId] = p;
                }
            }
        }

        public static bool ValidateQuestAsset(QuestDataSO quest, out string error)
        {
            if (quest == null) { error = "QuestDataSO es nulo."; return false; }
            if (string.IsNullOrWhiteSpace(quest.questId)) { error = "questId vacío."; return false; }
            if (string.IsNullOrWhiteSpace(quest.title)) { error = $"{quest.questId}: title vacío."; return false; }
            if (quest.targetCount < 1 || quest.targetCount > 100) { error = $"{quest.questId}: targetCount fuera de rango (1..100)."; return false; }
            if (quest.rewardGold <= 0 && quest.rewardSurvivalTokens <= 0 && quest.rewardGems <= 0)
            {
                error = $"{quest.questId}: sin recompensa.";
                return false;
            }
            error = string.Empty;
            return true;
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            RecordProgress(evt.IsBoss ? QuestObjectiveType.DefeatBoss : QuestObjectiveType.DefeatEnemies, evt.EnemyId, 1);
            if (evt.IsBoss) RecordProgress(QuestObjectiveType.WeeklyMilestone, "boss", 1);
            if (CoopRuntimeBridge.IsCoopSessionActive) RecordProgress(QuestObjectiveType.CoopSessionActivity, "combat", 1);
        }

        private void HandleResourceHarvested(ResourceHarvestedEvent evt)
        {
            RecordProgress(QuestObjectiveType.GatherResource, evt.DropItemId, 1);
        }

        private void HandleSurvivalNight(SurvivalNightCompletedEvent evt)
        {
            RecordProgress(QuestObjectiveType.WeeklyMilestone, "survival_night", 1);
        }

        private void HandleTrapPlaced(TrapPlacedEvent evt)
        {
            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                RecordProgress(QuestObjectiveType.CoopSessionActivity, "build", 1);
            }
        }

        private void HandleSaveLoaded(SaveLoadedEvent evt)
        {
            LoadFromPlayerData(GameManager.Instance?.CurrentSaveData);
        }
    }
}
