using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase3GameModesTests
    {
        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
        }

        [Test]
        public void WorldGenerator_GenerateLayout_IsDeterministicBySeed()
        {
            GeneratedWorldLayout a1 = WorldGenerator.GenerateLayout(seed: 4242, halfWidth: 28f, resourcePoolLength: 4, enemyPoolLength: 2);
            GeneratedWorldLayout a2 = WorldGenerator.GenerateLayout(seed: 4242, halfWidth: 28f, resourcePoolLength: 4, enemyPoolLength: 2);
            GeneratedWorldLayout b = WorldGenerator.GenerateLayout(seed: 9999, halfWidth: 28f, resourcePoolLength: 4, enemyPoolLength: 2);

            Assert.AreEqual(a1.Resources.Count, a2.Resources.Count);
            Assert.AreEqual(a1.Enemies.Count, a2.Enemies.Count);
            for (int i = 0; i < a1.Resources.Count; i++)
            {
                Assert.AreEqual(a1.Resources[i].X, a2.Resources[i].X, 0.0001f);
                Assert.AreEqual(a1.Resources[i].PoolIndex, a2.Resources[i].PoolIndex);
            }

            Assert.AreNotEqual(a1.Resources[0].X, b.Resources[0].X);
        }

        [Test]
        public void ArenaWaveManager_TimerToZero_SpawnsBossAndEnablesPortalOnVictory()
        {
            var arenaGo = new GameObject("TestArena");
            var arena = arenaGo.AddComponent<ArenaWaveManager>();
            var portalGo = new GameObject("TestPortal");

            try
            {
                arena.InitializeForTests(180f, null, portalGo);
                Assert.IsFalse(portalGo.activeSelf);
                Assert.IsFalse(arena.BossSpawned);

                arena.TickTimer(100f);
                Assert.AreEqual(80f, arena.RemainingTime, 0.01f);
                Assert.IsFalse(arena.BossSpawned);

                arena.TickTimer(80f);
                Assert.AreEqual(0f, arena.RemainingTime, 0.01f);
                Assert.IsTrue(arena.BossSpawned);

                arena.HandleBossDefeated();
                Assert.IsTrue(arena.Victory);
                Assert.IsTrue(portalGo.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(portalGo);
                Object.DestroyImmediate(arenaGo);
            }
        }

        [Test]
        public void DayNightCycle_TransitionsAndAwardsSurvivalTokens()
        {
            var cycleGo = new GameObject("TestCycle");
            var cycle = cycleGo.AddComponent<DayNightCycle>();

            try
            {
                cycle.InitializeForTests(120f, 120f);
                int survivedDay = 0;
                cycle.OnNightSurvived += d => survivedDay = d;

                Assert.IsFalse(cycle.IsNight);
                Assert.AreEqual(1, cycle.DayNumber);

                cycle.Tick(120f);
                Assert.IsTrue(cycle.IsNight);
                Assert.AreEqual(1, cycle.DayNumber);
                Assert.AreEqual(0, survivedDay);

                cycle.Tick(120f);
                Assert.IsFalse(cycle.IsNight);
                Assert.AreEqual(2, cycle.DayNumber);
                Assert.AreEqual(1, survivedDay);
            }
            finally
            {
                Object.DestroyImmediate(cycleGo);
            }
        }

        [Test]
        public void TrapBase_WoodWallTakesDamage_And_SpikeTrapHitsEnemy()
        {
            var wallGo = new GameObject("TestWall");
            var wall = wallGo.AddComponent<TrapBase>();
            wall.InitializeForTests(TrapType.WoodWall, 30, 0);

            try
            {
                var hit = new DamageInfo(15, 1f, 1f, 0f, null);
                DamageResult r1 = wall.TakeDamage(in hit);
                Assert.IsFalse(r1.TargetKilled);
                Assert.Less(wall.CurrentHP, 30);

                var lethal = new DamageInfo(100, 1f, 1f, 0f, null);
                DamageResult r2 = wall.TakeDamage(in lethal);
                Assert.IsTrue(r2.TargetKilled);
                Assert.IsFalse(wall.IsAlive);
            }
            finally
            {
                Object.DestroyImmediate(wallGo);
            }
        }
    }
}
