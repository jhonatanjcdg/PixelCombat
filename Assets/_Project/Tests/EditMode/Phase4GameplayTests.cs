using System;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase4GameplayTests
    {
        private string _tempDir;
        private ItemDatabaseSO _itemDb;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempDir = Path.Combine(Path.GetTempPath(), $"PixelFrontierP4Tests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);
            _itemDb = ScriptableObject.CreateInstance<ItemDatabaseSO>();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
            if (_itemDb != null) UnityEngine.Object.DestroyImmediate(_itemDb);
        }

        private ItemDataSO CreateItem(string id, string name, ItemCategory cat, int maxStack = 99)
        {
            var item = ScriptableObject.CreateInstance<ItemDataSO>();
            item.itemId = id;
            item.displayName = name;
            item.category = cat;
            item.maxStack = maxStack;
            _itemDb.items.Add(item);
            _itemDb.RebuildLookup();
            return item;
        }

        [Test]
        public void StatusEffectHandler_NoStackingRefreshesTimer_AndDistinctEffectsCoexist()
        {
            var go = new GameObject("TestPlayer");
            var stats = go.AddComponent<PlayerStats>();
            var handler = go.AddComponent<StatusEffectHandler>();
            stats.BindStatusHandler(handler);
            handler.InitializeForTests(stats);
            stats.InitializeVitals();

            try
            {
                Assert.IsTrue(handler.ApplyEffect(StatusEffectType.Poison, 10f));
                handler.Tick(0.5f);
                Assert.AreEqual(1, handler.ActiveCount);
                Assert.Less(handler.GetRemainingDuration(StatusEffectType.Poison), 10f);

                // Reapplying same type refreshes timer instead of stacking
                Assert.IsTrue(handler.ApplyEffect(StatusEffectType.Poison, 10f));
                Assert.AreEqual(1, handler.ActiveCount);
                Assert.AreEqual(10f, handler.GetRemainingDuration(StatusEffectType.Poison), 0.01f);

                // Distinct types coexist
                Assert.IsTrue(handler.ApplyEffect(StatusEffectType.Fatigue, 10f));
                Assert.IsTrue(handler.ApplyEffect(StatusEffectType.Cold, 10f));
                Assert.IsTrue(handler.ApplyEffect(StatusEffectType.Burn, 10f));
                Assert.AreEqual(4, handler.ActiveCount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void StatusEffectHandler_AppliesPoisonBurnFatigueColdMechanics_AndCures()
        {
            var go = new GameObject("TestPlayer");
            var stats = go.AddComponent<PlayerStats>();
            var handler = go.AddComponent<StatusEffectHandler>();
            stats.BindStatusHandler(handler);
            handler.InitializeForTests(stats);
            stats.InitializeVitals();

            try
            {
                // Base Vanguard: MaxHP = 120, Defense = 5
                // Poison tick = 1 + Floor(120/15) = 9 dmg every 1.5 s
                handler.ApplyEffect(StatusEffectType.Poison, 10f);
                handler.Tick(1.5f);
                Assert.AreEqual(111, stats.CurrentHP);

                handler.CureEffect(StatusEffectType.Poison);
                Assert.IsFalse(handler.HasEffect(StatusEffectType.Poison));

                // Fatigue (v0.7.1 Debilidad) reduces ATK by 25% for 10s (Round(10 * 0.75) = 8)
                int baseAtk = stats.Attack;
                handler.ApplyEffect(StatusEffectType.Fatigue, 10f);
                Assert.AreEqual(0.75f, handler.AttackMultiplier, 0.001f);
                Assert.AreEqual(Mathf.Max(1, Mathf.RoundToInt(baseAtk * 0.75f)), stats.Attack);
                handler.CureEffect(StatusEffectType.Fatigue);
                Assert.AreEqual(baseAtk, stats.Attack);

                // Cold slows move & attack speed by 35%
                handler.ApplyEffect(StatusEffectType.Cold, 10f);
                Assert.AreEqual(0.65f, handler.MoveSpeedMultiplier, 0.001f);
                Assert.AreEqual(0.65f, handler.AttackSpeedMultiplier, 0.001f);

                // Burn deals 3% MaxHP/s (Floor(120*0.03) = 3) and reduces DEF by 15% (Round(5*0.85) = 4)
                int hpBeforeBurn = stats.CurrentHP;
                handler.ApplyEffect(StatusEffectType.Burn, 10f);
                Assert.AreEqual(4, stats.Defense);
                handler.Tick(1.0f);
                Assert.AreEqual(hpBeforeBurn - 3, stats.CurrentHP);

                // Immunity blocks Poison and cures active Poison
                handler.SetImmunityMask(StatusEffectMask.Poison);
                Assert.IsFalse(handler.ApplyEffect(StatusEffectType.Poison, 10f));
                Assert.Greater(handler.CureEffects(StatusEffectMask.Cold | StatusEffectMask.Burn), 0);
                Assert.IsFalse(handler.HasEffect(StatusEffectType.Cold));
                Assert.IsFalse(handler.HasEffect(StatusEffectType.Burn));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PetHatchery_And_PetController_IncubatePersistGainXpAndEvolveAtLevel10()
        {
            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            var hatchGo = new GameObject("TestHatchery");
            var hatchery = hatchGo.AddComponent<PetHatchery>();
            var playerGo = new GameObject("TestPlayer");
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.InitializeVitals();
            var petGo = new GameObject("TestPetCompanion");
            var petCtrl = petGo.AddComponent<PetController>();

            var petDb = ScriptableObject.CreateInstance<PetDatabaseSO>();
            var slimePet = ScriptableObject.CreateInstance<PetDataSO>();
            slimePet.petId = "pet_slime";
            slimePet.displayName = "Slime Bebé";
            slimePet.evolvedDisplayName = "Rey Slime Mascota";
            slimePet.eggItemId = "egg_slime";
            slimePet.evolveLevel = 10;
            slimePet.incubationSeconds = 30f;
            slimePet.baseAttackDamage = 6;
            slimePet.passiveType = PetPassiveType.BonusDefense;
            slimePet.passiveValue = 5f;
            petDb.pets.Add(slimePet);

            ItemDataSO eggItem = CreateItem("egg_slime", "Huevo de Slime", ItemCategory.Egg, 99);
            eggItem.petId = "pet_slime";

            try
            {
                inv.InitializeForTests(_itemDb);
                hatchery.InitializeForTests(petDb);
                inv.AddItem(eggItem, 1);

                Assert.IsTrue(hatchery.StartIncubation(eggItem, inv));
                Assert.AreEqual(0, inv.GetItemCount(eggItem));
                Assert.AreEqual(1, hatchery.IncubatingEggs.Count);

                // Tick incubation to completion
                hatchery.Tick(30.5f);
                Assert.AreEqual(0, hatchery.IncubatingEggs.Count);
                Assert.AreEqual(1, hatchery.OwnedPets.Count);
                Assert.AreEqual("pet_slime", hatchery.ActivePetId);

                // Bind PetController and verify passive DEF bonus
                petCtrl.InitializeForTests(playerGo.transform, stats, hatchery);
                Assert.AreEqual(10, stats.Defense); // 5 base + 5 pet passive

                // Level up to 10 and verify evolution
                for (int i = 0; i < 60; i++)
                {
                    hatchery.AddActivePetXp(50);
                }
                OwnedPetState state = hatchery.GetActivePetState();
                Assert.GreaterOrEqual(state.Level, 10);
                Assert.IsTrue(slimePet.IsEvolved(state.Level));
                Assert.AreEqual("Rey Slime Mascota", slimePet.GetNameForLevel(state.Level));

                // Save and reload via PlayerSaveData
                var save = PlayerSaveData.CreateDefault();
                hatchery.SaveToPlayerData(save);
                hatchery.InitializeForTests(petDb);
                Assert.AreEqual(0, hatchery.OwnedPets.Count);

                hatchery.LoadFromPlayerData(save);
                Assert.AreEqual(1, hatchery.OwnedPets.Count);
                Assert.GreaterOrEqual(hatchery.GetActivePetState().Level, 10);
                Assert.AreEqual("pet_slime", hatchery.ActivePetId);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(petDb);
                UnityEngine.Object.DestroyImmediate(slimePet);
                UnityEngine.Object.DestroyImmediate(petGo);
                UnityEngine.Object.DestroyImmediate(playerGo);
                UnityEngine.Object.DestroyImmediate(hatchGo);
                UnityEngine.Object.DestroyImmediate(invGo);
            }
        }

        [Test]
        public void QuestManager_CompletesAll5TutorialQuests_GrantsRewardsAndUnlocksSmelter()
        {
            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            var qmGo = new GameObject("TestQM");
            var qm = qmGo.AddComponent<QuestManager>();

            var gelatin = CreateItem("gelatin", "Gelatina", ItemCategory.Material);
            var survBook = CreateItem("survival_book", "Libro de Supervivencia", ItemCategory.Book, 1);
            var book1 = CreateItem("combination_book_1", "Libro de Combinación I", ItemCategory.Book, 1);
            var silverKey = CreateItem("silver_key", "Llave de Plata", ItemCategory.Key);
            var eggSlime = CreateItem("egg_slime", "Huevo de Slime", ItemCategory.Egg);
            var defRing = CreateItem("defense_ring_1", "Anillo Defensa I", ItemCategory.Ring, 1);

            QuestDataSO MakeQuest(string id, int num, QuestObjectiveType type, int target, ItemDataSO turnIn, int turnInQty, ItemDataSO[] rewards, bool smelter)
            {
                var q = ScriptableObject.CreateInstance<QuestDataSO>();
                q.questId = id;
                q.questNumber = num;
                q.title = id;
                q.objectiveType = type;
                q.targetCount = target;
                q.requiredTurnInItem = turnIn;
                q.requiredTurnInCount = turnInQty;
                q.rewardItems = rewards;
                q.rewardQuantities = new int[rewards.Length];
                for (int i = 0; i < rewards.Length; i++) q.rewardQuantities[i] = 1;
                q.unlocksSmelter = smelter;
                return q;
            }

            var q1 = MakeQuest("quest_1", 1, QuestObjectiveType.FirstShelter, 1, null, 0, new[] { survBook }, false);
            var q2 = MakeQuest("quest_2", 2, QuestObjectiveType.GelatinHunt, 10, gelatin, 10, new[] { book1 }, false);
            var q3 = MakeQuest("quest_3", 3, QuestObjectiveType.ArtOfFurnace, 1, null, 0, Array.Empty<ItemDataSO>(), true);
            var q4 = MakeQuest("quest_4", 4, QuestObjectiveType.ArenaBaptism, 1, null, 0, new[] { silverKey, eggSlime }, false);
            var q5 = MakeQuest("quest_5", 5, QuestObjectiveType.SurviveNightWithTraps, 1, null, 0, new[] { defRing }, false);

            try
            {
                inv.InitializeForTests(_itemDb);
                qm.InitializeForTests(new[] { q1, q2, q3, q4, q5 });

                // Quest 1
                Assert.AreEqual("quest_1", qm.GetCurrentQuest().questId);
                EventBus.Publish(new ResourceHarvestedEvent("Tree", "wood"));
                EventBus.Publish(new ResourceHarvestedEvent("Rock", "stone"));
                EventBus.Publish(new CombinationResultEvent(true, "Muro", 1, "OK", "wood_wall"));
                Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
                Assert.AreEqual(1, inv.GetItemCount(survBook));

                // Quest 2
                Assert.AreEqual("quest_2", qm.GetCurrentQuest().questId);
                for (int i = 0; i < 10; i++) EventBus.Publish(new EnemyKilledEvent("slime"));
                inv.AddItem(gelatin, 12);
                Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
                Assert.AreEqual(2, inv.GetItemCount(gelatin));
                Assert.AreEqual(1, inv.GetItemCount(book1));

                // Quest 3
                Assert.AreEqual("quest_3", qm.GetCurrentQuest().questId);
                EventBus.Publish(new CombinationResultEvent(true, "Pretzel", 1, "OK", "survival_pretzel", "book_1"));
                Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
                Assert.IsTrue(qm.IsQuestCompleted("quest_3"));

                // Quest 4
                Assert.AreEqual("quest_4", qm.GetCurrentQuest().questId);
                EventBus.Publish(new ArenaTimerChangedEvent(0f, true, true));
                Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
                Assert.AreEqual(1, inv.GetItemCount(silverKey));
                Assert.AreEqual(1, inv.GetItemCount(eggSlime));

                // Quest 5
                Assert.AreEqual("quest_5", qm.GetCurrentQuest().questId);
                EventBus.Publish(new TrapPlacedEvent("spike_trap"));
                EventBus.Publish(new TrapPlacedEvent("wood_wall"));
                EventBus.Publish(new SurvivalNightCompletedEvent(1));
                Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
                Assert.AreEqual(1, inv.GetItemCount(defRing));
                Assert.IsNull(qm.GetCurrentQuest());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(q1);
                UnityEngine.Object.DestroyImmediate(q2);
                UnityEngine.Object.DestroyImmediate(q3);
                UnityEngine.Object.DestroyImmediate(q4);
                UnityEngine.Object.DestroyImmediate(q5);
                UnityEngine.Object.DestroyImmediate(qmGo);
                UnityEngine.Object.DestroyImmediate(invGo);
            }
        }

        [Test]
        public void TownChestSystem_MasterChest_HasUniformEqualProbability_And_ConsumesKey()
        {
            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            var cfg = ScriptableObject.CreateInstance<TownChestLootConfigSO>();

            var masterKey = CreateItem("master_key", "Llave Maestro", ItemCategory.Key);
            var r0 = CreateItem("master_sword", "Espada Maestra", ItemCategory.Weapon, 1);
            var r1 = CreateItem("card_atk", "Carta +ATK", ItemCategory.Card);
            var r2 = CreateItem("card_def", "Carta +DEF", ItemCategory.Card);
            var r3 = CreateItem("egg_elemental", "Huevo Elemental", ItemCategory.Egg);

            cfg.masterKeyItem = masterKey;
            cfg.masterTable = new[]
            {
                new ChestLootEntry { item = r0, quantity = 1, weight = 100f }, // Even if weights differ, Master Chest is strictly uniform
                new ChestLootEntry { item = r1, quantity = 1, weight = 1f },
                new ChestLootEntry { item = r2, quantity = 1, weight = 1f },
                new ChestLootEntry { item = r3, quantity = 1, weight = 1f }
            };

            try
            {
                inv.InitializeForTests(_itemDb);
                var chestSystem = new TownChestSystem(cfg);

                // Verify uniform buckets: [0.00..0.25) -> 0, [0.25..0.50) -> 1, [0.50..0.75) -> 2, [0.75..1.00) -> 3
                Assert.AreEqual(r0, TownChestSystem.RollUniformMaster(cfg.masterTable, 0.10f).item);
                Assert.AreEqual(r1, TownChestSystem.RollUniformMaster(cfg.masterTable, 0.35f).item);
                Assert.AreEqual(r2, TownChestSystem.RollUniformMaster(cfg.masterTable, 0.60f).item);
                Assert.AreEqual(r3, TownChestSystem.RollUniformMaster(cfg.masterTable, 0.85f).item);

                // Verify key consumption and award
                Assert.IsFalse(chestSystem.TryOpenChestDeterministic(ChestTier.Master, inv, 0.35f, out _, out _, out _));
                inv.AddItem(masterKey, 1);
                Assert.IsTrue(chestSystem.TryOpenChestDeterministic(ChestTier.Master, inv, 0.35f, out ItemDataSO won, out int qty, out _));
                Assert.AreEqual(r1, won);
                Assert.AreEqual(1, qty);
                Assert.AreEqual(0, inv.GetItemCount(masterKey));
                Assert.AreEqual(1, inv.GetItemCount(r1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cfg);
                UnityEngine.Object.DestroyImmediate(invGo);
            }
        }

        [Test]
        public void EquipmentManager_UpgradeCards_SocketIntoWeaponAndArmor_And_SurvivalNightBossDay6()
        {
            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            var eqGo = new GameObject("TestEq");
            var eq = eqGo.AddComponent<EquipmentManager>();
            var pGo = new GameObject("TestPlayer");
            var stats = pGo.AddComponent<PlayerStats>();
            var status = pGo.AddComponent<StatusEffectHandler>();
            stats.BindStatusHandler(status);
            status.InitializeForTests(stats);
            stats.InitializeVitals();

            var sword = CreateItem("wooden_sword", "Espada Madera", ItemCategory.Weapon, 1);
            sword.bonusATK = 3;
            var armor = CreateItem("leather_armor", "Armadura Cuero", ItemCategory.Armor, 1);
            armor.bonusDEF = 4;
            var cardAtk = CreateItem("card_atk", "Carta +ATK", ItemCategory.Card);
            cardAtk.cardBonusATK = 4;
            var cardPoison = CreateItem("card_poison_immune", "Carta Inmunidad Veneno", ItemCategory.Card);
            cardPoison.grantsImmunityMask = StatusEffectMask.Poison;

            var swmGo = new GameObject("TestSWM");
            var swm = swmGo.AddComponent<SurvivalWaveManager>();

            try
            {
                inv.InitializeForTests(_itemDb);
                eq.BindPlayer(stats, null);

                inv.AddItem(sword, 1);
                inv.AddItem(armor, 1);
                inv.AddItem(cardAtk, 1);
                inv.AddItem(cardPoison, 1);

                Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0));
                Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 1));
                Assert.AreEqual(13, stats.Attack); // 10 + 3

                // Socket ATK card into Weapon (slot 0 in backpack now after equipping 0,1)
                Assert.IsTrue(eq.TrySocketCardAuto(inv, 2, out EquipmentSlot s1));
                Assert.AreEqual(EquipmentSlot.Weapon, s1);
                Assert.AreEqual(17, stats.Attack); // 10 + 3 + 4

                // Socket Poison Immunity card into Armor
                Assert.IsTrue(eq.TrySocketCardAuto(inv, 3, out EquipmentSlot s2));
                Assert.AreEqual(EquipmentSlot.Armor, s2);
                Assert.IsTrue(status.IsImmuneTo(StatusEffectType.Poison));

                // Save and reload cards cleanly
                var save = PlayerSaveData.CreateDefault();
                eq.SaveToPlayerData(save);
                eq.ClearAllEquipment();
                Assert.IsFalse(status.IsImmuneTo(StatusEffectType.Poison));
                eq.LoadFromPlayerData(save, _itemDb);
                Assert.AreEqual(17, stats.Attack);
                Assert.IsTrue(status.IsImmuneTo(StatusEffectType.Poison));

                // Verify Survival Boss interval (every 6 days)
                Assert.IsFalse(swm.ShouldSpawnNightBoss(1));
                Assert.IsFalse(swm.ShouldSpawnNightBoss(5));
                Assert.IsTrue(swm.ShouldSpawnNightBoss(6));
                Assert.IsTrue(swm.ShouldSpawnNightBoss(12));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(swmGo);
                UnityEngine.Object.DestroyImmediate(pGo);
                UnityEngine.Object.DestroyImmediate(eqGo);
                UnityEngine.Object.DestroyImmediate(invGo);
            }
        }
    }
}
