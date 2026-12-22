using System;
using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using PixelFrontier.UI;
using PixelFrontier.World;
using UnityEditor;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase8LivingWorldTests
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
        public void TownProgression_All10Buildings_UpgradeScaleVisualsAndBonuses()
        {
            Assert.AreEqual(10, TownProgressionSystem.AllDefinitions.Count);

            var sysGo = Track(new GameObject("TownSys", typeof(TownProgressionSystem)));
            var sys = sysGo.GetComponent<TownProgressionSystem>();
            sys.InitializeDefaults();

            var visGo = Track(new GameObject("BlacksmithVis", typeof(SpriteRenderer), typeof(TownBuildingVisual)));
            var ornament = Track(new GameObject("Tier2Ornament"));
            ornament.SetActive(false);
            var vis = visGo.GetComponent<TownBuildingVisual>();
            vis.ConfigureForTests(TownBuildingType.Blacksmith, visGo.GetComponent<SpriteRenderer>(), new[] { ornament });

            var save = PlayerSaveData.CreateDefault();
            save.gold = 5000;

            Assert.IsTrue(sys.TryUpgradeBuilding(TownBuildingType.Blacksmith, save, null, out _));
            Assert.AreEqual(2, sys.GetLevel(TownBuildingType.Blacksmith));
            Assert.AreEqual(2, vis.AppliedLevel);
            Assert.IsTrue(ornament.activeSelf);

            Assert.IsTrue(sys.TryUpgradeBuilding(TownBuildingType.MedicinalGarden, save, null, out _));
            Assert.Greater(sys.GetBuildingBonus(TownBuildingType.MedicinalGarden), 2f);
        }

        [Test]
        public void TownNpcs_All8Npcs_RespondContextuallyToPlayerProgression()
        {
            Assert.AreEqual(8, TownNpcCatalog.AllNpcs.Count);
            var early = PlayerSaveData.CreateDefault();
            var late = PlayerSaveData.CreateDefault();
            late.secondaryWeaponUnlocked = true;

            foreach (var npc in TownNpcCatalog.AllNpcs)
            {
                string dEarly = TownNpcCatalog.ResolveContextualDialogue(npc.NpcId, early);
                string dLate = TownNpcCatalog.ResolveContextualDialogue(npc.NpcId, late);
                Assert.IsNotEmpty(dEarly);
                Assert.IsNotEmpty(dLate);
                Assert.AreNotEqual(dEarly, dLate);
            }
        }

        [Test]
        public void Quests_5TutorialsPreserved_And30ExtendedScriptableObjectsValidAndClaimable()
        {
            string[] tutorialGuids = AssetDatabase.FindAssets("t:QuestDataSO", new[] { "Assets/_Project/Data/Quests" });
            int tutorials = 0;
            int extended = 0;
            var extendedList = new List<QuestDataSO>();
            var uniqueIds = new HashSet<string>();
            var categories = new HashSet<QuestCategory>();

            foreach (string g in tutorialGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var q = AssetDatabase.LoadAssetAtPath<QuestDataSO>(path);
                Assert.IsNotNull(q);
                Assert.IsTrue(uniqueIds.Add(q.questId), $"Duplicate questId {q.questId}");
                if (path.Contains("/Extended/"))
                {
                    extended++;
                    extendedList.Add(q);
                    categories.Add(q.category);
                    Assert.IsTrue(ExtendedQuestTracker.ValidateQuestAsset(q, out string err), err);
                }
                else
                {
                    tutorials++;
                }
            }

            Assert.AreEqual(5, tutorials, "5 tutorial quests must be preserved");
            Assert.AreEqual(30, extended, "Expected 30 extended QuestDataSO assets");
            Assert.GreaterOrEqual(categories.Count, 7, "All 7 extended categories must be covered");

            var trackerGo = Track(new GameObject("ExtQuestTracker", typeof(ExtendedQuestTracker)));
            var tracker = trackerGo.GetComponent<ExtendedQuestTracker>();
            tracker.InitializeForTests(extendedList);

            var save = PlayerSaveData.CreateDefault();
            int goldBefore = save.gold;
            QuestDataSO gatherWood = extendedList.Find(q => q.questId == "quest_gather_01");
            Assert.IsNotNull(gatherWood);

            tracker.RecordProgress(QuestObjectiveType.GatherResource, "wood", 15);
            Assert.IsTrue(tracker.CanClaim(gatherWood));
            Assert.IsTrue(tracker.TryClaimReward(gatherWood, save));
            Assert.AreEqual(goldBefore + gatherWood.rewardGold, save.gold);
            Assert.IsFalse(tracker.TryClaimReward(gatherWood, save)); // No double claim
        }

        [Test]
        public void Pets_5Roles_Affinity_Feeding_ActiveSkill_AndComparisonWork()
        {
            Assert.AreEqual(5, Enum.GetValues(typeof(PetRole)).Length);

            var p1 = Track(ScriptableObject.CreateInstance<PetDataSO>());
            p1.petId = "wolf"; p1.displayName = "Lobo"; p1.role = PetRole.Attack;
            p1.activeSkill = PetActiveSkillType.PowerStrike; p1.activeSkillNameEs = "Colmillo Feroz";
            p1.baseAttackDamage = 10; p1.passiveValue = 5f; p1.eggItemId = "egg_wolf";

            var p2 = Track(ScriptableObject.CreateInstance<PetDataSO>());
            p2.petId = "sprite"; p2.displayName = "Hada"; p2.role = PetRole.Healing;
            p2.activeSkill = PetActiveSkillType.HealingPulse; p2.activeSkillNameEs = "Pulso Vital";
            p2.baseAttackDamage = 4; p2.passiveValue = 8f; p2.eggItemId = "egg_sprite";

            var db = Track(ScriptableObject.CreateInstance<PetDatabaseSO>());
            db.pets.AddRange(new[] { p1, p2 });

            var hatchGo = Track(new GameObject("HatchP8", typeof(PetHatchery)));
            var hatch = hatchGo.GetComponent<PetHatchery>();
            hatch.InitializeForTests(db);

            var save = PlayerSaveData.CreateDefault();
            save.ownedPets.Add(new PetSaveData { petId = "wolf", level = 2, xp = 0, affinity = 40 });
            save.ownedPets.Add(new PetSaveData { petId = "sprite", level = 2, xp = 0, affinity = 80 });
            save.activePetId = "sprite";
            hatch.LoadFromPlayerData(save);

            Assert.IsTrue(hatch.FeedPet("sprite", 30, 20));
            Assert.AreEqual(100, hatch.GetOwnedPet("sprite").Affinity);
            Assert.AreEqual(1.25f, PetDataSO.GetAffinityMultiplier(100), 0.001f);

            string cmp = PetHatchery.ComparePets(p1, 2, 40, p2, 2, 100);
            StringAssert.Contains("Ataque", cmp);
            StringAssert.Contains("Curación", cmp);

            var pStatsGo = Track(new GameObject("PlayerP8", typeof(PlayerStats)));
            var pStats = pStatsGo.GetComponent<PlayerStats>();
            var pDmg = new PixelFrontier.Combat.DamageInfo(20, 1f, 0f, 0f, null);
            pStats.TakeDamage(in pDmg);
            int hpDamaged = pStats.CurrentHP;

            var ctrlGo = Track(new GameObject("PetCtrlP8", typeof(SpriteRenderer), typeof(PetController)));
            var ctrl = ctrlGo.GetComponent<PetController>();
            ctrl.InitializeForTests(pStatsGo.transform, pStats, hatch);
            Assert.IsTrue(ctrl.TryCastActiveSkill(pStats));
            Assert.Greater(pStats.CurrentHP, hpDamaged);
        }

        [Test]
        public void Farming_AndFishing_PlantWaterHarvestAndMinigameCatchWork()
        {
            var farmGo = Track(new GameObject("FarmP8", typeof(FarmingSystem)));
            var farm = farmGo.GetComponent<FarmingSystem>();
            Assert.AreEqual(6, FarmingSystem.AllCrops.Count);

            Assert.IsTrue(farm.PlantCrop(0, CropType.HealingHerb));
            float baseRem = farm.GetPlot(0).RemainingSeconds;
            Assert.IsTrue(farm.WaterPlot(0));
            Assert.Less(farm.GetPlot(0).RemainingSeconds, baseRem);

            farm.Tick(100f);
            Assert.IsTrue(farm.IsPlotReady(0));
            Assert.IsTrue(farm.HarvestPlot(0, null, null, out string yieldId, out int qty));
            Assert.AreEqual("healing_herb", yieldId);
            Assert.Greater(qty, 0);

            var fishGo = Track(new GameObject("FishP8", typeof(FishingSystem)));
            var fish = fishGo.GetComponent<FishingSystem>();
            Assert.AreEqual(6, FishingSystem.AllFish.Count);
            Assert.AreEqual(3, FishingSystem.AllFishRecipes.Count);

            fish.StartCast(BiomeIdentityType.Grasslands, 1234);
            fish.SetCursorForTests((fish.SweetSpotMin + fish.SweetSpotMax) * 0.5f);
            Assert.IsTrue(fish.AttemptCatch(out FishDefinition caught));
            Assert.IsNotEmpty(caught.DisplayName);
        }

        [Test]
        public void CodexAchievementsTrophies_AndSharedPersistenceAcrossCharacterSlots()
        {
            var codexGo = Track(new GameObject("CodexP8", typeof(CodexAchievementSystem)));
            var codex = codexGo.GetComponent<CodexAchievementSystem>();

            var save = PlayerSaveData.CreateDefault();
            save.EnsureCharacterSlotsInitialized(true);
            codex.LoadFromPlayerData(save);

            codex.RecordEnemyKill("slime", isBoss: true);
            codex.RecordFishCaught("fish_sardine");
            Assert.IsTrue(codex.IsAchievementUnlocked("ach_boss_1"));
            Assert.IsTrue(codex.IsAchievementUnlocked("ach_fish_1"));

            int goldBefore = save.gold;
            Assert.IsTrue(codex.TryClaimAchievement("ach_boss_1", save));
            Assert.Greater(save.gold, goldBefore);
            Assert.IsFalse(codex.TryClaimAchievement("ach_boss_1", save));

            var ped1 = Track(new GameObject("Ped1"));
            var ped2 = Track(new GameObject("Ped2"));
            var ped3 = Track(new GameObject("Ped3"));
            var trophyGo = Track(new GameObject("TrophyHall", typeof(TownTrophyDisplay)));
            var trophy = trophyGo.GetComponent<TownTrophyDisplay>();
            trophy.ConfigureForTests(new[] { ped1, ped2, ped3 });
            Assert.GreaterOrEqual(trophy.RefreshTrophies(save.codex), 2);
            Assert.IsTrue(ped1.activeSelf);

            // Account-wide shared progression survives character slot switch + JSON round-trip
            var townGo = Track(new GameObject("TownShare", typeof(TownProgressionSystem)));
            var town = townGo.GetComponent<TownProgressionSystem>();
            save.gold = 5000;
            town.TryUpgradeBuilding(TownBuildingType.Blacksmith, save, null, out _);

            string json = JsonUtility.ToJson(save);
            PlayerSaveData reloaded = JsonUtility.FromJson<PlayerSaveData>(json);
            reloaded.EnsureCharacterSlotsInitialized();
            reloaded.SwitchActiveCharacterSlot(1);

            town.LoadFromPlayerData(reloaded);
            Assert.AreEqual(2, town.GetLevel(TownBuildingType.Blacksmith));
            Assert.IsTrue(reloaded.codex.defeatedBossIds.Contains("slime"));
        }

        [Test]
        public void TownUpgrade_UnlocksAchievement_AndFarmingPreservesCropWhenBackpackFull()
        {
            var codexGo = Track(new GameObject("CodexAch3", typeof(CodexAchievementSystem)));
            var codex = codexGo.GetComponent<CodexAchievementSystem>();
            var save = PlayerSaveData.CreateDefault();
            codex.LoadFromPlayerData(save);

            var townGo = Track(new GameObject("TownAch3", typeof(TownProgressionSystem)));
            var town = townGo.GetComponent<TownProgressionSystem>();
            save.gold = 10000;

            Assert.IsTrue(town.TryUpgradeBuilding(TownBuildingType.Blacksmith, save, null, out _));
            Assert.IsTrue(town.TryUpgradeBuilding(TownBuildingType.Alchemist, save, null, out _));
            Assert.IsFalse(codex.IsAchievementUnlocked("ach_town_3"));
            Assert.IsTrue(town.TryUpgradeBuilding(TownBuildingType.Warehouse, save, null, out _));
            Assert.IsTrue(codex.IsAchievementUnlocked("ach_town_3"));

            // Full backpack must NOT destroy ready crops in EditMode
            var herb = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            herb.itemId = "healing_herb";
            herb.displayName = "Hierba Curativa";
            herb.maxStack = 1;

            var filler = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            filler.itemId = "stone_filler";
            filler.displayName = "Piedra";
            filler.maxStack = 1;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { herb, filler });
            db.RebuildLookup();

            var invGo = Track(new GameObject("FullInvFarm", typeof(InventoryManager)));
            invGo.SetActive(false);
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);
            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                inv.AddItem(filler, 1);
            }

            var farmGo = Track(new GameObject("FarmCap", typeof(FarmingSystem)));
            var farm = farmGo.GetComponent<FarmingSystem>();
            Assert.IsTrue(farm.PlantCrop(0, CropType.HealingHerb));
            farm.Tick(100f);
            Assert.IsTrue(farm.IsPlotReady(0));

            Assert.IsFalse(farm.HarvestPlot(0, inv, db, out _, out _));
            Assert.IsTrue(farm.IsPlotReady(0), "Plot must remain ready when backpack is full.");
        }

        [Test]
        public void Quests_GemsReward_OrderIndependentSurvivalTraps_AndExtendedQuestTransactions()
        {
            var turnIn = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            turnIn.itemId = "gelatin"; turnIn.displayName = "Gelatina"; turnIn.maxStack = 99;
            var reward = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            reward.itemId = "reward_sword"; reward.displayName = "Espada"; reward.maxStack = 1;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { turnIn, reward });
            db.RebuildLookup();

            var invGo = Track(new GameObject("QuestInvP8", typeof(InventoryManager)));
            invGo.SetActive(false);
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // QuestManager: SurviveNightWithTraps works even when night is survived BEFORE placing 2 traps in Survival
            var q5 = Track(ScriptableObject.CreateInstance<QuestDataSO>());
            q5.questId = "q5_order_test";
            q5.title = "Supervivencia";
            q5.objectiveType = QuestObjectiveType.SurviveNightWithTraps;
            q5.targetCount = 1;
            q5.rewardGems = 5;

            var qmGo = Track(new GameObject("QuestMgrP8", typeof(QuestManager)));
            qmGo.SetActive(false);
            var qm = qmGo.GetComponent<QuestManager>();
            qm.InitializeForTests(new[] { q5 });

            // Traps placed in Exploration must NOT count
            EventBus.Publish(new TrapPlacedEvent("wood_wall", GameModeType.Exploration));
            EventBus.Publish(new TrapPlacedEvent("spike_trap", GameModeType.Exploration));
            Assert.AreEqual(0, qm.GetProgress(q5.questId).stepB);

            // Survive night FIRST, then place 2 traps in Survival
            EventBus.Publish(new SurvivalNightCompletedEvent(1));
            Assert.AreEqual(1, qm.GetProgress(q5.questId).stepA);
            Assert.IsFalse(qm.AreObjectivesReady(q5, inv));

            EventBus.Publish(new TrapPlacedEvent("wood_wall", GameModeType.Survival));
            EventBus.Publish(new TrapPlacedEvent("spike_trap", GameModeType.Survival));
            Assert.IsTrue(qm.AreObjectivesReady(q5, inv));

            // ExtendedQuestTracker: UpgradeBuilding, ExploreBiome, FeedOrLevelPet, CoopSessionActivity + TurnIn + RewardItems + Save/Load
            var qExt = Track(ScriptableObject.CreateInstance<QuestDataSO>());
            qExt.questId = "q_ext_tx";
            qExt.title = "Contrato";
            qExt.objectiveType = QuestObjectiveType.ExploreBiome;
            qExt.targetId = "world_darklands_exp";
            qExt.targetCount = 1;
            qExt.requiredTurnInItem = turnIn;
            qExt.requiredTurnInCount = 3;
            qExt.rewardItems = new[] { reward };
            qExt.rewardQuantities = new[] { 1 };
            qExt.rewardGold = 100;
            qExt.rewardGems = 2;

            var trackerGo = Track(new GameObject("ExtTxP8", typeof(ExtendedQuestTracker)));
            var tracker = trackerGo.GetComponent<ExtendedQuestTracker>();
            tracker.InitializeForTests(new[] { qExt });

            tracker.RecordProgress(QuestObjectiveType.ExploreBiome, "world_darklands_exp", 1);
            Assert.IsFalse(tracker.CanClaim(qExt, inv), "Missing requiredTurnInItem");

            inv.AddItem(turnIn, 3);
            Assert.IsTrue(tracker.CanClaim(qExt, inv));

            var save = PlayerSaveData.CreateDefault();
            Assert.IsTrue(tracker.TryClaimReward(qExt, save, inv));
            Assert.AreEqual(0, inv.GetItemCount("gelatin"));
            Assert.AreEqual(1, inv.GetItemCount("reward_sword"));
            Assert.AreEqual(100, save.gold);
            Assert.AreEqual(2, save.gems);

            // Round-trip persistence
            string json = JsonUtility.ToJson(save);
            PlayerSaveData loaded = JsonUtility.FromJson<PlayerSaveData>(json);
            tracker.LoadFromPlayerData(loaded);
            Assert.IsTrue(tracker.GetProgress("q_ext_tx").claimed);
        }
    }
}
