using System;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase2TownCraftingTests
    {
        private string _tempDir;
        private ItemDatabaseSO _itemDb;
        private RecipeDatabaseSO _recipeDb;

        private ItemDataSO _wood;
        private ItemDataSO _stone;
        private ItemDataSO _coal;
        private ItemDataSO _copperOre;
        private ItemDataSO _copperIngot;
        private ItemDataSO _woodWall;
        private ItemDataSO _copperSword;
        private ItemDataSO _woodShield;
        private ItemDataSO _scroll;
        private ItemDataSO _book1;
        private ItemDataSO _pretzel;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempDir = Path.Combine(Path.GetTempPath(), $"PixelFrontierP2Tests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            _wood = CreateItem("wood", "Madera", ItemCategory.Material, 99);
            _stone = CreateItem("stone", "Piedra", ItemCategory.Material, 99);
            _coal = CreateItem("coal", "Carbón", ItemCategory.Material, 99);
            _copperOre = CreateItem("copper_ore", "Mena de Cobre", ItemCategory.Material, 99);
            _copperIngot = CreateItem("copper_ingot", "Lingote de Cobre", ItemCategory.Material, 99);
            _woodWall = CreateItem("wood_wall", "Muro de Madera", ItemCategory.Trap, 99);

            _copperSword = CreateItem("copper_sword", "Espada de Cobre", ItemCategory.Weapon, 1);
            _copperSword.bonusATK = 9;
            _copperSword.attackSpeed = 2.4f;
            _copperSword.knockback = 5.2f;

            _woodShield = CreateItem("wooden_shield", "Escudo de Madera", ItemCategory.Shield, 1);
            _woodShield.bonusDEF = 3;
            _woodShield.bonusHP = 10;

            _scroll = CreateItem("combination_scroll", "Pergamino", ItemCategory.Scroll, 99);
            _book1 = CreateItem("combination_book_1", "Libro I", ItemCategory.Book, 1);
            _book1.unlockedBookId = "book_1";

            _pretzel = CreateItem("survival_pretzel", "Pretzel", ItemCategory.Consumable, 99);
            _pretzel.healAmount = 50;

            _itemDb = ScriptableObject.CreateInstance<ItemDatabaseSO>();
            _itemDb.items.AddRange(new[]
            {
                _wood, _stone, _coal, _copperOre, _copperIngot, _woodWall,
                _copperSword, _woodShield, _scroll, _book1, _pretzel
            });
            _itemDb.RebuildLookup();

            _recipeDb = ScriptableObject.CreateInstance<RecipeDatabaseSO>();
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
            UnityEngine.Object.DestroyImmediate(_itemDb);
            UnityEngine.Object.DestroyImmediate(_recipeDb);
        }

        private static ItemDataSO CreateItem(string id, string name, ItemCategory cat, int maxStack)
        {
            var item = ScriptableObject.CreateInstance<ItemDataSO>();
            item.itemId = id;
            item.displayName = name;
            item.category = cat;
            item.maxStack = maxStack;
            return item;
        }

        [Test]
        public void InventoryManager_StackingAndSaveLoad_PreservesQuantities()
        {
            var go = new GameObject("TestInv");
            var inv = go.AddComponent<InventoryManager>();
            inv.InitializeForTests(_itemDb);

            try
            {
                int leftover = inv.AddItem(_wood, 120);
                Assert.AreEqual(0, leftover);
                Assert.AreEqual(120, inv.GetItemCount(_wood));
                Assert.AreEqual(99, inv.GetSlot(InventoryContainerType.Backpack, 0).quantity);
                Assert.AreEqual(21, inv.GetSlot(InventoryContainerType.Backpack, 1).quantity);

                inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 1, InventoryContainerType.Hotbar, 0);
                Assert.AreEqual(21, inv.GetSlot(InventoryContainerType.Hotbar, 0).quantity);

                var saveSystem = new SaveSystem(_tempDir);
                var saveData = PlayerSaveData.CreateDefault();
                inv.SaveToPlayerData(saveData);
                Assert.IsTrue(saveSystem.Save(saveData, "p2_inv").Success);

                inv.ClearAllContainers();
                Assert.AreEqual(0, inv.GetItemCount(_wood));

                SaveLoadResult loaded = saveSystem.Load("p2_inv");
                Assert.IsTrue(loaded.Success);
                inv.LoadFromPlayerData(loaded.Data);

                Assert.AreEqual(120, inv.GetItemCount(_wood));
                Assert.AreEqual(99, inv.GetSlot(InventoryContainerType.Backpack, 0).quantity);
                Assert.AreEqual(21, inv.GetSlot(InventoryContainerType.Hotbar, 0).quantity);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EquipmentManager_EquipAndUnequip_RecalculatesPlayerStatsLive()
        {
            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(_itemDb);

            var eqGo = new GameObject("TestEq");
            var eq = eqGo.AddComponent<EquipmentManager>();

            var playerGo = new GameObject("TestPlayer");
            var stats = playerGo.AddComponent<PlayerStats>();
            playerGo.AddComponent<PlayerController>();
            var combat = playerGo.AddComponent<PlayerCombat>();

            try
            {
                stats.InitializeVitals();
                eq.BindPlayer(stats, combat);

                inv.AddItem(_copperSword, 1);
                inv.AddItem(_woodShield, 1);

                Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0));
                Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 1));

                Assert.AreEqual(130, stats.MaxHP); // 120 + 10
                Assert.AreEqual(8, stats.Defense); // 5 + 3
                Assert.AreEqual(19, stats.Attack); // 10 + 9
                Assert.AreEqual(2.4f, combat.EffectiveAttackSpeed, 0.001f);
                Assert.AreEqual(5.2f, combat.EffectiveKnockback, 0.001f);

                Assert.IsTrue(eq.UnequipToInventory(inv, EquipmentSlot.Weapon));
                Assert.AreEqual(10, stats.Attack);
                Assert.AreEqual(1, inv.GetItemCount(_copperSword));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerGo);
                UnityEngine.Object.DestroyImmediate(eqGo);
                UnityEngine.Object.DestroyImmediate(invGo);
            }
        }

        [Test]
        public void CombinationSystem_ValidUnknownScrollBookAndCap100_WorksAsSpecified()
        {
            var wallRecipe = ScriptableObject.CreateInstance<CombinationRecipeSO>();
            wallRecipe.recipeId = "wood_wall";
            wallRecipe.ingredients = new[] { _wood, _stone };
            wallRecipe.resultItem = _woodWall;
            wallRecipe.resultQuantity = 1;
            wallRecipe.baseSuccessRate = 85;

            var pretzelRecipe = ScriptableObject.CreateInstance<CombinationRecipeSO>();
            pretzelRecipe.recipeId = "survival_pretzel";
            pretzelRecipe.ingredients = new[] { _stone, _coal, _wood };
            pretzelRecipe.resultItem = _pretzel;
            pretzelRecipe.resultQuantity = 1;
            pretzelRecipe.baseSuccessRate = 70;
            pretzelRecipe.requiredBookId = "book_1";

            _recipeDb.combinationRecipes.Add(wallRecipe);
            _recipeDb.combinationRecipes.Add(pretzelRecipe);

            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(_itemDb);

            try
            {
                var combo = new CombinationSystem(_recipeDb);

                // 1. Unknown combination
                CombinationPreview unknown = combo.Preview(new[] { _coal, _coal, null }, false, string.Empty);
                Assert.IsFalse(unknown.IsKnown);

                // 2. Valid combination + Scroll (+35% capped at 100%)
                CombinationPreview wallWithScroll = combo.Preview(new[] { _stone, _wood, null }, true, string.Empty);
                Assert.IsTrue(wallWithScroll.IsKnown);
                Assert.AreEqual(_woodWall, wallWithScroll.ResultItem);
                Assert.AreEqual(100, wallWithScroll.TotalSuccessRate);

                // 3. Book requirement (+50% when active, capped at 100% with scroll)
                CombinationPreview missingBook = combo.Preview(new[] { _stone, _coal, _wood }, false, string.Empty);
                Assert.IsTrue(missingBook.MissingRequiredBook);

                CombinationPreview withBookAndScroll = combo.Preview(new[] { _stone, _coal, _wood }, true, "book_1");
                Assert.IsFalse(withBookAndScroll.MissingRequiredBook);
                Assert.AreEqual(100, withBookAndScroll.TotalSuccessRate);

                // 4. Execute deterministic combination
                inv.AddItem(_wood, 1);
                inv.AddItem(_stone, 1);
                inv.AddItem(_scroll, 1);

                CombinationAttemptResult attempt = combo.TryCombineDeterministic(
                    inv,
                    new[] { _wood, _stone, null },
                    _scroll,
                    string.Empty,
                    roll0To99: 99);

                Assert.IsTrue(attempt.Executed);
                Assert.IsTrue(attempt.Success);
                Assert.AreEqual(1, inv.GetItemCount(_woodWall));
                Assert.AreEqual(0, inv.GetItemCount(_wood));
                Assert.AreEqual(0, inv.GetItemCount(_stone));
                Assert.AreEqual(0, inv.GetItemCount(_scroll));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(invGo);
                UnityEngine.Object.DestroyImmediate(wallRecipe);
                UnityEngine.Object.DestroyImmediate(pretzelRecipe);
            }
        }

        [Test]
        public void SmeltingSystem_StartTickAndPersist_ProducesIngotAfterDuration()
        {
            var copperSmelt = ScriptableObject.CreateInstance<SmeltingRecipeSO>();
            copperSmelt.recipeId = "smelt_copper";
            copperSmelt.oreItem = _copperOre;
            copperSmelt.oreQuantity = 5;
            copperSmelt.coalItem = _coal;
            copperSmelt.coalQuantity = 1;
            copperSmelt.resultItem = _copperIngot;
            copperSmelt.resultQuantity = 1;
            copperSmelt.smeltDurationSeconds = 10f;
            _recipeDb.smeltingRecipes.Add(copperSmelt);

            var invGo = new GameObject("TestInv");
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(_itemDb);

            var smeltGo = new GameObject("TestSmelt");
            var smelt = smeltGo.AddComponent<SmeltingSystem>();
            smelt.InitializeForTests(_recipeDb);

            try
            {
                inv.AddItem(_copperOre, 5);
                inv.AddItem(_coal, 1);

                Assert.IsTrue(smelt.StartSmelt(copperSmelt, inv));
                Assert.AreEqual(0, inv.GetItemCount(_copperOre));
                Assert.AreEqual(0, inv.GetItemCount(_coal));
                Assert.AreEqual(1, smelt.Queue.Count);

                // Advance 4 seconds, save & reload across simulated scene change
                smelt.Tick(4f, inv);
                Assert.AreEqual(6f, smelt.Queue[0].RemainingSeconds, 0.01f);

                var saveData = PlayerSaveData.CreateDefault();
                smelt.SaveToPlayerData(saveData);
                smelt.InitializeForTests(_recipeDb);
                Assert.AreEqual(0, smelt.Queue.Count);

                smelt.LoadFromPlayerData(saveData);
                Assert.AreEqual(1, smelt.Queue.Count);
                Assert.AreEqual(6f, smelt.Queue[0].RemainingSeconds, 0.01f);

                // Finish remaining 6 seconds -> 1 Copper Ingot
                smelt.Tick(6f, inv);
                Assert.AreEqual(0, smelt.Queue.Count);
                Assert.AreEqual(1, inv.GetItemCount(_copperIngot));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(smeltGo);
                UnityEngine.Object.DestroyImmediate(invGo);
                UnityEngine.Object.DestroyImmediate(copperSmelt);
            }
        }
    }
}
