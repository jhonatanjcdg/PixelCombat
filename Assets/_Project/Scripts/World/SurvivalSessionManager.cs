using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Coordinates a Survival run: live stats, temporary night perks, save/resume state,
    /// regeneration/aura ticks, and end-of-run summary + personal record tracking (Phase 7).
    /// </summary>
    public sealed class SurvivalSessionManager : MonoBehaviour
    {
        public static SurvivalSessionManager Instance { get; private set; }

        [SerializeField] private DayNightCycle dayNightCycle;
        [SerializeField] private SurvivalWaveManager waveManager;
        [SerializeField] private TrapPlacer trapPlacer;
        [SerializeField] private SurvivalResultsUI resultsUI;

        private readonly SurvivalPerkSystem _perkSystem = new();
        private readonly SurvivalSessionStatsData _stats = new();
        private int _runSeed = 12345;
        private float _regenAccumulator;
        private int _lastRewardedDay = -1;
        private bool _subscribed;

        public SurvivalPerkSystem Perks => _perkSystem;
        public SurvivalSessionStatsData Stats => _stats;
        public int RunSeed => _runSeed;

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
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            if (dayNightCycle == null) dayNightCycle = FindAnyObjectByType<DayNightCycle>();
            if (waveManager == null) waveManager = FindAnyObjectByType<SurvivalWaveManager>();
            if (trapPlacer == null) trapPlacer = FindAnyObjectByType<TrapPlacer>();
            if (resultsUI == null) resultsUI = FindAnyObjectByType<SurvivalResultsUI>(FindObjectsInactive.Include);

            if (CoopRuntimeBridge.IsCoopClient)
            {
                int syncedSeed = CoopRuntimeBridge.ActiveWorldSeed != 0
                    ? CoopRuntimeBridge.ActiveWorldSeed
                    : (WorldSelectionState.ActiveExpeditionSeed != 0 ? WorldSelectionState.ActiveExpeditionSeed : 12345);
                InitializeRun(syncedSeed);
                CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta?.Invoke();
                return;
            }

            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (save != null && save.survivalRun != null && save.survivalRun.hasActiveRun)
            {
                TryResumeSurvivalRun(save, dayNightCycle, trapPlacer, waveManager);
            }
            else
            {
                int seed = WorldSelectionState.ActiveExpeditionSeed != 0 ? WorldSelectionState.ActiveExpeditionSeed : 12345;
                InitializeRun(seed);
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
            EventBus.Subscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Subscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Subscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Subscribe<SurvivalNightCompletedEvent>(HandleNightCompleted);
            CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward = HandleNetworkNightReward;
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            EventBus.Unsubscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Unsubscribe<TrapPlacedEvent>(HandleTrapPlaced);
            EventBus.Unsubscribe<SurvivalNightCompletedEvent>(HandleNightCompleted);
            if (CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward == HandleNetworkNightReward)
            {
                CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward = null;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float regenRate = _perkSystem.RegenHpPerSecond;
            if (regenRate <= 0f) return;

            _regenAccumulator += regenRate * Time.deltaTime;
            if (_regenAccumulator >= 1f)
            {
                int heal = Mathf.FloorToInt(_regenAccumulator);
                _regenAccumulator -= heal;
                PlayerStats ps = EntityRegistry.GetPlayerStats();
                if (ps != null && ps.IsAlive && ps.CurrentHP < ps.MaxHP)
                {
                    ps.Heal(heal);
                }
            }
        }

        public void InitializeRun(int seed)
        {
            _runSeed = seed == 0 ? 12345 : seed;
            _perkSystem.ResetAll();
            ResetStats();
            _lastRewardedDay = -1;
            waveManager?.SetRunSeed(_runSeed);
        }

        public void InitializeForTests(DayNightCycle cycle, SurvivalWaveManager waves, TrapPlacer placer, int seed = 12345)
        {
            dayNightCycle = cycle;
            waveManager = waves;
            trapPlacer = placer;
            InitializeRun(seed);
            SubscribeEvents();
        }

        public void RecordEnemyDefeated(bool isBoss = false)
        {
            _stats.enemiesDefeated++;
            if (isBoss) _stats.bossesDefeated++;
        }

        public bool SelectPerk(SurvivalPerkType perk)
        {
            if (!_perkSystem.ApplyPerk(perk)) return false;
            ApplyPerksToActiveStructures();
            return true;
        }

        public void ApplyPerksToActiveStructures()
        {
            if (trapPlacer == null) return;
            IReadOnlyList<TrapBase> list = trapPlacer.ActiveStructures;
            float defMult = _perkSystem.DefenseMultiplier;
            float trapMult = _perkSystem.TrapDamageMultiplier;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                list[i].ApplyDefenseMultiplier(defMult);
                list[i].ApplyTrapDamageMultiplier(trapMult);
            }
        }

        public void SaveSurvivalRun(
            PlayerSaveData save,
            DayNightCycle cycle,
            TrapPlacer placer,
            SurvivalWaveManager waveMgr,
            InventoryManager inv)
        {
            if (save == null) return;
            save.survivalRun ??= new SurvivalRunSaveData();
            var run = save.survivalRun;
            run.EnsureInitialized();

            run.hasActiveRun = true;
            run.seed = _runSeed;
            run.dayNumber = cycle != null ? cycle.DayNumber : 1;
            run.isNight = cycle != null && cycle.IsNight;
            run.phaseRemainingSeconds = cycle != null ? cycle.PhaseRemainingSeconds : 120f;
            run.activeNightEvent = waveMgr != null ? (int)waveMgr.ActiveNightEvent : 0;

            if (inv != null)
            {
                run.savedWood = inv.GetItemCount("wood");
                run.savedStone = inv.GetItemCount("stone");
                run.savedIron = inv.GetItemCount("iron_ingot");
            }

            run.structures.Clear();
            if (placer != null)
            {
                IReadOnlyList<TrapBase> active = placer.ActiveStructures;
                for (int i = 0; i < active.Count; i++)
                {
                    TrapBase t = active[i];
                    if (t == null || !t.IsAlive) continue;
                    run.structures.Add(new SurvivalStructureSaveData
                    {
                        structureId = t.StructureId,
                        trapType = (int)t.Kind,
                        posX = t.transform.position.x,
                        posY = t.transform.position.y,
                        currentHP = t.CurrentHP,
                        level = t.Level
                    });
                }
            }

            run.activePerks = _perkSystem.ExportSaveData();
            run.stats = new SurvivalSessionStatsData
            {
                nightsSurvived = _stats.nightsSurvived,
                enemiesDefeated = _stats.enemiesDefeated,
                bossesDefeated = _stats.bossesDefeated,
                resourcesGathered = _stats.resourcesGathered,
                structuresBuilt = _stats.structuresBuilt,
                totalDamageDealt = _stats.totalDamageDealt,
                rewardTokens = _stats.rewardTokens,
                rewardGold = _stats.rewardGold
            };
        }

        public bool TryResumeSurvivalRun(
            PlayerSaveData save,
            DayNightCycle cycle,
            TrapPlacer placer,
            SurvivalWaveManager waveMgr)
        {
            if (save == null || save.survivalRun == null || !save.survivalRun.hasActiveRun) return false;

            var run = save.survivalRun;
            run.EnsureInitialized();

            _runSeed = run.seed == 0 ? 12345 : run.seed;
            _perkSystem.ImportSaveData(run.activePerks);

            if (run.stats != null)
            {
                _stats.nightsSurvived = run.stats.nightsSurvived;
                _stats.enemiesDefeated = run.stats.enemiesDefeated;
                _stats.bossesDefeated = run.stats.bossesDefeated;
                _stats.resourcesGathered = run.stats.resourcesGathered;
                _stats.structuresBuilt = run.stats.structuresBuilt;
                _stats.totalDamageDealt = run.stats.totalDamageDealt;
                _stats.rewardTokens = run.stats.rewardTokens;
                _stats.rewardGold = run.stats.rewardGold;
            }

            if (cycle != null)
            {
                cycle.RestoreState(run.dayNumber, run.isNight, run.phaseRemainingSeconds);
            }
            if (waveMgr != null)
            {
                waveMgr.SetRunSeed(_runSeed);
                waveMgr.SetActiveNightEvent((SurvivalNightEventType)run.activeNightEvent);
            }

            if (placer != null)
            {
                placer.ClearAllStructures();
                for (int i = 0; i < run.structures.Count; i++)
                {
                    var s = run.structures[i];
                    TrapType kind = (TrapType)Mathf.Clamp(s.trapType, 0, 14);
                    placer.SpawnStructureRuntime(kind, new Vector3(s.posX, s.posY, 0f), s.structureId, Mathf.Max(1, s.level), s.currentHP);
                }
                ApplyPerksToActiveStructures();
            }

            return true;
        }

        public SurvivalSessionStatsData FinalizeRun(PlayerSaveData save, out bool isNewRecord)
        {
            int bonusTokens = _stats.nightsSurvived * 5 + _stats.bossesDefeated * 15;
            int bonusGold = _stats.nightsSurvived * 25 + _stats.enemiesDefeated * 4 + _stats.bossesDefeated * 60;
            _stats.rewardTokens = Mathf.Max(_stats.rewardTokens, bonusTokens);
            _stats.rewardGold += bonusGold;

            isNewRecord = false;
            if (save != null)
            {
                if (_stats.nightsSurvived > save.highestSurvivalDay)
                {
                    save.highestSurvivalDay = _stats.nightsSurvived;
                    isNewRecord = true;
                }
                save.survivalTokens += _stats.rewardTokens;
                save.gold += bonusGold;
                save.survivalRun ??= new SurvivalRunSaveData();
                save.survivalRun.hasActiveRun = false;
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                CodexAchievementSystem.Instance?.EvaluateAchievements(save);

                if (Application.isPlaying && GameManager.Instance != null && ReferenceEquals(save, GameManager.Instance.CurrentSaveData))
                {
                    GameManager.Instance.SaveGame();
                }
            }

            EventBus.Publish(new SurvivalRunEndedEvent(_stats.nightsSurvived, isNewRecord));
            SurvivalResultsUI ui = resultsUI != null ? resultsUI : FindAnyObjectByType<SurvivalResultsUI>(FindObjectsInactive.Include);
            if (ui != null)
            {
                int personalBest = save != null ? save.highestSurvivalDay : _stats.nightsSurvived;
                ui.ShowResults(_stats, personalBest, isNewRecord);
            }
            return _stats;
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt) => RecordEnemyDefeated(evt.IsBoss);

        private void HandleDamageDealt(DamageDealtEvent evt)
        {
            if (evt.TargetIsPlayer || evt.Amount <= 0) return;
            _stats.totalDamageDealt += evt.Amount;
        }

        private void HandleResourceHarvested(ResourceHarvestedEvent evt) => _stats.resourcesGathered++;
        private void HandleTrapPlaced(TrapPlacedEvent evt) => _stats.structuresBuilt++;

        private void HandleNightCompleted(SurvivalNightCompletedEvent evt)
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            if (evt.SurvivedDay <= _lastRewardedDay) return;
            _lastRewardedDay = evt.SurvivedDay;
            _stats.nightsSurvived++;
            _stats.rewardTokens += 5;
            EventBus.Publish(new SurvivalPerkChoicesReadyEvent(evt.SurvivedDay));

            if (CoopRuntimeBridge.IsCoopHost)
            {
                CoopRuntimeBridge.OnHostPublishSurvivalNightReward?.Invoke(evt.SurvivedDay, 5, 25);
            }
        }

        private void HandleNetworkNightReward(int survivedDay, int tokens, int gold)
        {
            if (!CoopRuntimeBridge.IsCoopClient || survivedDay <= _lastRewardedDay) return;
            _lastRewardedDay = survivedDay;
            _stats.nightsSurvived++;
            _stats.rewardTokens += tokens;
            _stats.rewardGold += gold;
            if (GameManager.Instance?.CurrentSaveData != null)
            {
                PlayerSaveData save = GameManager.Instance.CurrentSaveData;
                save.survivalTokens += tokens;
                save.gold += gold;
                if (survivedDay > save.highestSurvivalDay)
                {
                    save.highestSurvivalDay = survivedDay;
                }
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
                if (Application.isPlaying)
                {
                    GameManager.Instance.SaveGame();
                }
            }
            EventBus.Publish(new SurvivalPerkChoicesReadyEvent(survivedDay));
        }

        private void ResetStats()
        {
            _stats.nightsSurvived = 0;
            _stats.enemiesDefeated = 0;
            _stats.bossesDefeated = 0;
            _stats.resourcesGathered = 0;
            _stats.structuresBuilt = 0;
            _stats.totalDamageDealt = 0;
            _stats.rewardTokens = 0;
            _stats.rewardGold = 0;
        }
    }
}
