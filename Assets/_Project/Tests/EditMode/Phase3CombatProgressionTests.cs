using System;
using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase3CombatProgressionTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();
        private float _savedTouchScale;
        private float _savedTouchOpacity;
        private int _savedLeftHanded;

        [SetUp]
        public void SetUp()
        {
            CoopCombatRegistry.Clear();
            EventBus.ClearAll();
            _savedTouchScale = PlayerPrefs.GetFloat(TouchControls.TouchScalePrefKey, 1.0f);
            _savedTouchOpacity = PlayerPrefs.GetFloat(TouchControls.TouchOpacityPrefKey, 0.90f);
            _savedLeftHanded = PlayerPrefs.GetInt(TouchControls.TouchLeftHandedPrefKey, 0);
        }

        [TearDown]
        public void TearDown()
        {
            CoopCombatRegistry.Clear();
            for (int i = _toDestroy.Count - 1; i >= 0; i--)
            {
                if (_toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(_toDestroy[i]);
            }
            _toDestroy.Clear();
            EventBus.ClearAll();

            PlayerPrefs.SetFloat(TouchControls.TouchScalePrefKey, _savedTouchScale);
            PlayerPrefs.SetFloat(TouchControls.TouchOpacityPrefKey, _savedTouchOpacity);
            PlayerPrefs.SetInt(TouchControls.TouchLeftHandedPrefKey, _savedLeftHanded);
            PlayerPrefs.Save();
        }

        private GameObject Track(GameObject go)
        {
            _toDestroy.Add(go);
            return go;
        }

        [Test]
        public void Progression_XpCurveScales_CapsAtLevel60_AndGrantsSkillPointsAndGold()
        {
            int xpLv1 = PlayerProgression.GetXpRequiredForNextLevel(1);
            int xpLv10 = PlayerProgression.GetXpRequiredForNextLevel(10);
            int xpLv30 = PlayerProgression.GetXpRequiredForNextLevel(30);
            Assert.Greater(xpLv10, xpLv1);
            Assert.Greater(xpLv30, xpLv10);

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            int levelUps = 0;
            int xpEvents = 0;
            EventBus.Subscribe<PlayerLevelUpEvent>(_ => levelUps++);
            EventBus.Subscribe<PlayerXpChangedEvent>(_ => xpEvents++);

            bool leveled = PlayerProgression.AddExperience(save, xpLv1 + 20, out int gained);
            Assert.IsTrue(leveled);
            Assert.GreaterOrEqual(gained, 1);
            Assert.AreEqual(2, save.level);
            Assert.AreEqual(1, save.skillPoints);
            Assert.Greater(save.gold, 0);
            Assert.AreEqual(1, levelUps);
            Assert.GreaterOrEqual(xpEvents, 1);

            // Cap at level 60
            PlayerProgression.AddExperience(save, 100_000_000, out _);
            Assert.AreEqual(PlayerProgression.DefaultMaxLevel, save.level);
            Assert.AreEqual(0, save.experience);
        }

        [Test]
        public void Progression_VanguardAndMysticHaveDistinctGrowth_AndStarterWeaponsPerSlot()
        {
            PlayerProgression.ComputeLevelBonusStats("Vanguard", 20, out int vgHp, out int vgDef, out int vgMp, out int vgAtk);
            PlayerProgression.ComputeLevelBonusStats("Mystic", 20, out int myHp, out int myDef, out int myMp, out int myAtk);

            Assert.Greater(vgHp, myHp);
            Assert.Greater(vgDef, myDef);
            Assert.Greater(myMp, vgMp);
            Assert.Greater(vgAtk, 0);
            Assert.Greater(myAtk, 0);

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.CreateOrOverwriteCharacterSlot(0, "Kael", "Vanguard");
            Assert.AreEqual("vg_heavy_strike", save.equippedSkillSlot1);
            Assert.IsTrue(save.inventory.Exists(e => e.itemId == "wood_sword"));

            save.CreateOrOverwriteCharacterSlot(1, "Lyra", "Mystic");
            Assert.AreEqual("my_magic_bolt", save.equippedSkillSlot1);
            Assert.IsTrue(save.inventory.Exists(e => e.itemId == "apprentice_staff"));

            // Switching back to slot 0 preserves Vanguard independently
            save.SwitchActiveCharacterSlot(0);
            Assert.AreEqual("Vanguard", save.heroArchetype);
            Assert.AreEqual("vg_heavy_strike", save.equippedSkillSlot1);
        }

        [Test]
        public void ClassSkills_SixPerClass_UnlockPrerequisites_EquipTwoSlots_AndExecuteWithMpCooldown()
        {
            var vgSkills = ClassSkillSystem.GetSkillsForArchetype("Vanguard");
            var mySkills = ClassSkillSystem.GetSkillsForArchetype("Mystic");
            Assert.AreEqual(6, vgSkills.Count);
            Assert.AreEqual(6, mySkills.Count);

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.CreateOrOverwriteCharacterSlot(0, "VanguardHero", "Vanguard");
            save.level = 10;
            save.skillPoints = 2;

            // Prerequisite check: vg_whirlwind requires vg_charge
            Assert.IsFalse(ClassSkillSystem.TryUnlockSkill(save, "vg_whirlwind", out _));
            Assert.IsTrue(ClassSkillSystem.TryUnlockSkill(save, "vg_charge", out _));
            Assert.IsTrue(ClassSkillSystem.TryUnlockSkill(save, "vg_whirlwind", out _));
            Assert.AreEqual(0, save.skillPoints);

            Assert.IsTrue(ClassSkillSystem.TryEquipSkill(save, "vg_whirlwind", 1, out _));
            Assert.AreEqual("vg_whirlwind", save.equippedSkillSlot2);

            var go = Track(new GameObject("PlayerSkillTest", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerStats), typeof(PlayerController), typeof(PlayerSkillExecutor)));
            var stats = go.GetComponent<PlayerStats>();
            stats.ApplyArchetype("Vanguard");
            stats.InitializeVitals();

            var executor = go.GetComponent<PlayerSkillExecutor>();
            int mpBefore = stats.CurrentMP;
            Assert.IsTrue(executor.TryCastSkill("vg_heavy_strike", out _));
            Assert.Less(stats.CurrentMP, mpBefore);
            Assert.Greater(executor.GetRemainingCooldown("vg_heavy_strike"), 0f);
            // Cooldown blocks immediate recast
            Assert.IsFalse(executor.TryCastSkill("vg_heavy_strike", out _));
        }

        [Test]
        public void Combat_DodgeCooldown_ComboProgression_ChargedAttack_AndParryCounter()
        {
            var go = Track(new GameObject("PlayerCombatTest", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerStats), typeof(PlayerController), typeof(PlayerCombat)));
            var controller = go.GetComponent<PlayerController>();
            var stats = go.GetComponent<PlayerStats>();
            var combat = go.GetComponent<PlayerCombat>();

            var invGo = Track(new GameObject("TestInventory", typeof(InventoryManager)));
            var inv = invGo.GetComponent<InventoryManager>();
            var sword = ScriptableObject.CreateInstance<ItemDataSO>();
            _toDestroy.Add(sword);
            sword.itemId = "wood_sword";
            sword.displayName = "Espada de Madera";
            sword.category = ItemCategory.Weapon;
            sword.weaponAttackType = WeaponAttackType.Melee;
            sword.maxStack = 1;
            sword.bonusATK = 8;
            sword.attackSpeed = 1.2f;
            inv.AddItem(sword, 1);

            stats.ApplyArchetype("Vanguard");
            stats.InitializeVitals();
            combat.InitializeForTests(inv);

            Assert.IsTrue(controller.TryDodge());
            Assert.IsTrue(controller.IsDodging);
            Assert.Greater(controller.DodgeCooldownRemaining, 0f);
            Assert.IsFalse(controller.TryDodge());

            // 3-hit combo cycles 0 -> 1
            int firstStep = combat.CurrentComboStep;
            Assert.IsTrue(combat.TryPerformAttack());
            Assert.AreEqual(1, combat.CurrentComboStep);
            Assert.AreNotEqual(firstStep, combat.CurrentComboStep);

            // Charged attack executes cleanly
            Assert.IsTrue(combat.ExecuteChargedAttack());

            // Block reduces damage and Parry reflects damage to attacker
            var attackerGo = Track(new GameObject("MockEnemy", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(EnemyAI)));
            var enemy = attackerGo.GetComponent<EnemyAI>();
            enemy.ApplyZoneDifficultyMultiplier(0);
            int initialEnemyHp = enemy.CurrentHP;
            Assert.Greater(initialEnemyHp, 0);

            stats.SetBlocking(true);
            stats.TriggerParryWindow(0.30f);
            int hpBeforeParry = stats.CurrentHP;
            var hit = new DamageInfo(30, 1f, 1f, 2f, attackerGo);
            stats.TakeDamage(in hit);
            Assert.AreEqual(hpBeforeParry, stats.CurrentHP);
            Assert.Less(enemy.CurrentHP, initialEnemyHp);
        }

        [Test]
        public void ElementalSystem_SixElements_Effectiveness_AndThreeReactions()
        {
            Assert.AreEqual(6, Enum.GetValues(typeof(ElementType)).Length);

            Assert.Greater(ElementalSystem.GetEffectivenessMultiplier(ElementType.Fire, ElementType.Ice), 1.0f);
            Assert.Greater(ElementalSystem.GetEffectivenessMultiplier(ElementType.Lightning, ElementType.Poison), 1.0f);
            Assert.Less(ElementalSystem.GetEffectivenessMultiplier(ElementType.Fire, ElementType.Fire), 1.0f);

            var r1 = ElementalSystem.EvaluateReaction(ElementType.Fire, false, true, false, out float m1, out string l1);
            Assert.AreEqual(ElementalReactionType.ThermalShock, r1);
            Assert.Greater(m1, 1.0f);
            Assert.IsFalse(string.IsNullOrEmpty(l1));

            var r2 = ElementalSystem.EvaluateReaction(ElementType.Fire, false, false, true, out float m2, out _);
            Assert.AreEqual(ElementalReactionType.ToxicCombustion, r2);
            Assert.Greater(m2, 1.0f);

            var r3 = ElementalSystem.EvaluateReaction(ElementType.Lightning, false, true, false, out float m3, out _);
            Assert.AreEqual(ElementalReactionType.Superconduct, r3);
            Assert.Greater(m3, 1.0f);

            int baseDmg = 100;
            int amplified = DamageCalculator.ApplyElementalDamage(baseDmg, ElementType.Fire, ElementType.Ice, m1);
            Assert.Greater(amplified, baseDmg);
        }

        [Test]
        public void EnemyAndBossAI_AllyAlert_BossElements_AndTelegraphIndicator()
        {
            var playerGo = Track(new GameObject("TargetPlayer", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(PlayerStats)));
            var enemyGo = Track(new GameObject("AllyEnemy", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(EnemyAI)));
            var ally = enemyGo.GetComponent<EnemyAI>();
            ally.ApplyZoneDifficultyMultiplier(0);
            ally.AlertFromAlly(playerGo.transform);
            Assert.IsTrue(ally.HasAlertedTarget);

            Assert.AreEqual(ElementType.Fire, BossAI.ResolveBossElement("boss_inferno_lord"));
            Assert.AreEqual(ElementType.Ice, BossAI.ResolveBossElement("boss_glacial_golem"));
            Assert.AreEqual(ElementType.Dark, BossAI.ResolveBossElement("boss_skeleton_lord"));
            Assert.AreEqual(ElementType.Poison, BossAI.ResolveBossElement("boss_toxic_mushroom_king"));

            var bossGo = Track(new GameObject("BossTelegraphTest", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(BossAI)));
            var boss = bossGo.GetComponent<BossAI>();
            boss.ApplyZoneDifficultyMultiplier(0);
            boss.TriggerTelegraphForTests(BossAttackPattern.HeavyDashSlam, 1f);
            Assert.IsTrue(boss.IsTelegraphIndicatorActive);
        }

        [Test]
        public void TouchControls_ConfigurableScaleOpacityLeftHanded_AndCoopHostAuthorityValidation()
        {
            var go = Track(new GameObject("TouchControlsTest", typeof(RectTransform), typeof(CanvasGroup), typeof(TouchControls)));
            var touch = go.GetComponent<TouchControls>();
            touch.SetTouchScale(1.25f);
            touch.SetTouchOpacity(0.55f);
            touch.SetLeftHandedMode(true);

            Assert.AreEqual(1.25f, PlayerPrefs.GetFloat(TouchControls.TouchScalePrefKey), 0.01f);
            Assert.AreEqual(0.55f, PlayerPrefs.GetFloat(TouchControls.TouchOpacityPrefKey), 0.01f);
            Assert.AreEqual(1, PlayerPrefs.GetInt(TouchControls.TouchLeftHandedPrefKey));

            var enemyGo = Track(new GameObject("HostAuthEnemy", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(EnemyAI)));
            enemyGo.transform.position = new Vector3(10f, 0f, 0f);
            var enemy = enemyGo.GetComponent<EnemyAI>();
            enemy.ApplyZoneDifficultyMultiplier(0);
            int key = CoopCombatRegistry.RegisterEnemy(enemy);

            // Out-of-range melee rejected
            bool outOfRange = CoopCombatRegistry.ValidateHostAttackRequest(
                99UL, key, Vector3.zero, 20, 1f, false, 10f, out _, out _, out string reason);
            Assert.IsFalse(outOfRange);
            Assert.AreEqual("OutOfRange", reason);

            // Valid range accepted & inflated values clamped
            bool valid = CoopCombatRegistry.ValidateHostAttackRequest(
                99UL, key, new Vector3(8.5f, 0f, 0f), 9999, 50f, false, 10f, out int clampedAtk, out float clampedMult, out _);
            Assert.IsTrue(valid);
            Assert.AreEqual(500, clampedAtk);
            Assert.AreEqual(3.0f, clampedMult, 0.001f);

            // Rapid spam within cooldown rejected
            bool spam = CoopCombatRegistry.ValidateHostAttackRequest(
                99UL, key, new Vector3(8.5f, 0f, 0f), 20, 1f, false, 10.02f, out _, out _, out string spamReason);
            Assert.IsFalse(spam);
            Assert.AreEqual("Cooldown", spamReason);

            CoopCombatRegistry.UnregisterEnemy(key);
        }
    }
}
