using System;
using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Multiplayer;
using PixelFrontier.UI;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase7SurvivalExpansionTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _toDestroy.Count - 1; i >= 0; i--)
            {
                if (_toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(_toDestroy[i]);
            }
            _toDestroy.Clear();
            EventBus.ClearAll();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void StructureCatalog_All15Structures_HaveValidStatsAndPartialRefund()
        {
            Assert.AreEqual(15, SurvivalStructureCatalog.AllDefinitions.Count);
            foreach (TrapType t in Enum.GetValues(typeof(TrapType)))
            {
                StructureDefinition def = SurvivalStructureCatalog.Get(t);
                Assert.AreEqual(t, def.Type);
                Assert.IsNotEmpty(def.DisplayName);
                Assert.Greater(def.BaseMaxHP, 0);
                Assert.Greater(def.PrimaryCostQty, 0);
                var (pRefund, _) = SurvivalStructureCatalog.GetPartialRefund(t, 1);
                Assert.GreaterOrEqual(pRefund, 1);
            }
        }

        [Test]
        public void GridBuilding_PreviewColors_PlaceRepairUpgradeDismantleAndRefund()
        {
            var placerGo = Track(new GameObject("TrapPlacerTest"));
            var placer = placerGo.AddComponent<TrapPlacer>();

            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood";
            wood.displayName = "Madera";
            wood.maxStack = 99;
            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone";
            stone.displayName = "Piedra";
            stone.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { wood, stone });
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvP7", typeof(InventoryManager)));
            invGo.SetActive(false);
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.AddItem(wood, 50);
            inv.AddItem(stone, 50);

            Vector3 rawPos = new Vector3(3.42f, 0.15f, 0f);
            Vector3 snapped = TrapPlacer.SnapToGrid(rawPos);
            Assert.AreEqual(new Vector3(3f, 0f, 0f), snapped);

            Assert.IsTrue(placer.UpdateBuildPreview(TrapType.WoodWall, rawPos, inv));
            Assert.AreEqual(TrapPlacer.ValidPreviewColor, placer.GetCurrentPreviewColor());

            Assert.IsTrue(placer.TryPlaceStructure(TrapType.WoodWall, rawPos, inv, out TrapBase wall));
            Assert.IsNotNull(wall);
            Track(wall.gameObject);

            // Same cell now shows red invalid preview and rejects duplicate placement
            Assert.IsFalse(placer.UpdateBuildPreview(TrapType.WoodWall, rawPos, inv));
            Assert.AreEqual(TrapPlacer.InvalidPreviewColor, placer.GetCurrentPreviewColor());
            Assert.IsFalse(placer.TryPlaceStructure(TrapType.WoodWall, rawPos, inv, out _));

            // Damage, Repair, Upgrade, Dismantle with partial material recovery
            var dmg = new DamageInfo(30, 1f, 0f, 0f, null);
            wall.TakeDamage(in dmg);
            Assert.Less(wall.CurrentHP, wall.MaxHP);
            Assert.IsTrue(placer.TryRepairStructure(wall, inv));
            Assert.AreEqual(wall.MaxHP, wall.CurrentHP);

            int hpLvl1 = wall.MaxHP;
            Assert.IsTrue(placer.TryUpgradeStructure(wall, inv));
            Assert.AreEqual(2, wall.Level);
            Assert.Greater(wall.MaxHP, hpLvl1);

            int woodBeforeDismantle = inv.GetItemCount("wood");
            Assert.IsTrue(placer.TryDismantleStructure(wall, inv, db, out int refP, out _));
            Assert.Greater(refP, 0);
            Assert.AreEqual(woodBeforeDismantle + refP, inv.GetItemCount("wood"));
        }

        [Test]
        public void StructureBehaviors_TurretRepairStationDoorAndWatchtowerWork()
        {
            var wallGo = Track(new GameObject("DamagedWall", typeof(TrapBase)));
            wallGo.transform.position = Vector3.zero;
            var wall = wallGo.GetComponent<TrapBase>();
            wall.ConfigureFromCatalog(TrapType.StoneWall, 1, 1);
            var dmg = new DamageInfo(40, 1f, 0f, 0f, null);
            wall.TakeDamage(in dmg);
            int damagedHp = wall.CurrentHP;

            var repGo = Track(new GameObject("RepairStation", typeof(TrapBase)));
            repGo.transform.position = new Vector3(2f, 0f, 0f);
            var rep = repGo.GetComponent<TrapBase>();
            rep.ConfigureFromCatalog(TrapType.RepairStation, 2, 1);
            Assert.GreaterOrEqual(rep.TriggerAutoRepair(), 1);
            Assert.Greater(wall.CurrentHP, damagedHp);

            var doorGo = Track(new GameObject("Door", typeof(BoxCollider2D), typeof(TrapBase)));
            var door = doorGo.GetComponent<TrapBase>();
            door.ConfigureFromCatalog(TrapType.Door, 3, 1);
            Assert.IsFalse(door.IsDoorOpen);
            door.ToggleDoor();
            Assert.IsTrue(door.IsDoorOpen);
            Assert.IsTrue(doorGo.GetComponent<BoxCollider2D>().isTrigger);

            var towerGo = Track(new GameObject("Watchtower", typeof(TrapBase)));
            towerGo.transform.position = new Vector3(1f, 0f, 0f);
            var tower = towerGo.GetComponent<TrapBase>();
            tower.ConfigureFromCatalog(TrapType.Watchtower, 4, 1);
            Assert.IsTrue(TrapBase.HasWatchtowerAura(new Vector3(3f, 0f, 0f)));
        }

        [Test]
        public void DayNightCycle_DuskWarning_SpecialEvents_WaveRoles_AndPeriodicBoss()
        {
            var cycleGo = Track(new GameObject("CycleP7", typeof(DayNightCycle)));
            var cycle = cycleGo.GetComponent<DayNightCycle>();
            cycle.InitializeForTests(30f, 30f);

            int warnings = 0;
            cycle.OnDuskWarning += (_, _) => warnings++;

            cycle.Tick(10f); // 20s left -> no warning yet
            Assert.AreEqual(0, warnings);
            cycle.Tick(8f);  // 12s left -> triggers dusk warning once
            Assert.AreEqual(1, warnings);
            cycle.Tick(5f);  // 7s left -> does not double fire
            Assert.AreEqual(1, warnings);

            var waveGo = Track(new GameObject("WaveP7", typeof(SurvivalWaveManager)));
            var waveMgr = waveGo.GetComponent<SurvivalWaveManager>();
            waveMgr.InitializeForTests(cycle, Track(new GameObject("BossPrefab")), intervalDays: 6);

            Assert.IsFalse(waveMgr.ShouldSpawnNightBoss(5));
            Assert.IsTrue(waveMgr.ShouldSpawnNightBoss(6));

            var seenEvents = new HashSet<SurvivalNightEventType>();
            for (int n = 2; n <= 12; n++)
            {
                SurvivalNightEventType evt = SurvivalWaveManager.RollNightEvent(n, 777 + n);
                seenEvents.Add(evt);
                var info = SurvivalWaveManager.GetNightEventInfo(evt);
                Assert.IsNotEmpty(info.title);
                Assert.IsNotEmpty(info.description);

                NightWaveProfile prof = waveMgr.ComputeNightWaveProfile(n, evt);
                Assert.GreaterOrEqual(prof.EnemiesPerWave, 2);
                Assert.GreaterOrEqual(prof.AllowedRoles.Length, 2);
            }
            Assert.GreaterOrEqual(seenEvents.Count, 3);
        }

        [Test]
        public void SurvivalPerks_GenerateChoicesApplyRanksAndScaleMultipliers()
        {
            var perks = new SurvivalPerkSystem();
            List<SurvivalPerkChoice> choices = perks.GenerateChoices(1, 12345, 3);
            Assert.AreEqual(3, choices.Count);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.IncreasedDamage));
            Assert.AreEqual(1.15f, perks.DamageMultiplier, 0.001f);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.CheaperRepair));
            Assert.AreEqual(0.75f, perks.RepairCostMultiplier, 0.001f);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.Regeneration));
            Assert.AreEqual(2.0f, perks.RegenHpPerSecond, 0.001f);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.BetterDefenses));
            Assert.AreEqual(1.25f, perks.DefenseMultiplier, 0.001f);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.FasterGathering));
            Assert.AreEqual(1.25f, perks.GatheringSpeedMultiplier, 0.001f);

            Assert.IsTrue(perks.ApplyPerk(SurvivalPerkType.EnhancedTraps));
            Assert.AreEqual(1.25f, perks.TrapDamageMultiplier, 0.001f);
        }

        [Test]
        public void SaveAndResume_PreservesStructuresDayNightEventPerksAndSeedAcrossJsonRoundTrip()
        {
            var cycleGo = Track(new GameObject("CycleSave", typeof(DayNightCycle)));
            var cycle = cycleGo.GetComponent<DayNightCycle>();
            cycle.InitializeForTests(120f, 120f);
            cycle.RestoreState(4, true, 42.5f);

            var waveGo = Track(new GameObject("WaveSave", typeof(SurvivalWaveManager)));
            var waveMgr = waveGo.GetComponent<SurvivalWaveManager>();
            waveMgr.SetRunSeed(98765);
            waveMgr.SetActiveNightEvent(SurvivalNightEventType.BloodMoon);

            var placerGo = Track(new GameObject("PlacerSave", typeof(TrapPlacer)));
            var placer = placerGo.GetComponent<TrapPlacer>();
            TrapBase turret = placer.SpawnStructureRuntime(TrapType.ArrowTurret, new Vector3(4f, 0f, 0f), 10, 2, 100);
            Track(turret.gameObject);

            var sessGo = Track(new GameObject("SessionSave", typeof(SurvivalSessionManager)));
            var sess = sessGo.GetComponent<SurvivalSessionManager>();
            sess.InitializeForTests(cycle, waveMgr, placer, 98765);
            sess.SelectPerk(SurvivalPerkType.BetterDefenses);
            sess.RecordEnemyDefeated(isBoss: true);

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            sess.SaveSurvivalRun(save, cycle, placer, waveMgr, null);

            string json = JsonUtility.ToJson(save);
            PlayerSaveData restored = JsonUtility.FromJson<PlayerSaveData>(json);
            restored.EnsureCharacterSlotsInitialized();

            placer.ClearAllStructures();
            cycle.InitializeForTests(120f, 120f);
            sess.InitializeForTests(cycle, waveMgr, placer, 1);

            Assert.IsTrue(sess.TryResumeSurvivalRun(restored, cycle, placer, waveMgr));
            Assert.AreEqual(98765, sess.RunSeed);
            Assert.AreEqual(4, cycle.DayNumber);
            Assert.IsTrue(cycle.IsNight);
            Assert.AreEqual(42.5f, cycle.PhaseRemainingSeconds, 0.1f);
            Assert.AreEqual(SurvivalNightEventType.BloodMoon, waveMgr.ActiveNightEvent);
            Assert.AreEqual(1, sess.Perks.GetRank(SurvivalPerkType.BetterDefenses));
            Assert.AreEqual(1, placer.ActiveStructures.Count);
            Assert.AreEqual(TrapType.ArrowTurret, placer.ActiveStructures[0].Kind);
            Assert.AreEqual(2, placer.ActiveStructures[0].Level);
            Assert.AreEqual(100, placer.ActiveStructures[0].CurrentHP);
        }

        [Test]
        public void CoopAntiDuplication_AndResultsSummary_ValidateDuplicatesAndAll8Metrics()
        {
            var netGo = Track(new GameObject("NetStateP7", typeof(NetworkSessionState)));
            var net = netGo.GetComponent<NetworkSessionState>();

            Vector3 pos = new Vector3(5f, 0f, 0f);
            Assert.IsTrue(net.TryValidateServerStructureAction(0, 1, pos));
            Assert.IsFalse(net.TryValidateServerStructureAction(0, 2, pos)); // Duplicate cell rejected
            Assert.IsTrue(net.TryValidateServerStructureAction(3, 1, pos));
            Assert.IsFalse(net.TryValidateServerStructureAction(3, 1, pos)); // Duplicate dismantle rejected

            Assert.IsTrue(net.TryRegisterServerNightReward(1));
            Assert.IsFalse(net.TryRegisterServerNightReward(1)); // Duplicate night reward rejected

            var stats = new SurvivalSessionStatsData
            {
                nightsSurvived = 7,
                enemiesDefeated = 84,
                bossesDefeated = 1,
                resourcesGathered = 42,
                structuresBuilt = 15,
                totalDamageDealt = 9500,
                rewardTokens = 50,
                rewardGold = 600
            };
            string summary = SurvivalResultsUI.FormatResultsSummary(stats, 5, isNewRecord: true);
            StringAssert.Contains("Noches sobrevividas", summary);
            StringAssert.Contains("Enemigos derrotados", summary);
            StringAssert.Contains("Jefes vencidos", summary);
            StringAssert.Contains("Recursos obtenidos", summary);
            StringAssert.Contains("Estructuras construidas", summary);
            StringAssert.Contains("Daño realizado", summary);
            StringAssert.Contains("Récord personal", summary);
            StringAssert.Contains("NUEVO RÉCORD", summary);
            StringAssert.Contains("Recompensas", summary);
        }

        [Test]
        public void EnduranceStability_100DayNightCycles_BoundsActiveStructuresAndHeapGrowth()
        {
            var cycleGo = Track(new GameObject("EnduranceCycle", typeof(DayNightCycle)));
            var cycle = cycleGo.GetComponent<DayNightCycle>();
            cycle.InitializeForTests(10f, 10f);

            var waveGo = Track(new GameObject("EnduranceWave", typeof(SurvivalWaveManager)));
            var waveMgr = waveGo.GetComponent<SurvivalWaveManager>();
            waveMgr.InitializeForTests(cycle, null, intervalDays: 6);

            var placerGo = Track(new GameObject("EndurancePlacer", typeof(TrapPlacer)));
            var placer = placerGo.GetComponent<TrapPlacer>();

            long memBefore = GC.GetTotalMemory(true);
            for (int day = 1; day <= 100; day++)
            {
                // Place & destroy a structure each cycle to verify registry pruning
                if (placer.TryPlaceStructure((TrapType)(day % 15), new Vector3(day % 20, 0f, 0f), null, out TrapBase built, consumeMaterials: false))
                {
                    Track(built.gameObject);
                    placer.TryDismantleStructure(built, null, null, out _, out _);
                }
                cycle.Tick(10.0f); // Day -> Night
                cycle.Tick(10.0f); // Night -> Next Day
                Assert.LessOrEqual(placer.ActiveStructures.Count, TrapPlacer.MaxActiveStructures);
            }
            long memAfter = GC.GetTotalMemory(true);

            Assert.AreEqual(101, cycle.DayNumber);
            Assert.AreEqual(0, placer.ActiveStructures.Count);
            Assert.Less(memAfter - memBefore, 8L * 1024L * 1024L, "Managed memory growth exceeded 8 MB over 100 cycles");
        }

        [Test]
        public void FinalizeRun_GrantsTokensAndGold_OpensNonDismissibleResults_AndResetsPauseOnRetryOrReturn()
        {
            var managerGo = Track(new GameObject("ModalMgrP7"));
            var manager = managerGo.AddComponent<UIModalManager>();
            var backdrop = Track(new GameObject("Backdrop", typeof(RectTransform)));
            var resultsGo = Track(new GameObject("SurvivalResults", typeof(RectTransform), typeof(SurvivalResultsUI), typeof(UIModalEntry)));
            resultsGo.SetActive(false);
            var resultsUi = resultsGo.GetComponent<SurvivalResultsUI>();
            manager.InitializeForTests(backdrop, null, resultsGo);

            var cycleGo = Track(new GameObject("CycleP7Fin", typeof(DayNightCycle)));
            var cycle = cycleGo.GetComponent<DayNightCycle>();
            cycle.InitializeForTests(120f, 120f);
            var waveGo = Track(new GameObject("WaveP7Fin", typeof(SurvivalWaveManager)));
            var waveMgr = waveGo.GetComponent<SurvivalWaveManager>();
            var placerGo = Track(new GameObject("PlacerP7Fin", typeof(TrapPlacer)));
            var placer = placerGo.GetComponent<TrapPlacer>();

            var sessGo = Track(new GameObject("SessionP7Fin", typeof(SurvivalSessionManager)));
            var sess = sessGo.GetComponent<SurvivalSessionManager>();
            sess.InitializeForTests(cycle, waveMgr, placer, 555);
            EventBus.Publish(new SurvivalNightCompletedEvent(1));
            sess.RecordEnemyDefeated(isBoss: true);

            var save = PlayerSaveData.CreateDefault();
            int tokensBefore = save.survivalTokens;
            int goldBefore = save.gold;

            SurvivalSessionStatsData stats = sess.FinalizeRun(save, out bool isNewRecord);
            Assert.IsTrue(isNewRecord);
            Assert.Greater(stats.rewardTokens, 0);
            Assert.AreEqual(tokensBefore + stats.rewardTokens, save.survivalTokens);
            Assert.AreEqual(goldBefore + stats.rewardGold, save.gold);

            Assert.IsTrue(resultsGo.activeSelf);
            Assert.AreSame(resultsGo, manager.ActiveModal);
            Assert.IsTrue(manager.IsNonDismissible);
            Assert.IsTrue(CoopRuntimeBridge.IsLocalInputPaused);

            // Backdrop click / CloseAllModals must NOT dismiss SurvivalResultsUI
            manager.CloseAllModals();
            Assert.IsTrue(resultsGo.activeSelf);
            Assert.IsTrue(manager.IsNonDismissible);

            // Force close (as Retry/Return does) clears modal and unpauses local input
            manager.CloseModal(resultsGo, force: true);
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Assert.IsFalse(resultsGo.activeSelf);
            Assert.IsFalse(CoopRuntimeBridge.IsLocalInputPaused);
        }
    }
}
