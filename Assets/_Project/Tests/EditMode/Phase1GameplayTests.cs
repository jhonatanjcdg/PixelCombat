using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase1GameplayTests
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
        public void DamageCalculator_BaseFormula_AppliesDefenseFactorAndRounding()
        {
            // (10 * 1.0) - (5 * 0.75) = 10 - 3.75 = 6.25 -> Round(6.25) = 6
            DamageCalculator.CalculationResult result = DamageCalculator.CalculateDeterministic(
                attackerAtk: 10,
                defenderDef: 5,
                skillMultiplier: 1f,
                varianceNormalized: 0f,
                critRoll: 0.99f);

            Assert.AreEqual(6, result.Damage);
            Assert.IsFalse(result.IsCritical);
        }

        [Test]
        public void DamageCalculator_HighDefense_ClampsMinimumDamageToOne()
        {
            DamageCalculator.CalculationResult result = DamageCalculator.CalculateDeterministic(
                attackerAtk: 5,
                defenderDef: 50,
                skillMultiplier: 1f,
                varianceNormalized: -1f,
                critRoll: 0.99f);

            Assert.AreEqual(1, result.Damage);
        }

        [Test]
        public void DamageCalculator_VarianceAndCritical_FollowExactBounds()
        {
            DamageCalculator.CalculationResult minVar = DamageCalculator.CalculateDeterministic(100, 0, 1f, -1f, 0.5f);
            DamageCalculator.CalculationResult neutral = DamageCalculator.CalculateDeterministic(100, 0, 1f, 0f, 0.5f);
            DamageCalculator.CalculationResult maxVar = DamageCalculator.CalculateDeterministic(100, 0, 1f, 1f, 0.5f);
            DamageCalculator.CalculationResult critHit = DamageCalculator.CalculateDeterministic(100, 0, 1f, 0f, 0.049f);
            DamageCalculator.CalculationResult nonCritEdge = DamageCalculator.CalculateDeterministic(100, 0, 1f, 0f, 0.05f);

            Assert.AreEqual(92, minVar.Damage);
            Assert.AreEqual(100, neutral.Damage);
            Assert.AreEqual(108, maxVar.Damage);
            Assert.IsTrue(critHit.IsCritical);
            Assert.AreEqual(150, critHit.Damage);
            Assert.IsFalse(nonCritEdge.IsCritical);
            Assert.AreEqual(100, nonCritEdge.Damage);
        }

        [Test]
        public void DamageCalculator_Knockback_AppliesResistanceAndVerticalLift()
        {
            Vector2 kb = DamageCalculator.CalculateKnockback(-1f, 5f, 0.2f);
            Assert.AreEqual(-4.0f, kb.x, 0.001f);
            Assert.AreEqual(1.5f, kb.y, 0.001f);
        }

        [Test]
        public void PlayerStats_VanguardDefaults_MatchGDD()
        {
            var go = new GameObject("TestPlayer");
            var stats = go.AddComponent<PlayerStats>();

            try
            {
                stats.InitializeVitals();

                Assert.AreEqual(120, stats.MaxHP);
                Assert.AreEqual(120, stats.CurrentHP);
                Assert.AreEqual(5, stats.Defense);
                Assert.AreEqual(40, stats.MaxMP);
                Assert.AreEqual(40, stats.CurrentMP);
                Assert.AreEqual(100f, stats.MaxSP, 0.001f);
                Assert.AreEqual(100f, stats.CurrentSP, 0.001f);
                Assert.AreEqual(10, stats.Attack);
                Assert.IsTrue(stats.IsAlive);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PlayerStats_SpendAndRegenStamina_WaitsDelayThenRegensAt12PerSecond()
        {
            var go = new GameObject("TestPlayer");
            var stats = go.AddComponent<PlayerStats>();

            try
            {
                stats.InitializeVitals();

                int vitalsEventCount = 0;
                EventBus.Subscribe<PlayerVitalsChangedEvent>(_ => vitalsEventCount++);

                Assert.IsTrue(stats.TrySpendStamina(30f));
                Assert.AreEqual(70f, stats.CurrentSP, 0.001f);
                Assert.IsFalse(stats.TrySpendStamina(80f));
                Assert.AreEqual(70f, stats.CurrentSP, 0.001f);

                // Before 1.2s delay expires, stamina must not regenerate.
                stats.TickStaminaRegen(1.0f);
                Assert.AreEqual(70f, stats.CurrentSP, 0.001f);

                // Cross 1.2s delay (+0.2s), then regen for 1.0s at 12 SP/s -> 70 + 12 = 82.
                stats.TickStaminaRegen(0.2f);
                Assert.AreEqual(70f, stats.CurrentSP, 0.001f);
                stats.TickStaminaRegen(1.0f);
                Assert.AreEqual(82f, stats.CurrentSP, 0.01f);

                // Regen past cap clamps at 100.
                stats.TickStaminaRegen(5.0f);
                Assert.AreEqual(100f, stats.CurrentSP, 0.001f);
                Assert.GreaterOrEqual(vitalsEventCount, 2);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PlayerStats_TakeDamageAndDie_ReducesByDefenseAndPublishesDeathEvent()
        {
            var go = new GameObject("TestPlayer");
            var stats = go.AddComponent<PlayerStats>();

            try
            {
                stats.InitializeVitals();
                stats.SetInvulnerabilityDurationForTests(0f);

                bool diedEventPublished = false;
                int damageEvents = 0;
                EventBus.Subscribe<PlayerDiedEvent>(_ => diedEventPublished = true);
                EventBus.Subscribe<DamageDealtEvent>(e =>
                {
                    if (e.TargetIsPlayer) damageEvents++;
                });

                var lightHit = new DamageInfo(10, 1f, 1f, 0f, null);
                DamageResult firstResult = stats.TakeDamage(in lightHit);

                Assert.IsFalse(firstResult.TargetKilled);
                Assert.GreaterOrEqual(firstResult.FinalDamage, 1);
                Assert.Less(stats.CurrentHP, 120);
                Assert.IsTrue(stats.IsAlive);

                bool killed = stats.ApplyDirectDamage(500);
                Assert.IsTrue(killed);
                Assert.AreEqual(0, stats.CurrentHP);
                Assert.IsFalse(stats.IsAlive);
                Assert.IsTrue(diedEventPublished);
                Assert.AreEqual(2, damageEvents);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
