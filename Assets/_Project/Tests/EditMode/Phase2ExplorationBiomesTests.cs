using System;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEditor;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase2ExplorationBiomesTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            WorldSelectionState.SelectedWorld = null;
            WorldSelectionState.ActiveExpeditionSeed = 0;
            WorldSelectionState.ExpeditionCounter = 0;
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
            WorldSelectionState.SelectedWorld = null;
            WorldSelectionState.ActiveExpeditionSeed = 0;
            WorldSelectionState.ExpeditionCounter = 0;
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void SixBiomes_OneHundredSeedsEach_VerifyDistributionSpacingTerrainBossesAndPerformance()
        {
            string[] biomePaths =
            {
                "Assets/_Project/Data/Worlds/world_grasslands_exp.asset",
                "Assets/_Project/Data/Worlds/world_darklands_exp.asset",
                "Assets/_Project/Data/Worlds/world_mushroom_exp.asset",
                "Assets/_Project/Data/Worlds/world_snow_exp.asset",
                "Assets/_Project/Data/Worlds/world_ruins_exp.asset",
                "Assets/_Project/Data/Worlds/world_inferno_exp.asset"
            };

            var sw = Stopwatch.StartNew();
            int totalMapsGenerated = 0;

            foreach (string path in biomePaths)
            {
                var cfg = AssetDatabase.LoadAssetAtPath<WorldConfigSO>(path);
                Assert.IsNotNull(cfg, $"Missing WorldConfigSO at {path}");
                Assert.GreaterOrEqual(cfg.enemyPool.Length, 2, path);
                Assert.GreaterOrEqual(cfg.resourcePool.Length, 1, path);

                for (int s = 0; s < 100; s++)
                {
                    int seed = cfg.defaultSeed + s * 137;
                    GeneratedWorldLayout layout = WorldGenerator.GenerateMultizoneLayout(cfg, seed);
                    totalMapsGenerated++;

                    // 1. Co-op determinism check on first 5 seeds per biome
                    if (s < 5)
                    {
                        GeneratedWorldLayout mirror = WorldGenerator.GenerateMultizoneLayout(cfg, seed);
                        Assert.AreEqual(layout.DetailedEnemies.Count, mirror.DetailedEnemies.Count);
                        Assert.AreEqual(layout.Resources.Count, mirror.Resources.Count);
                        Assert.AreEqual(layout.RandomEvents.Count, mirror.RandomEvents.Count);
                    }

                    // 2. Enemy distribution: primary >= 12, secondary >= 5, no 3+ repeats, safe start respected
                    int primaryCount = 0;
                    int secondaryCount = 0;
                    int consecutive = 0;
                    int prevIdx = -1;
                    foreach (var e in layout.DetailedEnemies)
                    {
                        if (e.PoolIndex == 0) primaryCount++;
                        else secondaryCount++;

                        if (e.PoolIndex == prevIdx) consecutive++;
                        else { prevIdx = e.PoolIndex; consecutive = 1; }
                        Assert.LessOrEqual(consecutive, cfg.maxConsecutiveSameEnemy + 1, $"{cfg.worldId} seed {seed} repeated enemy");

                        Assert.GreaterOrEqual(Mathf.Abs(e.X), cfg.safeStartHalfWidth - 0.1f,
                            $"{cfg.worldId} seed {seed} enemy spawned inside safe start at {e.X}");
                    }
                    Assert.GreaterOrEqual(primaryCount, 12, $"{cfg.worldId} seed {seed} primary enemy count too low: {primaryCount}");
                    Assert.GreaterOrEqual(secondaryCount, 5, $"{cfg.worldId} seed {seed} secondary enemy count too low: {secondaryCount}");

                    // 3. Resources: all pool types present & no close overlaps (< 1.0u)
                    var seenResTypes = new HashSet<int>();
                    var resourceXs = new float[layout.Resources.Count];
                    for (int i = 0; i < layout.Resources.Count; i++)
                    {
                        seenResTypes.Add(layout.Resources[i].PoolIndex);
                        resourceXs[i] = layout.Resources[i].X;
                    }
                    // The closest pair on one axis is adjacent in sorted order.
                    Array.Sort(resourceXs);
                    float minSpacing = float.PositiveInfinity;
                    for (int i = 1; i < resourceXs.Length; i++)
                    {
                        minSpacing = Math.Min(minSpacing, resourceXs[i] - resourceXs[i - 1]);
                    }
                    Assert.GreaterOrEqual(minSpacing, 0.99f, $"{cfg.worldId} seed {seed} overlapping resources dx={minSpacing}");
                    Assert.AreEqual(cfg.resourcePool.Length, seenResTypes.Count, $"{cfg.worldId} seed {seed} missing resource types");

                    // 4. Traversable terrain & rest zones
                    bool hasRestCampfire = false;
                    foreach (var tf in layout.TerrainFeatures)
                    {
                        if (tf.Kind == TerrainFeatureKind.RestCampfire) hasRestCampfire = true;
                        if (tf.Kind == TerrainFeatureKind.Platform || tf.Kind == TerrainFeatureKind.Bridge || tf.Kind == TerrainFeatureKind.SecretRoom)
                        {
                            Assert.LessOrEqual(tf.Y, 3.6f, $"{cfg.worldId} seed {seed} unreachable platform Y={tf.Y}");
                        }
                    }
                    Assert.IsTrue(hasRestCampfire, $"{cfg.worldId} seed {seed} missing rest campfire");

                    // 5. Boss zone & chests within world bounds
                    foreach (float cx in layout.ChestXs)
                    {
                        Assert.GreaterOrEqual(cx, layout.StartX);
                        Assert.LessOrEqual(cx, layout.EndX);
                    }
                    if (layout.HasEndBoss)
                    {
                        Assert.IsTrue(layout.BossZone.HasBoss);
                        Assert.GreaterOrEqual(layout.BossZone.BossSpawnX, layout.BossZone.ArenaStartX);
                        Assert.LessOrEqual(layout.BossZone.BossSpawnX, layout.BossZone.ArenaEndX);
                    }
                }
            }

            sw.Stop();
            Assert.AreEqual(600, totalMapsGenerated);
            Assert.Less(sw.ElapsedMilliseconds, 8000, $"600 maps + full validation took too long: {sw.ElapsedMilliseconds} ms");
        }

        [Test]
        public void BossEncounter_HidesHealthBarUntilTriggered_And_EnemyDormancyWorksByProximity()
        {
            var bossGo = Track(new GameObject("TestBoss", typeof(Rigidbody2D)));
            bossGo.SetActive(false);
            var boss = bossGo.AddComponent<BossAI>();
            boss.InitializeForTests(500);
            boss.ConfigureBossZone(120f, 115f, 145f);

            int barShownCount = 0;
            EventBus.Subscribe<BossHealthChangedEvent>(evt =>
            {
                if (evt.IsActive) barShownCount++;
            });

            // Simulate Exploration mode Start(): bar must NOT show yet
            var expWorld = Track(ScriptableObject.CreateInstance<WorldConfigSO>());
            expWorld.mode = GameModeType.Exploration;
            WorldSelectionState.SelectedWorld = expWorld;
            typeof(BossAI).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(boss, null);
            Assert.IsFalse(boss.IsEncounterStarted);
            Assert.AreEqual(0, barShownCount, "Boss health bar must stay hidden until encounter starts.");

            boss.BeginEncounter();
            Assert.IsTrue(boss.IsEncounterStarted);
            Assert.AreEqual(1, barShownCount);

            // Enemy proximity dormancy
            var enemyGo = Track(new GameObject("TestEnemy", typeof(Rigidbody2D)));
            enemyGo.SetActive(false);
            var enemy = enemyGo.AddComponent<EnemyAI>();
            typeof(CombatEntityBase).GetMethod("InitializeCombatBase", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(enemy, null);
            Assert.IsTrue(enemy.EvaluateProximityDormancy(enemy.ActiveSimulationRadius + 10f));
            Assert.IsTrue(enemy.IsDormant);
            Assert.IsFalse(enemy.EvaluateProximityDormancy(5f));
            Assert.IsFalse(enemy.IsDormant);
        }

        [Test]
        public void BiomeFeatures_And_TutorialVsExpeditionSeeds_WorkAsDesigned()
        {
            // Seed locking & variation
            var cfg = Track(ScriptableObject.CreateInstance<WorldConfigSO>());
            cfg.defaultSeed = 101;
            cfg.lockTutorialSeed = true;
            Assert.AreEqual(101, WorldSelectionState.ResolveExpeditionSeed(cfg, tutorialCompleted: false));
            int exp1 = WorldSelectionState.ResolveExpeditionSeed(cfg, tutorialCompleted: true);
            int exp2 = WorldSelectionState.ResolveExpeditionSeed(cfg, tutorialCompleted: true);
            Assert.AreNotEqual(101, exp1);
            Assert.AreNotEqual(exp1, exp2);

            // BouncyMushroomPad
            var padGo = Track(new GameObject("BouncyPad"));
            var pad = padGo.AddComponent<BouncyMushroomPad>();
            var playerGo = Track(new GameObject("PlayerTest", typeof(Rigidbody2D), typeof(BoxCollider2D)));
            var rb = playerGo.GetComponent<Rigidbody2D>();
            var stats = playerGo.AddComponent<PlayerStats>();
            var status = playerGo.AddComponent<StatusEffectHandler>();
            status.InitializeForTests(stats);

            Assert.IsTrue(pad.ApplyBounce(rb));
            Assert.GreaterOrEqual(rb.linearVelocity.y, pad.BounceVelocityY - 0.1f);

            // RestCampfireStation cures Cold & heals
            stats.TakeDamage(new DamageInfo(30, 1f, 0f, 0f, null));
            int hpAfterHit = stats.CurrentHP;
            status.ApplyEffect(StatusEffectType.Cold);
            Assert.IsTrue(status.HasEffect(StatusEffectType.Cold));

            var campGo = Track(new GameObject("Campfire"));
            var camp = campGo.AddComponent<RestCampfireStation>();
            camp.Interact(playerGo);
            Assert.Greater(stats.CurrentHP, hpAfterHit);
            Assert.IsFalse(status.HasEffect(StatusEffectType.Cold));

            // RuinSealMechanism opens linked door
            var door = Track(new GameObject("SecretDoor"));
            var sealGo = Track(new GameObject("Seal"));
            var seal = sealGo.AddComponent<RuinSealMechanism>();
            seal.LinkDoor(door);
            seal.Interact(playerGo);
            Assert.IsTrue(seal.IsActivated);
            Assert.IsFalse(door.activeSelf);
        }
    }
}
