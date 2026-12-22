using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public readonly struct AchievementDefinition
    {
        public string AchievementId { get; }
        public string Title { get; }
        public string Description { get; }
        public int RewardGold { get; }
        public int RewardGems { get; }

        public AchievementDefinition(string id, string title, string description, int rewardGold, int rewardGems)
        {
            AchievementId = id;
            Title = title;
            Description = description;
            RewardGold = rewardGold;
            RewardGems = rewardGems;
        }
    }

    /// <summary>
    /// Account-wide Codex (Bestiary, Item Book, Boss Registry, Pet Collection, Personal Stats)
    /// and 12 claimable Achievements + Town Trophies (Phase 8).
    /// </summary>
    public sealed class CodexAchievementSystem : MonoBehaviour
    {
        public static CodexAchievementSystem Instance { get; private set; }

        private static readonly AchievementDefinition[] Achievements =
        {
            new("ach_slayer_10", "Cazador Novato", "Derrota 10 enemigos.", 100, 1),
            new("ach_slayer_100", "Azote de Monstruos", "Derrota 100 enemigos.", 500, 3),
            new("ach_boss_1", "Matagigantes", "Derrota a tu primer jefe.", 250, 2),
            new("ach_boss_5", "Conquistador del Reino", "Derrota 5 jefes distintos.", 800, 5),
            new("ach_bestiary_5", "Erudito del Bestiario", "Descubre 5 tipos de enemigos.", 200, 2),
            new("ach_items_10", "Coleccionista", "Descubre 10 objetos distintos.", 200, 2),
            new("ach_pets_2", "Amigo de Bestias", "Consigue 2 mascotas.", 250, 2),
            new("ach_fish_1", "Primer Anzuelo", "Captura tu primer pez.", 100, 1),
            new("ach_fish_10", "Maestro Pescador", "Captura 10 peces.", 350, 3),
            new("ach_crops_5", "Mano Verde", "Cosecha 5 cultivos en el jardín.", 180, 1),
            new("ach_town_3", "Arquitecto del Pueblo", "Mejora edificios del pueblo 3 veces.", 300, 2),
            new("ach_survival_5", "Leyenda Nocturna", "Sobrevive 5 noches en Supervivencia.", 500, 4)
        };

        private CodexSaveData _codex = new();

        public static IReadOnlyList<AchievementDefinition> AllAchievements => Achievements;
        public CodexSaveData Codex => _codex;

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
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Subscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Unsubscribe<SaveLoadedEvent>(HandleSaveLoaded);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            if (Instance == null) Instance = this;
            if (save == null) return;
            save.codex ??= new CodexSaveData();
            save.codex.EnsureInitialized();
            _codex = save.codex;
            EvaluateAchievements(save);
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;
            _codex.EnsureInitialized();
            save.codex = _codex;
        }

        public void RecordEnemyKill(string enemyId, bool isBoss = false)
        {
            _codex.EnsureInitialized();
            _codex.totalEnemiesDefeated++;
            if (!string.IsNullOrEmpty(enemyId))
            {
                int idx = _codex.discoveredEnemyIds.IndexOf(enemyId);
                if (idx < 0)
                {
                    _codex.discoveredEnemyIds.Add(enemyId);
                    _codex.enemyKillCounts.Add(1);
                }
                else
                {
                    while (_codex.enemyKillCounts.Count <= idx) _codex.enemyKillCounts.Add(0);
                    _codex.enemyKillCounts[idx]++;
                }
            }
            if (isBoss) RecordBossDefeated(enemyId);
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordBossDefeated(string bossId)
        {
            _codex.EnsureInitialized();
            if (!string.IsNullOrEmpty(bossId) && !_codex.defeatedBossIds.Contains(bossId))
            {
                _codex.defeatedBossIds.Add(bossId);
            }
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordItemDiscovered(string itemId)
        {
            _codex.EnsureInitialized();
            if (!string.IsNullOrEmpty(itemId) && !_codex.discoveredItemIds.Contains(itemId))
            {
                _codex.discoveredItemIds.Add(itemId);
            }
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordPetDiscovered(string petId)
        {
            _codex.EnsureInitialized();
            if (!string.IsNullOrEmpty(petId) && !_codex.discoveredPetIds.Contains(petId))
            {
                _codex.discoveredPetIds.Add(petId);
            }
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordFishCaught(string fishId)
        {
            _codex.EnsureInitialized();
            _codex.totalFishCaught++;
            if (!string.IsNullOrEmpty(fishId) && !_codex.caughtFishIds.Contains(fishId))
            {
                _codex.caughtFishIds.Add(fishId);
            }
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordCropHarvested()
        {
            _codex.EnsureInitialized();
            _codex.totalCropsHarvested++;
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void RecordBuildingUpgraded()
        {
            _codex.EnsureInitialized();
            _codex.totalBuildingsUpgraded++;
            EvaluateAchievements(GameManager.Instance?.CurrentSaveData);
        }

        public void EvaluateAchievements(PlayerSaveData save = null)
        {
            _codex.EnsureInitialized();
            CheckUnlock("ach_slayer_10", _codex.totalEnemiesDefeated >= 10);
            CheckUnlock("ach_slayer_100", _codex.totalEnemiesDefeated >= 100);
            CheckUnlock("ach_boss_1", _codex.defeatedBossIds.Count >= 1);
            CheckUnlock("ach_boss_5", _codex.defeatedBossIds.Count >= 5);
            CheckUnlock("ach_bestiary_5", _codex.discoveredEnemyIds.Count >= 5);
            CheckUnlock("ach_items_10", _codex.discoveredItemIds.Count >= 10);
            CheckUnlock("ach_pets_2", _codex.discoveredPetIds.Count >= 2);
            CheckUnlock("ach_fish_1", _codex.totalFishCaught >= 1);
            CheckUnlock("ach_fish_10", _codex.totalFishCaught >= 10);
            CheckUnlock("ach_crops_5", _codex.totalCropsHarvested >= 5);
            CheckUnlock("ach_town_3", _codex.totalBuildingsUpgraded >= 3);
            CheckUnlock("ach_survival_5", save != null && save.highestSurvivalDay >= 5);
        }

        public bool IsAchievementUnlocked(string id) => _codex.unlockedAchievementIds.Contains(id);
        public bool IsAchievementClaimed(string id) => _codex.claimedAchievementIds.Contains(id);

        public bool TryClaimAchievement(string id, PlayerSaveData save)
        {
            _codex.EnsureInitialized();
            if (!IsAchievementUnlocked(id) || IsAchievementClaimed(id)) return false;

            AchievementDefinition? found = null;
            for (int i = 0; i < Achievements.Length; i++)
            {
                if (Achievements[i].AchievementId == id) { found = Achievements[i]; break; }
            }
            if (!found.HasValue) return false;

            _codex.claimedAchievementIds.Add(id);
            if (save != null)
            {
                save.gold += found.Value.RewardGold;
                save.gems += found.Value.RewardGems;
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                if (Application.isPlaying && GameManager.Instance != null && ReferenceEquals(save, GameManager.Instance.CurrentSaveData))
                {
                    GameManager.Instance.SaveGame();
                }
            }
            return true;
        }

        public int GetUnlockedTrophyCount()
        {
            _codex.EnsureInitialized();
            return _codex.defeatedBossIds.Count + _codex.unlockedAchievementIds.Count;
        }

        private void CheckUnlock(string id, bool condition)
        {
            if (condition && !_codex.unlockedAchievementIds.Contains(id))
            {
                _codex.unlockedAchievementIds.Add(id);
            }
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt) => RecordEnemyKill(evt.EnemyId, evt.IsBoss);
        private void HandlePickupCollected(PickupCollectedEvent evt) => RecordItemDiscovered(evt.ItemId);
        private void HandleSaveLoaded(SaveLoadedEvent evt) => LoadFromPlayerData(GameManager.Instance?.CurrentSaveData);
    }
}
