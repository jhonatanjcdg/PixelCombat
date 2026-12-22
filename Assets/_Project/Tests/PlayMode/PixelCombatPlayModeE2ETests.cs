using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using PixelFrontier.UI;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PixelFrontier.Tests.PlayMode
{
    public sealed class PixelCombatPlayModeE2ETests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly (string key, bool isInt)[] PrefKeysToSnapshot =
        {
            (TouchControls.TouchLeftHandedPrefKey, true),
            (UIAccessibilitySettings.UiScalePrefKey, false),
            (UIAccessibilitySettings.TextScalePrefKey, false),
            (TouchControls.TouchScalePrefKey, false),
            (TouchControls.TouchOpacityPrefKey, false),
            (TouchControls.TouchOffsetYPrefKey, false),
            (UIAccessibilitySettings.MinimapVisiblePrefKey, true),
            (UIAccessibilitySettings.HapticsEnabledPrefKey, true),
            (UIAccessibilitySettings.ScreenShakeEnabledPrefKey, true),
            (UIAccessibilitySettings.ColorblindSymbolsPrefKey, true),
            (PlayerCombat.DefaultAutoAttackPrefKey, true)
        };

        private string _tempSaveDir;
        private readonly List<string> _capturedErrors = new();
        private readonly List<string> _capturedWarnings = new();
        private readonly Dictionary<string, (bool exists, bool isInt, int intVal, float floatVal)> _savedPrefs = new();

        [SetUp]
        public void SetUp()
        {
            SnapshotPlayerPrefs();

            _tempSaveDir = Path.Combine(Path.GetTempPath(), $"PixelCombat_PlayMode_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempSaveDir);
            SaveSystem.TestBaseDirectoryOverride = _tempSaveDir;

            Time.timeScale = 1f;
            CoopRuntimeBridge.ClearSession();
            WorldSelectionState.SelectedWorld = null;
            WorldSelectionState.ActiveExpeditionSeed = 0;
            WorldSelectionState.SessionGoldEarned = 0;
            UIPlatformHints.SetTouchOverrideForTests(null);

            _capturedErrors.Clear();
            _capturedWarnings.Clear();
            Application.logMessageReceived -= HandleLogMessage;
            Application.logMessageReceived += HandleLogMessage;
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            Application.logMessageReceived -= HandleLogMessage;

            Time.timeScale = 1f;
            CoopRuntimeBridge.ClearSession();
            WorldSelectionState.SelectedWorld = null;
            WorldSelectionState.ActiveExpeditionSeed = 0;
            WorldSelectionState.SessionGoldEarned = 0;
            UIPlatformHints.SetTouchOverrideForTests(null);

            SceneLoader.PerformPreLoadCleanup();
            PlayerProjectile.DespawnAllActive();

            DestroyPixelFrontierDontDestroyOnLoadObjects();
            yield return null;

            EventBus.ClearAll();
            EntityRegistry.ClearAll();
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= HandleLogMessage;
            RestorePlayerPrefs();

            SaveSystem.TestBaseDirectoryOverride = null;

            if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
            {
                Directory.Delete(_tempSaveDir, recursive: true);
                Assert.IsFalse(Directory.Exists(_tempSaveDir), $"Temporary save directory was not cleaned up: {_tempSaveDir}");
            }
        }

        // -------------------------------------------------------------------------
        // 1. Boot -> MainMenu -> Create Slot 0 -> TownHub -> 0 DeadActiveButtons & 0 Errors/Warnings
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_BootToTown_ZeroErrorsAndAllActiveButtonsWired()
        {
            yield return BootToMainMenuAndEnterTown("QaHeroSlot0", "Vanguard");

            Assert.AreEqual("02_TownHub", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameManager.Instance);
            Assert.AreEqual(_tempSaveDir, GameManager.Instance.SaveSystem.SaveDirectory);
            Assert.AreEqual(0, GameManager.Instance.CurrentSaveData.activeCharacterSlot);
            CharacterSlotData slot0 = GameManager.Instance.CurrentSaveData.GetCharacterSlot(0);
            Assert.IsNotNull(slot0);
            Assert.IsTrue(slot0.isCreated, "Hero in Slot 0 should be created.");
            Assert.IsTrue(File.Exists(GameManager.Instance.SaveSystem.GetPrimaryPath()),
                "Isolated save file should exist in temporary directory.");

            Button[] activeButtons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude);
            Assert.Greater(activeButtons.Length, 0, "02_TownHub must have active UI buttons.");

            var deadButtons = new List<string>();
            for (int i = 0; i < activeButtons.Length; i++)
            {
                Button btn = activeButtons[i];
                if (btn == null || !btn.gameObject.activeInHierarchy) continue;
                if (CountWiredListeners(btn) == 0)
                {
                    deadButtons.Add(GetHierarchyPath(btn.transform));
                }
            }

            Assert.AreEqual(0, deadButtons.Count,
                $"DeadActiveButtons must be 0, found {deadButtons.Count}: {string.Join(", ", deadButtons)}");

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // 2. Town Economy, Combination Crafting, Smelting Pending + Upgrade, Storage
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_TownEconomyCraftingAndSmelting_NoDuplicationOrLoss()
        {
            yield return BootToMainMenuAndEnterTown("QaEconomyHero", "Vanguard");

            GameManager gm = GameManager.Instance;
            InventoryManager inv = InventoryManager.Instance;
            SmeltingSystem smelter = SmeltingSystem.Instance;
            PlayerSaveData save = gm.CurrentSaveData;
            Assert.IsNotNull(inv);
            Assert.IsNotNull(smelter);
            Assert.IsNotNull(smelter.RecipeDatabase);
            Assert.IsNotNull(inv.ItemDatabase);

            // A. ShopUI / EconomySystem buy & sell
            ShopUI shopUi = UnityEngine.Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(shopUi, "ShopUI must exist in 02_TownHub.");
            MerchantCatalogSO catalog = GetPrivateField<MerchantCatalogSO>(shopUi, "defaultCatalog");
            Assert.IsNotNull(catalog, "ShopUI.defaultCatalog must be assigned.");

            int offerIndex = -1;
            ShopOfferEntry chosenOffer = default;
            for (int i = 0; i < catalog.offers.Count; i++)
            {
                ShopOfferEntry o = catalog.offers[i];
                if (o.item != null && o.price > 0 && o.item.sellPrice > 0)
                {
                    offerIndex = i;
                    chosenOffer = o;
                    break;
                }
            }
            Assert.GreaterOrEqual(offerIndex, 0, "Expected at least one sellable offer in Catalog_GeneralGold.");

            inv.ClearAllContainers();
            save.gold = 500;
            shopUi.OpenWithCatalog(catalog);

            int itemBeforeBuy = inv.GetItemCount(chosenOffer.item);
            Assert.IsTrue(shopUi.BuyOfferQuantity(offerIndex, 1), "ShopUI.BuyOfferQuantity should succeed.");
            int expectedGoldAfterBuy = 500 - chosenOffer.price;
            int expectedQtyBought = Mathf.Max(1, chosenOffer.quantity);
            Assert.AreEqual(expectedGoldAfterBuy, save.gold);
            Assert.AreEqual(itemBeforeBuy + expectedQtyBought, inv.GetItemCount(chosenOffer.item));

            int boughtSlot = FindBackpackSlotWithItem(inv, chosenOffer.item.itemId);
            Assert.GreaterOrEqual(boughtSlot, 0);
            Assert.IsTrue(shopUi.SellSlotQuantity(boughtSlot, 1), "ShopUI.SellSlotQuantity should succeed.");
            int unitBuyPrice = Mathf.Max(1, chosenOffer.price / expectedQtyBought);
            int expectedSellPayout = EconomySystem.ComputeSafeSellPrice(chosenOffer.item, unitBuyPrice);
            Assert.Greater(expectedSellPayout, 0);
            Assert.AreEqual(expectedGoldAfterBuy + expectedSellPayout, save.gold);
            Assert.AreEqual(itemBeforeBuy + expectedQtyBought - 1, inv.GetItemCount(chosenOffer.item));
            Assert.Less(save.gold, 500, "Anti-arbitrage: buying and selling cannot yield profit.");
            shopUi.gameObject.SetActive(false);

            // B. CombinationSystem craft recipe (wood_wall: wood + stone -> wood_wall)
            inv.ClearAllContainers();
            var combo = new CombinationSystem(smelter.RecipeDatabase);
            CombinationRecipeSO wallRecipe = FindCombinationRecipe(smelter.RecipeDatabase, "wood_wall");
            Assert.IsNotNull(wallRecipe, "wood_wall recipe must exist in RecipeDatabase.");
            foreach (ItemDataSO ing in wallRecipe.ingredients)
            {
                if (ing != null) inv.AddItem(ing, 2);
            }
            int woodBeforeCraft = inv.GetItemCount("wood");
            int stoneBeforeCraft = inv.GetItemCount("stone");
            CombinationAttemptResult craftRes = combo.TryDirectCraft(inv, wallRecipe);
            Assert.IsTrue(craftRes.Executed && craftRes.Success, $"Direct craft failed: {craftRes.Message}");
            Assert.AreEqual(Mathf.Max(1, wallRecipe.resultQuantity), inv.GetItemCount(wallRecipe.resultItem));
            Assert.AreEqual(woodBeforeCraft - 1, inv.GetItemCount("wood"));
            Assert.AreEqual(stoneBeforeCraft - 1, inv.GetItemCount("stone"));
            Assert.IsTrue(save.discoveredRecipeIds.Contains(wallRecipe.recipeId));

            // C. SmeltingSystem multiple pending rewards + furnace upgrade without duplication
            SmeltingRecipeSO copperRecipe = smelter.RecipeDatabase.GetSmeltingRecipeById("smelt_copper");
            Assert.IsNotNull(copperRecipe, "smelt_copper recipe must exist.");
            ItemDataSO stoneItem = inv.ItemDatabase.GetItemById("stone");
            ItemDataSO fillerAxe = inv.ItemDatabase.GetItemById("wooden_axe");
            Assert.IsNotNull(stoneItem);
            Assert.IsNotNull(fillerAxe);

            inv.ClearAllContainers();
            // Fill all 25 slots so copper_ingot cannot fit when smelting completes
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, copperRecipe.oreItem, 11);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, copperRecipe.coalItem, 3);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 2, stoneItem, 11);
            for (int i = 3; i < InventoryManager.BackpackSize; i++)
            {
                inv.SetSlotDirect(InventoryContainerType.Backpack, i, fillerAxe, 1);
            }

            Assert.IsTrue(smelter.StartSmelt(copperRecipe, inv));
            Assert.IsTrue(smelter.StartSmelt(copperRecipe, inv));
            Assert.AreEqual(2, smelter.Queue.Count);

            smelter.Tick(copperRecipe.smeltDurationSeconds + 1f, inv, () => 0.99f);
            smelter.Tick(copperRecipe.smeltDurationSeconds + 1f, inv, () => 0.99f);

            Assert.AreEqual(0, smelter.Queue.Count);
            Assert.AreEqual(2, smelter.PendingRewards.Count, "Both completed ingots should be held as pending rewards.");
            Assert.AreEqual(0, inv.GetItemCount(copperRecipe.resultItem));

            save.gold = 300;
            Assert.IsTrue(smelter.TryUpgradeSmelter(save, inv, out string upgMsg), upgMsg);
            Assert.AreEqual(2, smelter.SmelterLevel);
            Assert.AreEqual(180, save.gold);
            Assert.AreEqual(1, inv.GetItemCount("stone"));
            Assert.AreEqual(2, smelter.PendingRewards.Count, "Furnace upgrade must not duplicate or lose pending rewards.");
            Assert.AreEqual(2, save.pendingSmeltRewards.Count);

            // Free 1 slot -> SmeltingSystem.HandleInventoryChanged auto-claims both pending ingots synchronously
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, null, 0);
            int extraClaimed = smelter.TryClaimPendingRewards(inv);
            Assert.AreEqual(0, extraClaimed, "Auto-claim on InventoryChanged should have already claimed without re-entry.");
            Assert.AreEqual(2, inv.GetItemCount(copperRecipe.resultItem), "Must receive exactly 2 ingots.");
            Assert.AreEqual(0, smelter.PendingRewards.Count);
            Assert.AreEqual(0, save.pendingSmeltRewards.Count);

            // D. Storage Vault (Baúl) deposit and withdraw
            inv.ClearAllContainers();
            ItemDataSO woodItem = inv.ItemDatabase.GetItemById("wood");
            Assert.IsNotNull(woodItem);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 5, woodItem, 15);

            StorageUI storageUi = UnityEngine.Object.FindAnyObjectByType<StorageUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(storageUi, "StorageUI must exist in 02_TownHub.");
            storageUi.gameObject.SetActive(true);
            storageUi.SelectStorageTab(0);

            Assert.IsTrue(inv.TransferToStorage(InventoryContainerType.Backpack, 5, 0));
            Assert.AreEqual(0, inv.GetItemCount(woodItem));
            InventorySlot stored = inv.GetSlot(InventoryContainerType.StorageVault, 0);
            Assert.IsFalse(stored.IsEmpty);
            Assert.AreEqual("wood", stored.item.itemId);
            Assert.AreEqual(15, stored.quantity);

            Assert.IsTrue(inv.TransferFromStorage(0));
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.StorageVault, 0).IsEmpty);
            Assert.AreEqual(15, inv.GetItemCount(woodItem));
            storageUi.gameObject.SetActive(false);

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // 3. Exploration Combat (Elemental Projectile), Pets Aggro Target, ResourceNode
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_ExplorationCombatPetsAndEntityRegistry()
        {
            yield return BootToMainMenuAndEnterTown("QaExploreHero", "Vanguard");

            WorldConfigSO grasslandsExp = FindWorldConfig("world_grasslands_exp", GameModeType.Exploration);
            Assert.IsNotNull(grasslandsExp, "world_grasslands_exp must be configured in PortalSelectorUI.");

            WorldSelectionState.SelectedWorld = grasslandsExp;
            WorldSelectionState.ActiveExpeditionSeed = grasslandsExp.defaultSeed;

            // Unlock & activate pet_slime before entering exploration
            InventoryManager inv = InventoryManager.Instance;
            ItemDataSO slimeEgg = inv.ItemDatabase.GetItemById("egg_slime");
            Assert.IsNotNull(slimeEgg, "egg_slime must exist in ItemDatabase.");
            inv.AddItem(slimeEgg, 1);
            Assert.IsTrue(PetHatchery.Instance.StartIncubation(slimeEgg, inv));
            PetHatchery.Instance.DebugFinishAllIncubationsNow();
            Assert.AreEqual("pet_slime", PetHatchery.Instance.ActivePetId);

            SceneLoader.Instance.LoadScene("03_Exploration", useFade: false);
            yield return WaitUntilOrTimeout(
                () => SceneManager.GetActiveScene().name == "03_Exploration" &&
                      (SceneLoader.Instance == null || !SceneLoader.Instance.IsTransitioning),
                10f, "Timed out waiting for 03_Exploration to load.");
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();

            Assert.Greater(EntityRegistry.Enemies.Count, 0, "EntityRegistry.Enemies.Count must be > 0 in 03_Exploration.");
            Assert.Greater(EntityRegistry.ResourceNodes.Count, 0, "EntityRegistry.ResourceNodes.Count must be > 0.");

            PlayerStats playerStats = EntityRegistry.GetPlayerStats();
            Assert.IsNotNull(playerStats);
            PlayerCombat combat = playerStats.GetComponent<PlayerCombat>();
            PlayerController controller = playerStats.GetComponent<PlayerController>();
            Assert.IsNotNull(combat);
            Assert.IsNotNull(controller);

            // A. Elemental attack with projectile (staff_fire -> Fireball + Burn)
            ItemDataSO fireStaff = inv.ItemDatabase.GetItemById("staff_fire");
            Assert.IsNotNull(fireStaff, "staff_fire must exist in ItemDatabase.");
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, fireStaff, 1);
            inv.SelectHotbarSlot(0);
            playerStats.RestoreMana(playerStats.MaxMP);

            EnemyAI projTarget = PickAliveEnemy(preferNonSlime: true);
            Assert.IsNotNull(projTarget, "Expected an alive EnemyAI in 03_Exploration.");
            int facing = controller.FacingDirection >= 0 ? 1 : -1;
            projTarget.transform.position = playerStats.transform.position + new Vector3(facing * 2.6f, 0.05f, 0f);
            projTarget.EvaluateProximityDormancy(2.6f);
            Physics2D.SyncTransforms();

            int hpBeforeProj = projTarget.CurrentHP;
            Assert.IsTrue(combat.TryPerformAttack(), "PlayerCombat.TryPerformAttack should fire staff_fire.");
            PlayerProjectile proj = combat.LastFiredProjectile;
            Assert.IsNotNull(proj, "Expected a PlayerProjectile to be spawned.");
            Assert.AreEqual(ElementType.Fire, proj.Element);
            Assert.AreEqual(ProjectileVisualType.Fireball, proj.VisualType);

            yield return WaitUntilOrTimeout(
                () => projTarget.CurrentHP < hpBeforeProj && projTarget.IsBurning,
                2.5f, "Fireball projectile did not hit and ignite target enemy.");

            // B. Pet attack preserves enemy target on player
            PetController pet = EntityRegistry.ActivePet ?? UnityEngine.Object.FindAnyObjectByType<PetController>();
            Assert.IsNotNull(pet, "PetController must be active in 03_Exploration.");

            EnemyAI petTarget = PickAliveEnemy(preferNonSlime: false);
            Assert.IsNotNull(petTarget, "Expected an alive enemy for pet attack test.");
            petTarget.transform.position = playerStats.transform.position + new Vector3(facing * 1.5f, 0.05f, 0f);
            Physics2D.SyncTransforms();
            yield return new WaitForFixedUpdate();

            int hpBeforePet = petTarget.CurrentHP;
            Assert.IsTrue(pet.AttackTargetForTests(petTarget));
            petTarget.AlertFromAlly(pet.transform);

            Assert.Less(petTarget.CurrentHP, hpBeforePet, "Pet attack must damage enemy.");
            Transform trackedTargetTransform = GetPrivateField<Transform>(petTarget, "_playerTransform");
            IDamageable trackedDamageable = GetPrivateField<IDamageable>(petTarget, "_playerDamageable");
            Assert.AreSame(playerStats.transform, trackedTargetTransform, "Enemy must keep targeting the player Transform, not the pet.");
            Assert.AreSame(playerStats, trackedDamageable, "Enemy must keep targeting the player IDamageable.");

            // C. Harvest a ResourceNode (clear aggroed test enemies so knockback cannot push player out of range)
            if (projTarget != null) projTarget.gameObject.SetActive(false);
            if (petTarget != null) petTarget.gameObject.SetActive(false);
            ResourceNode targetNode = null;
            for (int i = 0; i < EntityRegistry.ResourceNodes.Count; i++)
            {
                ResourceNode n = EntityRegistry.ResourceNodes[i];
                if (n != null && n.IsAlive && n.gameObject.activeInHierarchy && n.RequiredToolTier <= 1)
                {
                    targetNode = n;
                    break;
                }
            }
            Assert.IsNotNull(targetNode, "Expected an active tier <= 1 ResourceNode in 03_Exploration.");

            string toolId = targetNode.RequiredToolType == ToolType.Axe ? "wooden_axe" : "wooden_pickaxe";
            ItemDataSO tool = inv.ItemDatabase.GetItemById(toolId);
            Assert.IsNotNull(tool, $"Tool {toolId} must exist in ItemDatabase.");
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, tool, 1);
            inv.SelectHotbarSlot(0);

            bool harvestedEventFired = false;
            void OnHarvested(ResourceHarvestedEvent evt) => harvestedEventFired = true;
            EventBus.Subscribe<ResourceHarvestedEvent>(OnHarvested);
            try
            {
                int currentFacing = controller.FacingDirection >= 0 ? 1 : -1;
                targetNode.transform.position = playerStats.transform.position + new Vector3(currentFacing * 0.95f, 0f, 0f);
                Physics2D.SyncTransforms();
                yield return new WaitForFixedUpdate();

                float deadline = Time.realtimeSinceStartup + 6f;
                while (targetNode.IsAlive && Time.realtimeSinceStartup < deadline)
                {
                    currentFacing = controller.FacingDirection >= 0 ? 1 : -1;
                    targetNode.transform.position = playerStats.transform.position + new Vector3(currentFacing * 0.95f, 0f, 0f);
                    Physics2D.SyncTransforms();
                    combat.TryPerformAttack();
                    yield return null;
                }

                Assert.IsFalse(targetNode.IsAlive, $"ResourceNode ({targetNode.NodeName}, HP={targetNode.CurrentHP}/{targetNode.MaxHP}, req={targetNode.RequiredToolType} T{targetNode.RequiredToolTier}) should be harvested to 0 HP.");
                Assert.IsFalse(targetNode.gameObject.activeInHierarchy, "Harvested ResourceNode should deactivate.");
                Assert.IsTrue(harvestedEventFired, "ResourceHarvestedEvent should be published.");
            }
            finally
            {
                EventBus.Unsubscribe<ResourceHarvestedEvent>(OnHarvested);
            }

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // 4. Arena & Survival Modes Initialize and Track State
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_ArenaAndSurvivalModes_InitializeAndTrackState()
        {
            yield return BootToMainMenuAndEnterTown("QaModesHero", "Vanguard");

            WorldConfigSO arenaWorld = FindWorldConfig("world_grasslands_arena", GameModeType.Arena);
            WorldConfigSO survivalWorld = FindWorldConfig("world_grasslands_survival", GameModeType.Survival);
            Assert.IsNotNull(arenaWorld, "world_grasslands_arena must exist.");
            Assert.IsNotNull(survivalWorld, "world_grasslands_survival must exist.");

            // A. 04_Arena
            WorldSelectionState.SelectedWorld = arenaWorld;
            SceneLoader.Instance.LoadScene("04_Arena", useFade: false);
            yield return WaitUntilOrTimeout(
                () => SceneManager.GetActiveScene().name == "04_Arena" &&
                      (SceneLoader.Instance == null || !SceneLoader.Instance.IsTransitioning),
                10f, "Timed out waiting for 04_Arena to load.");
            yield return null;
            yield return null;

            ArenaWaveManager arenaMgr = UnityEngine.Object.FindAnyObjectByType<ArenaWaveManager>();
            Assert.IsNotNull(arenaMgr, "ArenaWaveManager must exist in 04_Arena.");
            float initialRemaining = arenaMgr.RemainingTime;
            Assert.Greater(initialRemaining, 0f);
            Assert.IsFalse(arenaMgr.BossSpawned);
            Assert.IsFalse(arenaMgr.Victory);

            yield return WaitUntilOrTimeout(
                () => EntityRegistry.Enemies.Count > 0 && EntityRegistry.CountAliveEnemies() > 0,
                5f, "ArenaWaveManager did not spawn enemies within 5s.");

            Assert.IsTrue(EntityRegistry.Enemies[0].GlobalArenaChase, "Arena enemies must have GlobalArenaChase enabled.");
            Assert.Less(arenaMgr.RemainingTime, initialRemaining, "Arena timer should count down.");

            // B. 05_Survival
            WorldSelectionState.SelectedWorld = survivalWorld;
            WorldSelectionState.ActiveExpeditionSeed = survivalWorld.defaultSeed;
            SceneLoader.Instance.LoadScene("05_Survival", useFade: false);
            yield return WaitUntilOrTimeout(
                () => SceneManager.GetActiveScene().name == "05_Survival" &&
                      (SceneLoader.Instance == null || !SceneLoader.Instance.IsTransitioning),
                10f, "Timed out waiting for 05_Survival to load.");
            yield return null;
            yield return null;

            DayNightCycle cycle = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            SurvivalWaveManager waveMgr = UnityEngine.Object.FindAnyObjectByType<SurvivalWaveManager>();
            SurvivalSessionManager session = UnityEngine.Object.FindAnyObjectByType<SurvivalSessionManager>();
            SurvivalResultsUI resultsUi = UnityEngine.Object.FindAnyObjectByType<SurvivalResultsUI>(FindObjectsInactive.Include);

            Assert.IsNotNull(cycle, "DayNightCycle must exist in 05_Survival.");
            Assert.IsNotNull(waveMgr, "SurvivalWaveManager must exist in 05_Survival.");
            Assert.IsNotNull(session, "SurvivalSessionManager must exist in 05_Survival.");
            Assert.IsNotNull(resultsUi, "SurvivalResultsUI must exist in 05_Survival.");

            Assert.AreEqual(1, cycle.DayNumber);
            Assert.IsFalse(cycle.IsNight);
            Assert.Greater(EntityRegistry.ResourceNodes.Count, 0, "Day 1 should spawn survival resource nodes.");

            // Advance Day 1 -> Night 1
            cycle.DebugAdvancePhase();
            Assert.IsTrue(cycle.IsNight, "DebugAdvancePhase should transition Day 1 -> Night 1.");

            yield return WaitUntilOrTimeout(
                () => EntityRegistry.Enemies.Count > 0,
                4f, "SurvivalWaveManager did not spawn night enemies.");

            // Advance Night 1 -> Day 2
            cycle.DebugAdvancePhase();
            Assert.IsFalse(cycle.IsNight, "DebugAdvancePhase should transition Night 1 -> Day 2.");
            Assert.AreEqual(2, cycle.DayNumber);
            Assert.GreaterOrEqual(session.Stats.nightsSurvived, 1);
            Assert.GreaterOrEqual(GameManager.Instance.CurrentSaveData.highestSurvivalDay, 1);
            Assert.GreaterOrEqual(GameManager.Instance.CurrentSaveData.survivalTokens, 5);

            // Finalize run & verify SurvivalResultsUI
            session.RecordEnemyDefeated(false);
            SurvivalSessionStatsData finalStats = session.FinalizeRun(GameManager.Instance.CurrentSaveData, out _);
            Assert.GreaterOrEqual(finalStats.nightsSurvived, 1);
            Assert.GreaterOrEqual(GameManager.Instance.CurrentSaveData.highestSurvivalDay, 1);
            Assert.GreaterOrEqual(finalStats.enemiesDefeated, 1);
            Assert.IsTrue(resultsUi.gameObject.activeInHierarchy, "SurvivalResultsUI should open on FinalizeRun.");
            TMP_Text summaryText = GetPrivateField<TMP_Text>(resultsUi, "summaryText");
            StringAssert.Contains("Noches sobrevividas:", summaryText.text);

            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(resultsUi.gameObject, force: true);
            else resultsUi.gameObject.SetActive(false);
            Time.timeScale = 1f;

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // 5. Save & Reload Round-Trip Preserves Gold, Inventory, Equipment, Quests, Town
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_SaveAndReloadRoundTrip_PreservesProgress()
        {
            yield return BootToMainMenuAndEnterTown("SaveRoundTripHero", "Vanguard");

            GameManager gm = GameManager.Instance;
            InventoryManager inv = InventoryManager.Instance;
            EquipmentManager eq = EquipmentManager.Instance;
            QuestManager qm = QuestManager.Instance;
            TownProgressionSystem town = TownProgressionSystem.Instance;
            Assert.IsNotNull(inv);
            Assert.IsNotNull(eq);
            Assert.IsNotNull(qm);
            Assert.IsNotNull(town);

            PlayerSaveData save = gm.CurrentSaveData;
            inv.ClearAllContainers();
            eq.ClearAllEquipment();

            // 1. Currencies
            save.gold = 1234;
            save.survivalTokens = 17;
            save.gems = 9;

            // 2. Inventory (Backpack + Storage)
            ItemDataSO wood = inv.ItemDatabase.GetItemById("wood");
            ItemDataSO stone = inv.ItemDatabase.GetItemById("stone");
            ItemDataSO ingot = inv.ItemDatabase.GetItemById("copper_ingot");
            ItemDataSO gelatin = inv.ItemDatabase.GetItemById("gelatin");
            ItemDataSO helmet = inv.ItemDatabase.GetItemById("wooden_helmet");
            ItemDataSO armor = inv.ItemDatabase.GetItemById("leather_armor");
            Assert.IsNotNull(wood);
            Assert.IsNotNull(stone);
            Assert.IsNotNull(ingot);
            Assert.IsNotNull(gelatin);
            Assert.IsNotNull(helmet);
            Assert.IsNotNull(armor);

            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, wood, 12);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, stone, 8);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 2, ingot, 5);
            inv.SetSlotDirect(InventoryContainerType.StorageVault, 0, gelatin, 7);

            // 3. Equipment + enhancement
            inv.SetSlotDirect(InventoryContainerType.Backpack, 10, helmet, 1);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 11, armor, 1);
            Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 10));
            Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 11));
            eq.SetEnhancementLevel(EquipmentSlot.Armor, 2);

            // 4. Quests (complete Quest 1 + partial Quest 2)
            QuestDataSO q1 = qm.GetCurrentQuest();
            Assert.IsNotNull(q1);
            EventBus.Publish(new ResourceHarvestedEvent("Tree", "wood"));
            EventBus.Publish(new ResourceHarvestedEvent("Rock", "stone"));
            EventBus.Publish(new CombinationResultEvent(true, "Muro", 1, "ok", "wood_wall", string.Empty));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv), "Quest 1 should complete.");
            QuestDataSO q2 = qm.GetCurrentQuest();
            Assert.IsNotNull(q2);
            for (int i = 0; i < 3; i++)
            {
                EventBus.Publish(new EnemyKilledEvent("slime", false));
            }
            int expectedQ2StepA = qm.GetProgress(q2.questId).stepA;
            Assert.AreEqual(3, expectedQ2StepA);

            // 5. Town Progression (upgrade Blacksmith & Shop to Lv.2)
            inv.AddItem(wood, 20);
            inv.AddItem(stone, 20);
            Assert.IsTrue(town.TryUpgradeBuilding(TownBuildingType.Blacksmith, save, inv, out string bMsg), bMsg);
            Assert.IsTrue(town.TryUpgradeBuilding(TownBuildingType.Shop, save, inv, out string sMsg), sMsg);

            // Capture expected snapshot before save
            int expectedGold = save.gold;
            int expectedTokens = save.survivalTokens;
            int expectedGems = save.gems;
            var expectedBackpack = new (string id, int qty)[InventoryManager.BackpackSize];
            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.Backpack, i);
                expectedBackpack[i] = s.IsEmpty ? (string.Empty, 0) : (s.item.itemId, s.quantity);
            }
            var expectedStorage = new (string id, int qty)[inv.UnlockedStorageSlots];
            for (int i = 0; i < inv.UnlockedStorageSlots; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.StorageVault, i);
                expectedStorage[i] = s.IsEmpty ? (string.Empty, 0) : (s.item.itemId, s.quantity);
            }
            var expectedEquip = new string[EquipmentManager.SlotCount];
            for (int i = 0; i < EquipmentManager.SlotCount; i++)
            {
                ItemDataSO item = eq.GetEquipped((EquipmentSlot)i);
                expectedEquip[i] = item != null ? item.itemId : string.Empty;
            }
            int expectedArmorEnh = eq.GetEnhancementLevel(EquipmentSlot.Armor);
            string expectedActiveQuestId = qm.ActiveQuestId;
            var expectedTownLevels = new Dictionary<TownBuildingType, int>();
            foreach (TownBuildingType t in Enum.GetValues(typeof(TownBuildingType)))
            {
                expectedTownLevels[t] = town.GetLevel(t);
            }

            // Save to isolated temp directory
            inv.SaveToPlayerData(save);
            eq.SaveToPlayerData(save);
            qm.SaveToPlayerData(save);
            town.SaveToPlayerData(save);
            SaveOperationResult saveRes = gm.SaveGame();
            Assert.IsTrue(saveRes.Success, saveRes.ErrorMessage);
            Assert.IsTrue(saveRes.PrimaryPath.StartsWith(_tempSaveDir, StringComparison.OrdinalIgnoreCase));

            // Wipe live manager state in memory
            save.gold = 0;
            save.survivalTokens = 0;
            save.gems = 0;
            inv.ClearAllContainers();
            eq.ClearAllEquipment();
            PlayerSaveData blank = PlayerSaveData.CreateDefault();
            qm.LoadFromPlayerData(blank);
            town.LoadFromPlayerData(blank);
            Assert.AreEqual(0, inv.GetItemCount("wood"));
            Assert.IsNull(eq.GetEquipped(EquipmentSlot.Armor));
            Assert.AreEqual(1, town.GetLevel(TownBuildingType.Blacksmith));

            // Reload from disk and verify exact equality
            SaveLoadResult loadRes = gm.LoadGame();
            Assert.IsTrue(loadRes.Success, loadRes.ErrorMessage);
            Assert.IsFalse(loadRes.CreatedNew);
            Assert.IsFalse(loadRes.LoadedFromBackup);

            PlayerSaveData reloaded = gm.CurrentSaveData;
            inv.LoadFromPlayerData(reloaded);
            eq.LoadFromPlayerData(reloaded, inv.ItemDatabase);
            qm.LoadFromPlayerData(reloaded);
            town.LoadFromPlayerData(reloaded);

            Assert.AreEqual(expectedGold, reloaded.gold);
            Assert.AreEqual(expectedTokens, reloaded.survivalTokens);
            Assert.AreEqual(expectedGems, reloaded.gems);

            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.Backpack, i);
                string actualId = s.IsEmpty ? string.Empty : s.item.itemId;
                int actualQty = s.IsEmpty ? 0 : s.quantity;
                Assert.AreEqual(expectedBackpack[i].id, actualId, $"Backpack[{i}] itemId mismatch.");
                Assert.AreEqual(expectedBackpack[i].qty, actualQty, $"Backpack[{i}] quantity mismatch.");
            }
            for (int i = 0; i < inv.UnlockedStorageSlots; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.StorageVault, i);
                string actualId = s.IsEmpty ? string.Empty : s.item.itemId;
                int actualQty = s.IsEmpty ? 0 : s.quantity;
                Assert.AreEqual(expectedStorage[i].id, actualId, $"Storage[{i}] itemId mismatch.");
                Assert.AreEqual(expectedStorage[i].qty, actualQty, $"Storage[{i}] quantity mismatch.");
            }
            for (int i = 0; i < EquipmentManager.SlotCount; i++)
            {
                ItemDataSO item = eq.GetEquipped((EquipmentSlot)i);
                string actualId = item != null ? item.itemId : string.Empty;
                Assert.AreEqual(expectedEquip[i], actualId, $"Equipment[{(EquipmentSlot)i}] mismatch.");
            }
            Assert.AreEqual(expectedArmorEnh, eq.GetEnhancementLevel(EquipmentSlot.Armor));

            Assert.IsTrue(qm.IsQuestCompleted(q1.questId));
            Assert.AreEqual(expectedActiveQuestId, qm.ActiveQuestId);
            Assert.AreEqual(expectedQ2StepA, qm.GetProgress(q2.questId).stepA);

            foreach (TownBuildingType t in Enum.GetValues(typeof(TownBuildingType)))
            {
                Assert.AreEqual(expectedTownLevels[t], town.GetLevel(t), $"Town building {t} level mismatch.");
            }

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // 6. HUD Layout No Overlaps + LeftHandedMode Within Viewport
        // -------------------------------------------------------------------------
        [UnityTest]
        public IEnumerator PlayMode_HudLayoutAndLeftHandedMode_NoOverlaps()
        {
            yield return BootToMainMenuAndEnterTown("QaHudHero", "Vanguard");

            UIAccessibilitySettings.ResetToDefaults();
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();

            HUDController hud = UnityEngine.Object.FindAnyObjectByType<HUDController>();
            Assert.IsNotNull(hud, "HUDController must exist in 02_TownHub.");
            Assert.IsNotNull(hud.QuestTracker, "QuestTrackerHUD must exist.");
            Assert.IsNotNull(hud.Minimap, "MinimapHUD must exist.");

            Transform safeRoot = hud.transform.Find("SafeAreaRoot") ?? hud.transform;
            Transform currencyStrip = safeRoot.Find("HudCurrencyStrip");
            Assert.IsNotNull(currencyStrip, "HudCurrencyStrip must exist under SafeAreaRoot.");
            Button pauseButton = GetPrivateField<Button>(hud, "pauseButton");
            Assert.IsNotNull(pauseButton, "HUDController.pauseButton (MENU) must be assigned.");

            Rect trackerRect = GetScreenRect((RectTransform)hud.QuestTracker.transform);
            Rect currencyRect = GetScreenRect((RectTransform)currencyStrip);
            Rect minimapRect = GetScreenRect((RectTransform)hud.Minimap.transform);
            Rect menuRect = GetScreenRect((RectTransform)pauseButton.transform);

            var hudWidgets = new (string name, Rect rect)[]
            {
                ("QuestTrackerHUD", trackerRect),
                ("HudCurrencyStrip", currencyRect),
                ("MinimapHUD", minimapRect),
                ("MENU", menuRect)
            };

            for (int i = 0; i < hudWidgets.Length; i++)
            {
                Assert.Greater(hudWidgets[i].rect.width, 1f, $"{hudWidgets[i].name} width must be > 1.");
                Assert.Greater(hudWidgets[i].rect.height, 1f, $"{hudWidgets[i].name} height must be > 1.");
                for (int j = i + 1; j < hudWidgets.Length; j++)
                {
                    Assert.IsFalse(hudWidgets[i].rect.Overlaps(hudWidgets[j].rect),
                        $"HUD overlap detected between {hudWidgets[i].name} ({hudWidgets[i].rect}) and {hudWidgets[j].name} ({hudWidgets[j].rect}).");
                }
            }

            TouchControls touch = UnityEngine.Object.FindAnyObjectByType<TouchControls>();
            Assert.IsNotNull(touch, "TouchControls must exist in 02_TownHub.");
            RectTransform leftCluster = GetPrivateField<RectTransform>(touch, "leftClusterRoot");
            RectTransform rightCluster = GetPrivateField<RectTransform>(touch, "rightClusterRoot");

            Rect normalLeft = GetScreenRect(leftCluster);
            Rect normalRight = GetScreenRect(rightCluster);
            Assert.Less(normalLeft.center.x, normalRight.center.x, "In default mode, leftClusterRoot must be left of rightClusterRoot.");

            UIAccessibilitySettings.LeftHandedMode = true;
            yield return null;
            Canvas.ForceUpdateCanvases();

            Rect lhLeft = GetScreenRect(leftCluster);
            Rect lhRight = GetScreenRect(rightCluster);
            Assert.Greater(lhLeft.center.x, lhRight.center.x, "In LeftHandedMode, leftClusterRoot must mirror to the right side.");
            Assert.IsFalse(lhLeft.Overlaps(lhRight), "leftClusterRoot and rightClusterRoot must not overlap in LeftHandedMode.");

            const float tolerance = 1f;
            AssertInsideViewport("leftClusterRoot", lhLeft, tolerance);
            AssertInsideViewport("rightClusterRoot", lhRight, tolerance);

            UIAccessibilitySettings.LeftHandedMode = false;
            yield return null;

            AssertZeroCapturedConsoleIssues();
        }

        // -------------------------------------------------------------------------
        // Shared Helpers
        // -------------------------------------------------------------------------
        private IEnumerator BootToMainMenuAndEnterTown(string heroName, string archetype)
        {
            SceneManager.LoadScene("00_Boot", LoadSceneMode.Single);
            yield return WaitUntilOrTimeout(
                () => SceneManager.GetActiveScene().name == "01_MainMenu" &&
                      (SceneLoader.Instance == null || !SceneLoader.Instance.IsTransitioning),
                10f, "Timed out waiting for 00_Boot -> 01_MainMenu transition.");

            Assert.IsNotNull(GameManager.Instance, "GameManager must initialize in 00_Boot.");
            Assert.AreEqual(_tempSaveDir, GameManager.Instance.SaveSystem.SaveDirectory,
                "GameManager must use the isolated temporary save directory.");

            MainMenuUI menu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
            Assert.IsNotNull(menu, "MainMenuUI must exist in 01_MainMenu.");

            Button newGameBtn = GetPrivateField<Button>(menu, "newGameButton");
            TMP_InputField nameInput = GetPrivateField<TMP_InputField>(menu, "newHeroNameInput");
            Button[] slotButtons = GetPrivateField<Button[]>(menu, "slotPrimaryButtons");
            Assert.IsNotNull(slotButtons);
            Assert.Greater(slotButtons.Length, 0);

            newGameBtn.onClick.Invoke();
            if (nameInput != null) nameInput.text = heroName;
            if (string.Equals(archetype, "Mystic", StringComparison.OrdinalIgnoreCase))
            {
                Button mysticBtn = GetPrivateField<Button>(menu, "mysticButton");
                mysticBtn.onClick.Invoke();
            }
            slotButtons[0].onClick.Invoke();

            yield return WaitUntilOrTimeout(
                () => SceneManager.GetActiveScene().name == "02_TownHub" &&
                      (SceneLoader.Instance == null || !SceneLoader.Instance.IsTransitioning),
                10f, "Timed out waiting for 01_MainMenu -> 02_TownHub transition.");

            yield return null;
            yield return null;
        }

        private static IEnumerator WaitUntilOrTimeout(Func<bool> predicate, float timeoutSeconds, string failMessage)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!predicate())
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Assert.Fail(failMessage);
                    yield break;
                }
                yield return null;
            }
        }

        private static WorldConfigSO FindWorldConfig(string worldId, GameModeType mode)
        {
            PortalSelectorUI portal = UnityEngine.Object.FindAnyObjectByType<PortalSelectorUI>(FindObjectsInactive.Include);
            if (portal == null) return null;
            List<WorldConfigSO> worlds = portal.GetWorldsByMode(mode);
            for (int i = 0; i < worlds.Count; i++)
            {
                if (worlds[i] != null && string.Equals(worlds[i].worldId, worldId, StringComparison.OrdinalIgnoreCase))
                {
                    return worlds[i];
                }
            }
            return null;
        }

        private static CombinationRecipeSO FindCombinationRecipe(RecipeDatabaseSO db, string recipeId)
        {
            if (db == null || db.combinationRecipes == null) return null;
            for (int i = 0; i < db.combinationRecipes.Count; i++)
            {
                CombinationRecipeSO r = db.combinationRecipes[i];
                if (r != null && string.Equals(r.recipeId, recipeId, StringComparison.OrdinalIgnoreCase))
                {
                    return r;
                }
            }
            return null;
        }

        private static int FindBackpackSlotWithItem(InventoryManager inv, string itemId)
        {
            for (int i = 0; i < InventoryManager.BackpackSize; i++)
            {
                InventorySlot s = inv.GetSlot(InventoryContainerType.Backpack, i);
                if (!s.IsEmpty && s.item.itemId == itemId) return i;
            }
            return -1;
        }

        private static EnemyAI PickAliveEnemy(bool preferNonSlime)
        {
            EnemyAI fallback = null;
            IReadOnlyList<EnemyAI> enemies = EntityRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAI e = enemies[i];
                if (e == null || !e.IsAlive || !e.gameObject.activeInHierarchy) continue;
                if (fallback == null) fallback = e;
                if (!preferNonSlime || !string.Equals(e.EnemyId, "slime", StringComparison.OrdinalIgnoreCase))
                {
                    return e;
                }
            }
            return fallback;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            Assert.IsNotNull(target, $"Target for field '{fieldName}' is null.");
            FieldInfo f = target.GetType().GetField(fieldName, PrivateInstance);
            Assert.IsNotNull(f, $"Missing field '{fieldName}' on {target.GetType().Name}.");
            return f.GetValue(target) as T;
        }

        private static int CountWiredListeners(Button btn)
        {
            int count = btn.onClick.GetPersistentEventCount();

            FieldInfo callsField = typeof(UnityEventBase).GetField("m_Calls", PrivateInstance);
            if (callsField != null)
            {
                object calls = callsField.GetValue(btn.onClick);
                if (calls != null)
                {
                    Type callsType = calls.GetType();
                    if (callsType.GetField("m_RuntimeCalls", PrivateInstance)?.GetValue(calls) is IList runtimeCalls)
                    {
                        count += runtimeCalls.Count;
                    }
                    if (callsType.GetField("m_ExecutingCalls", PrivateInstance)?.GetValue(calls) is IList execCalls)
                    {
                        count += execCalls.Count;
                    }
                }
            }

            if (btn.TryGetComponent(out EventTrigger trigger) && trigger.triggers != null)
            {
                count += trigger.triggers.Count;
            }

            return count;
        }

        private static string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            Transform cur = t.parent;
            while (cur != null)
            {
                path = $"{cur.name}/{path}";
                cur = cur.parent;
            }
            return path;
        }

        private static Rect GetScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            float minX = Mathf.Min(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
            float maxX = Mathf.Max(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
            float minY = Mathf.Min(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
            float maxY = Mathf.Max(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static void AssertInsideViewport(string label, Rect r, float tolerance)
        {
            Assert.GreaterOrEqual(r.xMin, -tolerance, $"{label} clipped left edge: {r}");
            Assert.LessOrEqual(r.xMax, Screen.width + tolerance, $"{label} clipped right edge: {r} (Screen.width={Screen.width})");
            Assert.GreaterOrEqual(r.yMin, -tolerance, $"{label} clipped bottom edge: {r}");
            Assert.LessOrEqual(r.yMax, Screen.height + tolerance, $"{label} clipped top edge: {r} (Screen.height={Screen.height})");
        }

        private void HandleLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                _capturedErrors.Add($"[{type}] {condition}");
            }
            else if (type == LogType.Warning)
            {
                _capturedWarnings.Add($"[Warning] {condition}");
            }
        }

        private void AssertZeroCapturedConsoleIssues()
        {
            Assert.AreEqual(0, _capturedErrors.Count,
                $"Expected 0 console errors, got {_capturedErrors.Count}:\n{string.Join("\n", _capturedErrors)}");
            Assert.AreEqual(0, _capturedWarnings.Count,
                $"Expected 0 console warnings, got {_capturedWarnings.Count}:\n{string.Join("\n", _capturedWarnings)}");
        }

        private void SnapshotPlayerPrefs()
        {
            _savedPrefs.Clear();
            foreach ((string key, bool isInt) in PrefKeysToSnapshot)
            {
                bool exists = PlayerPrefs.HasKey(key);
                int iVal = exists && isInt ? PlayerPrefs.GetInt(key, 0) : 0;
                float fVal = exists && !isInt ? PlayerPrefs.GetFloat(key, 0f) : 0f;
                _savedPrefs[key] = (exists, isInt, iVal, fVal);
            }
        }

        private void RestorePlayerPrefs()
        {
            foreach (KeyValuePair<string, (bool exists, bool isInt, int intVal, float floatVal)> kvp in _savedPrefs)
            {
                if (!kvp.Value.exists)
                {
                    PlayerPrefs.DeleteKey(kvp.Key);
                }
                else if (kvp.Value.isInt)
                {
                    PlayerPrefs.SetInt(kvp.Key, kvp.Value.intVal);
                }
                else
                {
                    PlayerPrefs.SetFloat(kvp.Key, kvp.Value.floatVal);
                }
            }
            PlayerPrefs.Save();
            _savedPrefs.Clear();
        }

        private static void DestroyPixelFrontierDontDestroyOnLoadObjects()
        {
            var probe = new GameObject("PlayMode_DdolProbe");
            UnityEngine.Object.DontDestroyOnLoad(probe);
            Scene ddolScene = probe.scene;
            GameObject[] roots = ddolScene.GetRootGameObjects();

            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == null || go == probe) continue;

                bool isPixelFrontierObject =
                    go.name == "PlayerProjectile_PoolTemplate" ||
                    go.name.StartsWith("VFX_Pooled", StringComparison.Ordinal);

                if (!isPixelFrontierObject)
                {
                    MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
                    for (int b = 0; b < behaviours.Length; b++)
                    {
                        MonoBehaviour mb = behaviours[b];
                        if (mb == null) continue;
                        string ns = mb.GetType().Namespace;
                        if (!string.IsNullOrEmpty(ns) && ns.StartsWith("PixelFrontier", StringComparison.Ordinal))
                        {
                            isPixelFrontierObject = true;
                            break;
                        }
                    }
                }

                if (isPixelFrontierObject)
                {
                    UnityEngine.Object.Destroy(go);
                }
            }

            UnityEngine.Object.Destroy(probe);
        }
    }
}
