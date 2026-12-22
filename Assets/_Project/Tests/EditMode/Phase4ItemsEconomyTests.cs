using System;
using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEditor;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase4ItemsEconomyTests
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

        private ItemDataSO MakeItem(string id, string name, ItemCategory cat, ItemRarity rarity = ItemRarity.Common, int maxStack = 99, int sellPrice = 5)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            item.itemId = id;
            item.displayName = name;
            item.category = cat;
            item.rarity = rarity;
            item.maxStack = maxStack;
            item.sellPrice = sellPrice;
            return item;
        }

        [Test]
        public void Inventory_SortFilterFavoritesLockSplitNewFlag_AndStorageTransfer()
        {
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            var wood = MakeItem("wood", "Madera", ItemCategory.Material, ItemRarity.Common, 99, 1);
            var sword = MakeItem("iron_sword", "Espada de Hierro", ItemCategory.Weapon, ItemRarity.Rare, 1, 45);
            var herb = MakeItem("herb", "Hierba Medicinal", ItemCategory.Material, ItemRarity.Uncommon, 99, 2);
            db.items = new List<ItemDataSO> { wood, sword, herb };

            var go = Track(new GameObject("InvTest", typeof(InventoryManager)));
            var inv = go.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // Put items beyond hotbar row (indices 5+)
            inv.AddItem(wood, 10);
            Assert.IsTrue(inv.IsItemMarkedNew("wood"));
            inv.ClearNewItemFlag("wood");
            Assert.IsFalse(inv.IsItemMarkedNew("wood"));

            // Split stack into empty slot
            Assert.IsTrue(inv.TrySplitStack(0, 4));
            Assert.AreEqual(6, inv.GetSlot(InventoryContainerType.Backpack, 0).quantity);
            Assert.AreEqual(4, inv.GetSlot(InventoryContainerType.Backpack, 1).quantity);

            // Favorite, Lock & Filter
            Assert.IsTrue(inv.ToggleItemFavorite("herb"));
            Assert.IsTrue(inv.IsItemFavorite("herb"));
            Assert.IsTrue(inv.ToggleItemLocked("iron_sword"));
            Assert.IsTrue(inv.IsItemLocked("iron_sword"));
            Assert.IsTrue(InventoryManager.RequiresDestructionConfirmation(sword, inv.IsItemLocked("iron_sword")));

            inv.AddItem(herb, 5);
            inv.AddItem(sword, 1);

            var onlyFavs = inv.GetFilteredBackpackIndices(null, null, favoritesOnly: true);
            Assert.AreEqual(1, onlyFavs.Count);
            var searchHerb = inv.GetFilteredBackpackIndices(ItemCategory.Material, "hierba");
            Assert.AreEqual(1, searchHerb.Count);

            // Sort merges stacks and orders cleanly
            inv.SortBackpack(preserveHotbarRow: false);
            Assert.AreEqual("herb", inv.GetSlot(InventoryContainerType.Backpack, 0).item.itemId);

            // Transfer all materials to storage vault
            int moved = inv.TransferAllMaterialsToStorage(skipHotbarAndLocked: false);
            Assert.GreaterOrEqual(moved, 2);
            int storageWood = 0, storageHerb = 0;
            for (int i = 0; i < inv.UnlockedStorageSlots; i++)
            {
                InventorySlot st = inv.GetSlot(InventoryContainerType.StorageVault, i);
                if (st.IsEmpty) continue;
                if (st.item == wood) storageWood += st.quantity;
                if (st.item == herb) storageHerb += st.quantity;
            }
            Assert.AreEqual(10, storageWood);
            Assert.AreEqual(5, storageHerb);
            // Weapon remains in backpack
            Assert.AreEqual(1, inv.GetItemCount(sword));
        }

        [Test]
        public void Rarities_SixTiers_MaterialSourceHints_AndToolProgressionNames()
        {
            Assert.AreEqual("Común", UIStylePalette.GetRarityName(ItemRarity.Common));
            Assert.AreEqual("Poco Común", UIStylePalette.GetRarityName(ItemRarity.Uncommon));
            Assert.AreEqual("Raro", UIStylePalette.GetRarityName(ItemRarity.Rare));
            Assert.AreEqual("Épico", UIStylePalette.GetRarityName(ItemRarity.Epic));
            Assert.AreEqual("Legendario", UIStylePalette.GetRarityName(ItemRarity.Legendary));
            Assert.AreEqual("Mítico", UIStylePalette.GetRarityName(ItemRarity.Mythic));

            Assert.Greater(UIStylePalette.GetRarityStatMultiplier(ItemRarity.Mythic), UIStylePalette.GetRarityStatMultiplier(ItemRarity.Legendary));
            Assert.Greater(UIStylePalette.GetRarityStatMultiplier(ItemRarity.Legendary), UIStylePalette.GetRarityStatMultiplier(ItemRarity.Epic));

            var herb = MakeItem("herb", "Hierba", ItemCategory.Material);
            Assert.IsTrue(ItemDataSO.ResolveMaterialSourceHint(herb).Contains("Praderas"));

            Assert.IsTrue(ItemDataSO.FormatRequiredToolName(ToolType.Pickaxe, 4).Contains("Plata"));
            Assert.IsTrue(ItemDataSO.FormatRequiredToolName(ToolType.Pickaxe, 6).Contains("Obsidiana"));
        }

        [Test]
        public void Crafting_BatchMaxCraft_MissingIngredients_AndFavorites()
        {
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            var wood = MakeItem("wood", "Madera", ItemCategory.Material);
            var stone = MakeItem("stone", "Piedra", ItemCategory.Material);
            var arrow = MakeItem("arrow", "Flecha", ItemCategory.Material, ItemRarity.Common, 99, 1);
            db.items = new List<ItemDataSO> { wood, stone, arrow };

            var recipe = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            recipe.recipeId = "recipe_arrow";
            recipe.ingredients = new[] { wood, stone };
            recipe.resultItem = arrow;
            recipe.resultQuantity = 5;

            var go = Track(new GameObject("CraftInv", typeof(InventoryManager)));
            var inv = go.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // Missing ingredients before adding
            var missing = CombinationSystem.GetMissingIngredients(inv, recipe);
            Assert.AreEqual(2, missing.Count);
            Assert.IsFalse(string.IsNullOrEmpty(missing[0].SourceHint));

            inv.AddItem(wood, 4);
            inv.AddItem(stone, 3);
            Assert.AreEqual(3, CombinationSystem.GetMaxCraftableQuantity(inv, recipe, string.Empty));

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            var results = new List<CombinationResultEvent>();
            EventBus.Subscribe<CombinationResultEvent>(results.Add);
            int crafted = CombinationSystem.TryDirectCraftBatch(inv, recipe, 10, string.Empty, save, out _);
            Assert.AreEqual(3, crafted);
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(15, results[0].Quantity);
            Assert.AreEqual(arrow.itemId, results[0].ResultItemId);
            Assert.AreEqual(15, inv.GetItemCount(arrow));
            Assert.AreEqual(1, inv.GetItemCount(wood));
            Assert.AreEqual(0, inv.GetItemCount(stone));
            Assert.IsTrue(save.discoveredRecipeIds.Contains("recipe_arrow"));

            Assert.IsTrue(CombinationSystem.ToggleFavoriteRecipe(save, "recipe_arrow"));
            Assert.IsTrue(CombinationSystem.IsFavoriteRecipe(save, "recipe_arrow"));
        }

        [Test]
        public void Blacksmith_Upgrades1To10_NeverDestroysOnFailure_EnchantmentsAndCardsPersist()
        {
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            var copperIngot = MakeItem("copper_ingot", "Lingote de Cobre", ItemCategory.Material);
            var ironIngot = MakeItem("iron_ingot", "Lingote de Hierro", ItemCategory.Material);
            var sword = MakeItem("iron_sword", "Espada de Hierro", ItemCategory.Weapon, ItemRarity.Rare, 1, 50);
            sword.bonusATK = 20;
            var card = MakeItem("card_slime", "Carta Slime", ItemCategory.Card, ItemRarity.Uncommon, 99, 10);
            card.cardBonusATK = 5;
            db.items = new List<ItemDataSO> { copperIngot, ironIngot, sword, card };

            var invGo = Track(new GameObject("SmithInv", typeof(InventoryManager)));
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.AddItem(sword, 1);      // slot 0
            inv.AddItem(card, 1);       // slot 1
            inv.AddItem(copperIngot, 10);
            inv.AddItem(ironIngot, 10);

            var eqGo = Track(new GameObject("SmithEq", typeof(EquipmentManager)));
            var eq = eqGo.GetComponent<EquipmentManager>();
            Assert.IsTrue(eq.EquipFromInventoryToSpecificSlot(inv, InventoryContainerType.Backpack, 0, EquipmentSlot.Weapon));
            Assert.IsTrue(eq.TrySocketCard(inv, 1, EquipmentSlot.Weapon));

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.gold = 5000;

            // Guaranteed upgrades +1, +2, +3
            Assert.IsTrue(BlacksmithSystem.TryUpgradeEquippedSlot(EquipmentSlot.Weapon, eq, inv, save, out _, () => 1));
            Assert.IsTrue(BlacksmithSystem.TryUpgradeEquippedSlot(EquipmentSlot.Weapon, eq, inv, save, out _, () => 1));
            Assert.IsTrue(BlacksmithSystem.TryUpgradeEquippedSlot(EquipmentSlot.Weapon, eq, inv, save, out _, () => 1));
            Assert.AreEqual(3, eq.GetEnhancementLevel(EquipmentSlot.Weapon));
            Assert.Greater(eq.GetTotalBonusStats().BonusATK, 20);

            // Forced failure at +4 (92% success rate, roll 100 fails) does NOT destroy sword or downgrade +3
            Assert.IsFalse(BlacksmithSystem.TryUpgradeEquippedSlot(EquipmentSlot.Weapon, eq, inv, save, out _, () => 100));
            Assert.AreEqual(sword, eq.GetEquipped(EquipmentSlot.Weapon));
            Assert.AreEqual(3, eq.GetEnhancementLevel(EquipmentSlot.Weapon));

            // Apply enchantment (LifeSteal 6%) and verify all 8 enchantment labels exist
            Assert.AreEqual(9, Enum.GetValues(typeof(EnchantmentType)).Length); // None + 8 types
            Assert.IsTrue(BlacksmithSystem.TryApplyEnchantment(EquipmentSlot.Weapon, EnchantmentType.LifeSteal, 6f, 200, eq, save, out _));
            Assert.AreEqual(6f, eq.GetTotalBonusStats().LifeStealPercent, 0.01f);

            // Save and reload into fresh EquipmentManager
            eq.SaveToPlayerData(save);
            var eq2Go = Track(new GameObject("SmithEqReload", typeof(EquipmentManager)));
            var eq2 = eq2Go.GetComponent<EquipmentManager>();
            eq2.LoadFromPlayerData(save, db);
            Assert.AreEqual(3, eq2.GetEnhancementLevel(EquipmentSlot.Weapon));
            Assert.AreEqual(6f, eq2.GetTotalBonusStats().LifeStealPercent, 0.01f);
            Assert.AreEqual(5, eq2.GetTotalCardBonuses().cardAtk);

            Assert.IsTrue(eq2.UnequipToInventory(inv, EquipmentSlot.Weapon));
            eq2.SetEnhancementLevel(EquipmentSlot.Weapon, 10);
            eq2.SaveToPlayerData(save);
            eq2.LoadFromPlayerData(save, db);
            Assert.IsNull(eq2.GetEquipped(EquipmentSlot.Weapon));
            Assert.AreEqual(0, eq2.GetEnhancementLevel(EquipmentSlot.Weapon));
            Assert.AreEqual(0f, eq2.GetTotalBonusStats().LifeStealPercent);
        }

        [Test]
        public void Economy_BulkBuySell_AntiArbitrage_RotatingOffers_AndStarterToolRecovery()
        {
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            var pick = MakeItem("wooden_pickaxe", "Pico de Madera", ItemCategory.Tool, ItemRarity.Common, 1, 2);
            var axe = MakeItem("wooden_axe", "Hacha de Madera", ItemCategory.Tool, ItemRarity.Common, 1, 2);
            var potion = MakeItem("hp_potion", "Poción de Vida", ItemCategory.Consumable, ItemRarity.Common, 99, 8);
            db.items = new List<ItemDataSO> { pick, axe, potion };

            var catalog = Track(ScriptableObject.CreateInstance<MerchantCatalogSO>());
            catalog.currencyType = MerchantCurrencyType.Gold;
            catalog.offers = new List<ShopOfferEntry>
            {
                new ShopOfferEntry { item = potion, price = 25, quantity = 1 },
                new ShopOfferEntry { item = pick, price = 15, quantity = 1 }
            };

            Assert.IsTrue(EconomySystem.ValidateCatalogNoArbitrage(catalog, out _));
            Assert.AreEqual(1, EconomySystem.GetRotatingOffers(catalog, 123, 1).Count);

            var invGo = Track(new GameObject("EconInv", typeof(InventoryManager)));
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.gold = 200;

            Assert.IsTrue(EconomySystem.TryBuyQuantity(catalog, 0, 3, inv, save, out _));
            Assert.AreEqual(3, inv.GetItemCount(potion));
            Assert.AreEqual(125, save.gold);

            // Sell 2 potions
            Assert.IsTrue(EconomySystem.TrySellFromSlot(0, 2, inv, save, out _));
            Assert.AreEqual(1, inv.GetItemCount(potion));
            Assert.AreEqual(141, save.gold);

            // Starter tool recovery restores missing wooden_pickaxe & wooden_axe
            Assert.IsTrue(inv.TryRecoverBasicStarterTools(out _));
            Assert.AreEqual(1, inv.GetItemCount(pick));
            Assert.AreEqual(1, inv.GetItemCount(axe));

            // Validate real project MerchantCatalogSO assets have no infinite-money arbitrage
            string[] catGuids = AssetDatabase.FindAssets("t:MerchantCatalogSO", new[] { "Assets/_Project/Data" });
            for (int i = 0; i < catGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(catGuids[i]);
                var realCatalog = AssetDatabase.LoadAssetAtPath<MerchantCatalogSO>(path);
                if (realCatalog == null) continue;
                bool clean = EconomySystem.ValidateCatalogNoArbitrage(realCatalog, out List<string> violations);
                Assert.IsTrue(clean, $"Arbitrage violation in {path}: {string.Join("; ", violations)}");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RecipeRules_IgnoreEmptySlotsAndRejectInvalidInputs(bool ordered)
        {
            var wood = MakeItem("wood", "Madera", ItemCategory.Material);
            var coal = MakeItem("coal", "Carbón", ItemCategory.Material);
            var recipe = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            recipe.recipeId = "craft";
            recipe.ingredients = new[] { wood, null, coal };
            recipe.resultItem = MakeItem("output", "Producto", ItemCategory.Material);
            recipe.isOrderSensitive = ordered;
            var db = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            db.combinationRecipes.Add(recipe);
            var system = new CombinationSystem(db);
            var inputs = new[] { "wood", "coal" };
            Assert.IsTrue(system.Preview(new[] { null, wood, coal }, false, null).IsKnown);
            Assert.AreEqual(!ordered, system.Preview(new[] { coal, wood }, false, null).IsKnown);
            Assert.IsFalse(RecipeDependencyValidator.Analyze(db, inputs).HasIssues);
            recipe.resultQuantity = 0;
            Assert.IsFalse(system.Preview(new[] { wood, coal }, false, null).IsKnown);
            Assert.Contains("craft", RecipeDependencyValidator.Analyze(db, inputs).InvalidRecipes);
            recipe.resultQuantity = 1;
            recipe.ingredients = new[] { wood, null };
            Assert.Contains("craft", RecipeDependencyValidator.Analyze(db, inputs).InvalidRecipes);
            recipe.ingredients = new[] { wood, wood, coal, coal };
            Assert.Contains("craft", RecipeDependencyValidator.Analyze(db, inputs).InvalidRecipes);

            var smelt = Track(ScriptableObject.CreateInstance<SmeltingRecipeSO>());
            smelt.recipeId = "smelt";
            smelt.oreItem = wood;
            smelt.resultItem = recipe.resultItem;
            db.smeltingRecipes.Add(smelt);
            Assert.Contains("smelt", RecipeDependencyValidator.Analyze(db, inputs).InvalidRecipes);
            smelt.coalItem = coal;
            smelt.coalQuantity = 0;
            Assert.Contains("smelt", RecipeDependencyValidator.Analyze(db, inputs).InvalidRecipes);
        }

        [Test]
        public void RecipeDependencyValidator_DetectsSyntheticCyclesAndUnreachable_AndRealDatabaseIsValid()
        {
            var itemA = MakeItem("cycle_a", "Ciclo A", ItemCategory.Material);
            var itemB = MakeItem("cycle_b", "Ciclo B", ItemCategory.Material);
            var missingMat = MakeItem("unobtainable_x", "Inaccesible", ItemCategory.Material);

            var r1 = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            r1.recipeId = "r_cycle_1";
            r1.ingredients = new[] { itemB, itemB };
            r1.resultItem = itemA;

            var r2 = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            r2.recipeId = "r_cycle_2";
            r2.ingredients = new[] { itemA, itemA };
            r2.resultItem = itemB;

            var r3 = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            r3.recipeId = "r_unreach";
            r3.ingredients = new[] { missingMat, missingMat };
            r3.resultItem = MakeItem("out_c", "Out C", ItemCategory.Material);

            var badDb = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            badDb.combinationRecipes = new List<CombinationRecipeSO> { r1, r2, r3 };

            RecipeAuditReport badReport = RecipeDependencyValidator.Analyze(badDb, new[] { "wood", "stone" });
            Assert.IsTrue(badReport.HasIssues);
            Assert.GreaterOrEqual(badReport.CircularRecipeIds.Count, 2);
            Assert.IsTrue(badReport.UnreachableRecipes.Contains("r_unreach"));

            // Real RecipeDatabaseSO check: zero circular or invalid recipes
            string[] dbGuids = AssetDatabase.FindAssets("t:RecipeDatabaseSO", new[] { "Assets/_Project/Data" });
            Assert.Greater(dbGuids.Length, 0);
            var realDb = AssetDatabase.LoadAssetAtPath<RecipeDatabaseSO>(AssetDatabase.GUIDToAssetPath(dbGuids[0]));
            Assert.IsNotNull(realDb);
            RecipeAuditReport realReport = RecipeDependencyValidator.Analyze(realDb, new[]
            {
                "wood", "stone", "herb", "gelatin", "copper_ore", "iron_ore", "silver_ore", "gold_ore", "obsidian_ore",
                "coal", "bone", "crystal", "mushroom_cap", "ice_shard", "lava_core"
            });
            Assert.IsEmpty(realReport.CircularRecipeIds);
            Assert.IsEmpty(realReport.InvalidRecipes);
        }
    }
}
