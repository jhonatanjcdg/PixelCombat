using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelFrontier.Pets;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Core.CloudSave;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.Quests;
using PixelFrontier.UI;
using PixelFrontier.World;
using UnityEditor;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase1StabilityIntegrityTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();
        private readonly List<string> _tempDirs = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            Time.timeScale = 1f;
            CoopRuntimeBridge.ClearSession();
            CreativeItemsUI.TestOverrideCreativeAllowed = null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _toDestroy.Count - 1; i >= 0; i--)
            {
                if (_toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(_toDestroy[i]);
            }
            _toDestroy.Clear();

            for (int i = 0; i < _tempDirs.Count; i++)
            {
                if (Directory.Exists(_tempDirs[i]))
                {
                    try { Directory.Delete(_tempDirs[i], true); } catch { }
                }
            }
            _tempDirs.Clear();

            EventBus.ClearAll();
            Time.timeScale = 1f;
            CoopRuntimeBridge.ClearSession();
            CreativeItemsUI.TestOverrideCreativeAllowed = null;
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        private string CreateTempSaveDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "PF_Phase1Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            _tempDirs.Add(dir);
            return dir;
        }

        private ItemDataSO MakeItem(string id, string displayName, ItemCategory cat = ItemCategory.Material, int maxStack = 99)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            item.itemId = id;
            item.displayName = displayName;
            item.category = cat;
            item.maxStack = maxStack;
            item.sellPrice = 5;
            return item;
        }

        private InventoryManager CreateTestInventory(out ItemDatabaseSO db, params ItemDataSO[] items)
        {
            db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(items);
            db.RebuildLookup();
            var go = Track(new GameObject("TestInventory"));
            go.SetActive(false);
            var inv = go.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            return inv;
        }

        private void FillBackpackWithFiller(InventoryManager inv, ItemDataSO filler, int slotsToFill = InventoryManager.BackpackSize)
        {
            for (int i = 0; i < slotsToFill; i++)
            {
                inv.SetSlotDirect(InventoryContainerType.Backpack, i, filler, 1);
            }
        }

        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private static T Data<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/" + path + ".asset");
            Assert.IsNotNull(asset, path);
            return asset;
        }

        [Test]
        public void PetAttack_KeepsAggroOnOwner_FeedingRefreshesPassiveAndAegisMitigates()
        {
            var stats = Track(new GameObject("Owner")).AddComponent<PlayerStats>();
            stats.InitializeVitals();
            var hatchery = Track(new GameObject("Hatchery")).AddComponent<PetHatchery>();
            hatchery.InitializeForTests(Data<PetDatabaseSO>("PetDatabase"));
            var save = PlayerSaveData.CreateDefault();
            save.activePetId = "pet_slime";
            save.ownedPets.Add(new PetSaveData { petId = save.activePetId, level = 1 });
            hatchery.LoadFromPlayerData(save);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pets/PetCompanion.prefab");
            var pet = Track(UnityEngine.Object.Instantiate(prefab)).GetComponent<PetController>();
            stats.transform.position = new Vector3(-1150, 400, 0);
            pet.InitializeForTests(stats.transform, stats, hatchery);
            typeof(PetController).GetMethod("OnEnable", PrivateInstance).Invoke(pet, null);

            var enemy = Track(new GameObject("Target", typeof(BoxCollider2D))).AddComponent<EnemyAI>();
            enemy.gameObject.layer = LayerMask.NameToLayer("Enemy");
            enemy.transform.position = stats.transform.position + Vector3.right;
            enemy.ApplyZoneDifficultyMultiplier(0);
            Physics2D.SyncTransforms();
            int hp = enemy.CurrentHP;
            typeof(PetController).GetMethod("TryAutoAttack", PrivateInstance).Invoke(pet,
                new object[] { hatchery.GetActivePetData(), hatchery.GetActivePetState() });
            Assert.Less(enemy.CurrentHP, hp);
            enemy.AlertFromAlly(pet.transform);
            Assert.AreSame(stats.transform, typeof(EnemyAI).GetField("_playerTransform", PrivateInstance).GetValue(enemy));
            Assert.AreSame(stats, typeof(EnemyAI).GetField("_playerDamageable", PrivateInstance).GetValue(enemy));

            int defense = stats.Defense;
            int updates = 0;
            EventBus.Subscribe<HatcheryUpdatedEvent>(_ => updates++);
            Assert.IsTrue(hatchery.FeedPet("pet_slime", 0, 100));
            Assert.AreEqual(1, updates);
            Assert.Greater(stats.Defense, defense);
            stats.ApplyDirectDamage(15);
            int before = stats.CurrentHP;
            Assert.IsTrue(pet.TryCastActiveSkill());
            Assert.AreEqual(before, stats.CurrentHP);
            Assert.Greater((float)typeof(PlayerStats).GetField("_tempDamageReduction", PrivateInstance).GetValue(stats), 0.30f);
            Assert.AreEqual(5f, typeof(PlayerStats).GetField("_tempDefBuffTimer", PrivateInstance).GetValue(stats));
        }

        [TestCase("bow_wood", ProjectileVisualType.Arrow, ElementType.Physical)]
        [TestCase("staff_fire", ProjectileVisualType.Fireball, ElementType.Fire)]
        public void ChargedRangedWeapon_FiresProjectile(string id, ProjectileVisualType visual, ElementType element)
        {
            var weapon = Data<ItemDataSO>("Items/Item_" + id);
            var inventory = CreateTestInventory(out _, weapon);
            inventory.AddItem(weapon, 1);
            var player = Track(new GameObject("Ranged", typeof(PlayerStats), typeof(PlayerCombat)));
            player.GetComponent<PlayerStats>().InitializeVitals();
            var combat = player.GetComponent<PlayerCombat>();
            combat.InitializeForTests(inventory);
            Assert.IsTrue(combat.ExecuteChargedAttack());
            var shot = combat.LastFiredProjectile;
            Assert.IsNotNull(shot);
            Track(shot.gameObject);
            Assert.AreEqual(visual, shot.VisualType);
            Assert.AreEqual(element, shot.Element);
            shot.OnReturnToPool();
        }

        [TestCase(ElementType.Ice, ElementType.Fire, ElementalReactionType.ThermalShock)]
        [TestCase(ElementType.Ice, ElementType.Lightning, ElementalReactionType.Superconduct)]
        [TestCase(ElementType.Poison, ElementType.Fire, ElementalReactionType.ToxicCombustion)]
        public void ProjectileHit_ReactsWithPreviousElement(ElementType first, ElementType second, ElementalReactionType expected)
        {
            var target = Track(new GameObject("Target")).AddComponent<BossAI>();
            target.InitializeForTests(1000);
            target.transform.position = new Vector3(-1200, 510, 0);
            var hurtbox = new GameObject("Hurtbox", typeof(BoxCollider2D));
            hurtbox.transform.SetParent(target.transform, false);
            Physics2D.SyncTransforms();
            var shot = Track(new GameObject("Shot", typeof(SpriteRenderer))).AddComponent<PlayerProjectile>();
            var advance = typeof(PlayerProjectile).GetMethod("AdvanceUntilHit", PrivateInstance);
            foreach (var element in new[] { first, second })
            {
                shot.Launch(target.transform.position - Vector3.right * 2, Vector2.right, 10, 20, 0,
                    ProjectileVisualType.ArcaneOrb, default, null, false, false, false, element);
                try { Assert.IsTrue((bool)advance.Invoke(shot, new object[] { Vector3.right * 4 })); }
                finally { shot.OnReturnToPool(); }
            }
            Assert.AreEqual(expected, target.LastReaction);
        }

        [Test]
        public void Enchantments_ApplyToManaCriticalBossHitsLifeStealResistanceAndFinalDamage()
        {
            var player = Track(new GameObject("Enchanted")).AddComponent<PlayerStats>();
            player.InitializeVitals();
            player.ApplyEnchantmentBonuses(10, 100, 50, 3, 50, 50, 0);
            Assert.IsTrue(player.TrySpendMana(10));
            typeof(PlayerStats).GetMethod("TickManaRegen", PrivateInstance).Invoke(player, new object[] { 2f });
            Assert.AreEqual(player.MaxMP - 4, player.CurrentMP);

            player.ApplyDirectDamage(60);
            int before = player.CurrentHP;
            var boss = Track(new GameObject("Boss")).AddComponent<BossAI>();
            boss.InitializeForTests(1000);
            var hit = boss.TakeDamage(new DamageInfo(100, 1, 0, 0, player.gameObject));
            Assert.IsTrue(hit.IsCritical);
            Assert.That(hit.FinalDamage, Is.InRange(270, 325)); // 2x critical, 1.5x boss, ±8% variance
            Assert.AreEqual(1000 - boss.CurrentHP, hit.FinalDamage);
            Assert.AreEqual(before + Mathf.RoundToInt(hit.FinalDamage * 0.1f), player.CurrentHP);

            player.SetBlocking(true);
            before = player.CurrentHP;
            var blocked = player.TakeDamage(new DamageInfo(80, 1, 0, 0, null, element: ElementType.Fire));
            Assert.That(blocked.FinalDamage, Is.InRange(1, 28));
            Assert.AreEqual(before - player.CurrentHP, blocked.FinalDamage);
        }

        [Test]
        public void FirstSurvivalNight_GrantsSurvivalBookThroughQuest()
        {
            var quest = Data<QuestDataSO>("Quests/quest_5_survive_night");
            var inventory = CreateTestInventory(out _, quest.rewardItems);
            var quests = Track(new GameObject("Quests")).AddComponent<QuestManager>();
            quests.InitializeForTests(new[] { quest });
            EventBus.Publish(new TrapPlacedEvent("spike_trap"));
            EventBus.Publish(new TrapPlacedEvent("wood_wall"));
            EventBus.Publish(new SurvivalNightCompletedEvent(1));
            Assert.IsTrue(quests.TryCompleteCurrentQuest(inventory));
            Assert.AreEqual(1, inventory.GetItemCount("survival_book"));
        }

        [Test]
        public void BossPrefabs_HaveMatchingEnemyDataAndStats()
        {
            var bosses = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Enemies" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)).GetComponent<BossAI>())
                .Where(b => b != null).ToArray();
            Assert.AreEqual(7, bosses.Length);
            foreach (var boss in bosses)
            {
                Assert.IsNotNull(boss.EnemyData, boss.name);
                Assert.AreSame(boss.gameObject, boss.EnemyData.prefab, boss.name);
                Assert.AreEqual(boss.EnemyData.maxHP, boss.EffectiveMaxHP, boss.name);
                Assert.AreEqual(boss.EnemyData.defense, boss.Defense, boss.name);
            }
        }

        [TestCase("snow", DamageCalculator.Psg2Boost1Threshold)]
        [TestCase("ruins", DamageCalculator.Psg2Boost2Threshold)]
        [TestCase("inferno", DamageCalculator.Psg2Boost2Threshold)]
        public void LateBiomeEnemies_OvercomeDefenseAtMedianRoll(string biome, int defense)
        {
            var world = Data<WorldConfigSO>("Worlds/world_" + biome + "_exp");
            foreach (var enemy in world.enemyPool.Append(world.bossPrefab.GetComponent<BossAI>().EnemyData))
            {
                Assert.Greater(enemy.attackDamage, defense, enemy.enemyId);
                Assert.Greater(DamageCalculator.CalculatePsg2Deterministic(enemy.attackDamage, defense, 1f, 0.5f, 1f).Damage, 1, enemy.enemyId);
            }
        }

        [Test]
        public void ProductionItemGraph_AllItemsReachableThroughPlayableSources()
        {
            var all = Data<ItemDatabaseSO>("ItemDatabase").items;
            var recipes = Data<RecipeDatabaseSO>("RecipeDatabase");
            var available = new HashSet<string>();
            void Add(ItemDataSO item) { if (item != null) available.Add(item.itemId); }
            void Pickup(GameObject go) { if (go != null) available.Add(go.GetComponent<PickupItem>().ItemId); }
            void Shop(string name)
            {
                foreach (var offer in Data<MerchantCatalogSO>("Catalog_" + name).offers.Take(9)) Add(offer.item);
            }
            Shop("GeneralGold");
            Shop("SurvivalTokens");
            foreach (var id in new[] { "grasslands_exp", "mushroom_exp", "darklands_exp", "snow_exp", "ruins_exp", "inferno_exp", "grasslands_survival" })
            {
                var world = Data<WorldConfigSO>("Worlds/world_" + id);
                var boss = world.bossPrefab.GetComponent<BossAI>();
                Pickup(new SerializedObject(boss).FindProperty("rareDropPrefab").objectReferenceValue as GameObject);
                foreach (var enemy in world.enemyPool.Append(boss.EnemyData))
                {
                    Add(enemy.dropItem);
                    if (enemy.eggDropChance > 0) Pickup(enemy.eggPickupPrefab);
                }
                foreach (var node in world.resourcePool)
                    Pickup(new SerializedObject(node.GetComponent<ResourceNode>()).FindProperty("pickupPrefab").objectReferenceValue as GameObject);
            }
            foreach (var item in Data<QuestDataSO>("Quests/quest_5_survive_night").rewardItems) Add(item);
            var chests = Data<TownChestLootConfigSO>("TownChestLootConfig");
            void Chest(ItemDataSO key, ChestLootEntry[] entries)
            {
                if (key == null || !available.Contains(key.itemId)) return;
                foreach (var entry in entries)
                    if (entry.weight > 0 && entry.quantity > 0) Add(entry.item);
            }
            int previous;
            do
            {
                previous = available.Count;
                if (available.Contains("wall_breaker_hammer")) Shop("SecretRare");
                Chest(chests.silverKeyItem, chests.silverTable);
                Chest(chests.goldKeyItem, chests.goldTable);
                Chest(chests.masterKeyItem, chests.masterTable);
                foreach (var r in recipes.smeltingRecipes)
                    if (available.Contains(r.oreItem.itemId) && available.Contains(r.coalItem.itemId)
                        && r.oreQuantity > 0 && r.coalQuantity > 0 && r.resultQuantity > 0) Add(r.resultItem);
                foreach (var r in recipes.combinationRecipes)
                {
                    if (!string.IsNullOrEmpty(r.requiredBookId) &&
                        !all.Any(i => available.Contains(i.itemId) && i.unlockedBookId == r.requiredBookId)) continue;
                    var inputs = r.ingredients.Where(i => i != null).ToArray();
                    if (inputs.Length >= 2 && inputs.Length <= 3 && r.resultQuantity > 0 &&
                        inputs.All(i => available.Contains(i.itemId))) Add(r.resultItem);
                }
            } while (previous != available.Count);
            var missing = all.Where(i => !available.Contains(i.itemId)).Select(i => i.itemId).ToArray();
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void CombinationSales_NeverExceedTripleTheInputValue()
        {
            foreach (var recipe in Data<RecipeDatabaseSO>("RecipeDatabase").combinationRecipes)
            {
                long cost = recipe.ingredients.Where(i => i != null).Sum(i => (long)i.sellPrice);
                Assert.LessOrEqual((long)recipe.resultItem.sellPrice * recipe.resultQuantity, 3 * cost, recipe.recipeId);
            }
        }

        [Test]
        public void Smelting_ClaimRemovesBeforeNotification_AndBlocksNestedClaims()
        {
            var ingot = MakeItem("ingot", "Lingote");
            var inv = CreateTestInventory(out var db, ingot);
            var save = PlayerSaveData.CreateDefault();
            save.pendingSmeltRewards.Add(new InventorySlotSaveData { itemId = ingot.itemId, quantity = 2 });
            save.pendingSmeltRewards.Add(new InventorySlotSaveData { itemId = ingot.itemId, quantity = 3 });
            var furnace = Track(new GameObject("Furnace")).AddComponent<SmeltingSystem>();
            furnace.LoadFromPlayerData(save, db);

            int nested = 0;
            var remaining = new List<int>();
            EventBus.Subscribe<InventoryChangedEvent>(_ =>
            {
                remaining.Add(furnace.PendingRewards.Count);
                if (remaining.Count == 1) nested = furnace.TryClaimPendingRewards(inv);
            });

            Assert.AreEqual(5, furnace.TryClaimPendingRewards(inv));
            Assert.AreEqual(0, nested);
            CollectionAssert.AreEqual(new[] { 1, 0 }, remaining);
            Assert.AreEqual(0, furnace.TryClaimPendingRewards(inv));
            Assert.AreEqual(5, inv.GetItemCount(ingot));
            furnace.SaveToPlayerData(save);
            Assert.IsEmpty(save.pendingSmeltRewards);
        }

        [Test]
        public void Smelting_UpgradesNeverReimportPendingRewards_AndPublishNewBalance()
        {
            var stone = MakeItem("stone", "Piedra");
            var copper = MakeItem("copper_ingot", "Cobre");
            var iron = MakeItem("iron_ingot", "Hierro");
            var inv = CreateTestInventory(out var db, stone, copper, iron);
            FillBackpackWithFiller(inv, stone);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, stone, 11);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, copper, 7);
            var save = PlayerSaveData.CreateDefault();
            save.gold = 400;
            save.pendingSmeltRewards.Add(new InventorySlotSaveData { itemId = iron.itemId, quantity = 2 });
            var furnace = Track(new GameObject("Furnace")).AddComponent<SmeltingSystem>();
            furnace.LoadFromPlayerData(save, db);
            var balances = new List<int>();
            EventBus.Subscribe<EconomyChangedEvent>(e => balances.Add(e.Gold));

            for (int level = 2; level <= 3; level++)
            {
                Assert.IsTrue(furnace.TryUpgradeSmelter(save, inv, out string message), message);
                Assert.AreEqual(level, furnace.SmelterLevel);
                Assert.AreEqual(1, furnace.PendingRewards.Count);
                Assert.AreEqual(1, save.pendingSmeltRewards.Count);
            }
            CollectionAssert.AreEqual(new[] { 280, 0 }, balances);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 2, null, 0);
            furnace.TryClaimPendingRewards(inv);
            Assert.AreEqual(2, inv.GetItemCount(iron));
        }

        [Test]
        public void Smelting_SharedFuelAndOre_ConsumesBothCostsAtomically()
        {
            var fuel = MakeItem("fuel", "Carbón");
            var inv = CreateTestInventory(out _, fuel);
            var recipe = Track(ScriptableObject.CreateInstance<SmeltingRecipeSO>());
            recipe.oreItem = recipe.coalItem = fuel;
            recipe.oreQuantity = 5;
            recipe.coalQuantity = 1;
            recipe.resultItem = MakeItem("ingot", "Lingote");
            var furnace = Track(new GameObject("Furnace")).AddComponent<SmeltingSystem>();
            inv.AddItem(fuel, 5);
            int events = 0;
            EventBus.Subscribe<InventoryChangedEvent>(_ => events++);
            Assert.IsFalse(furnace.CanStartSmelt(recipe, inv));
            Assert.IsFalse(furnace.StartSmelt(recipe, inv));
            Assert.AreEqual(0, events);
            Assert.AreEqual(5, inv.GetItemCount(fuel));
            inv.AddItem(fuel, 1);
            events = 0;
            Assert.IsTrue(furnace.CanStartSmelt(recipe, inv));
            Assert.IsTrue(furnace.StartSmelt(recipe, inv));
            Assert.AreEqual(1, events);
            Assert.AreEqual(0, inv.GetItemCount(fuel));
        }

        [TestCase(0)]
        [TestCase(2)]
        public void DeleteLastCharacter_StaysEmptyAfterSaveAndReload(int slot)
        {
            var gm = Track(new GameObject("SaveTest")).AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());
            Assert.IsTrue(gm.CreateCharacterInSlot(slot, "Test", "Mystic").Success);
            gm.CurrentSaveData.gold = 123;
            gm.CurrentSaveData.level = 8;
            Assert.IsTrue(gm.DeleteCharacterSlot(slot));
            Assert.IsFalse(gm.HasCommittedProgress);
            Assert.IsFalse(gm.CurrentSaveData.HasAnyCreatedCharacter());
            Assert.IsTrue(gm.SaveGame().Success);
            Assert.IsTrue(gm.LoadGame().Success);
            Assert.IsFalse(gm.HasCommittedProgress);
            Assert.IsFalse(gm.CurrentSaveData.HasAnyCreatedCharacter());
            Assert.IsEmpty(gm.CurrentSaveData.inventory);
            Assert.AreEqual(1, gm.CurrentSaveData.level);
            Assert.AreEqual(123, gm.CurrentSaveData.gold);
        }

        [TestCase(int.MaxValue, 1, 2)]
        [TestCase(1, 1431655766, 3)] // Wrapped quantity would be two.
        public void BulkPurchase_RejectsOverflowWithoutMutation(int price, int quantity, int bundles)
        {
            var item = MakeItem("wood", "Madera");
            var inv = CreateTestInventory(out _, item);
            var catalog = Track(ScriptableObject.CreateInstance<MerchantCatalogSO>());
            catalog.offers.Add(new ShopOfferEntry { item = item, price = price, quantity = quantity });
            var save = PlayerSaveData.CreateDefault();
            save.gold = 100;
            Assert.IsFalse(EconomySystem.TryBuyQuantity(catalog, 0, bundles, inv, save, out _));
            Assert.AreEqual(100, save.gold);
            Assert.AreEqual(0, inv.GetItemCount(item));
        }

        [Test]
        public void QuickSell_ProtectsLockedStackAndOnlyReportsPaidGold()
        {
            var item = MakeItem("wood", "Madera");
            var inv = CreateTestInventory(out _, item);
            var save = PlayerSaveData.CreateDefault();
            inv.AddItem(item, 3);
            var balances = new List<int>();
            EventBus.Subscribe<EconomyChangedEvent>(e => balances.Add(e.Gold));
            Assert.IsTrue(inv.ToggleItemLocked(item.itemId));
            Assert.IsFalse(inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, 0, save, out int earned, out _, out _));
            Assert.AreEqual(0, earned);
            Assert.AreEqual(3, inv.GetItemCount(item));
            inv.ToggleItemLocked(item.itemId);
            Assert.IsFalse(inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, 0, null, out earned, out _, out _));
            Assert.AreEqual(0, earned);
            Assert.IsEmpty(balances);
            Assert.IsTrue(inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, 0, save, out earned, out _, out _));
            Assert.AreEqual(6, earned);
            CollectionAssert.AreEqual(new[] { 6 }, balances);
        }

        [Test]
        public void LegacyBackpack_PreservesPartialOverflowUntilVaultHasSpace()
        {
            var item = MakeItem("wood", "Madera", maxStack: 10);
            var inv = CreateTestInventory(out _, item);
            var save = PlayerSaveData.CreateDefault();
            for (int i = 0; i < InventoryManager.BackpackSize; i++) save.inventory.Add(default);
            save.inventory.Add(new InventorySlotSaveData { itemId = item.itemId, quantity = 7 });
            for (int i = 0; i < inv.UnlockedStorageSlots; i++)
                save.storageVault.Add(new InventorySlotSaveData { itemId = item.itemId, quantity = i == 0 ? 8 : 10 });

            inv.LoadFromPlayerData(save);
            inv.SaveToPlayerData(save);
            Assert.AreEqual(10, save.storageVault[0].quantity);
            Assert.AreEqual(5, save.inventory[InventoryManager.BackpackSize].quantity);
            inv.LoadFromPlayerData(save);
            inv.SetSlotDirect(InventoryContainerType.StorageVault, 1, null, 0);
            inv.SaveToPlayerData(save);
            inv.LoadFromPlayerData(save);
            inv.SaveToPlayerData(save);
            Assert.AreEqual(InventoryManager.BackpackSize, save.inventory.Count);
            Assert.AreEqual(5, save.storageVault[1].quantity);
        }

        [Test]
        public void Shop_SellUsesLowestGoldUnitPriceAcrossBundles()
        {
            var item = MakeItem("wood", "Madera");
            var inv = CreateTestInventory(out _, item);
            var gm = Track(new GameObject("SaveTest")).AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());
            var catalog = Track(ScriptableObject.CreateInstance<MerchantCatalogSO>());
            catalog.offers.Add(new ShopOfferEntry { item = item, price = 20, quantity = 1 });
            catalog.offers.Add(new ShopOfferEntry { item = item, price = 12, quantity = 3 });
            var shop = Track(new GameObject("Shop")).AddComponent<ShopUI>();
            shop.OpenWithCatalog(catalog);
            inv.AddItem(item, 2);
            Assert.IsTrue(shop.SellSlotQuantity(0, 2));
            Assert.AreEqual(4, gm.CurrentSaveData.gold);
        }

        [Test]
        public void Footstep_UsesClipVolumeWithoutAttenuatingThePooledSource()
        {
            var audio = Track(new GameObject("Footsteps")).AddComponent<AudioManager>();
            audio.InitializeForTests(sfxVol: 0.5f);
            var clip = Track(AudioClip.Create("Step", 441, 1, 44100, false));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(AudioManager).GetField("sfxPickup", flags).SetValue(audio, clip);
            var pool = (AudioSource[])typeof(AudioManager).GetField("_sfxPool", flags).GetValue(audio);
            pool[0].volume = 0.5f;
            audio.PlayFootstep(FootstepSurfaceType.Stone);
            Assert.AreEqual(1f, pool[0].volume, 0.0001f);
            Assert.Greater(pool[0].pitch, 1f);
        }

        [Test]
        public void InventoryTransaction_FullBackpackBlocks_FreeingLastIngredientSlotSucceeds()
        {
            var wood = MakeItem("wood", "Madera");
            var stone = MakeItem("stone", "Piedra");
            var wall = MakeItem("wood_wall", "Muro de Madera", ItemCategory.Trap);
            var filler = MakeItem("filler", "Relleno", ItemCategory.Weapon, maxStack: 1);
            var inv = CreateTestInventory(out _, wood, stone, wall, filler);

            // Fill 23 slots with unstackable filler + 1 slot with 1 wood + 1 slot with 1 stone = 25/25 full.
            FillBackpackWithFiller(inv, filler, 23);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 23, wood, 1);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, stone, 1);

            // If we craft wall (consumes 1 wood + 1 stone, freeing 2 slots, adds 1 wall), transaction fits!
            var recipe = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            recipe.recipeId = "r_wall";
            recipe.ingredients = new[] { wood, stone };
            recipe.resultItem = wall;
            recipe.resultQuantity = 1;
            recipe.baseSuccessRate = 100;

            var db = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            db.combinationRecipes.Add(recipe);
            var combo = new CombinationSystem(db);

            var okFreeSlot = combo.TryDirectCraft(inv, recipe);
            Assert.IsTrue(okFreeSlot.Success, "Consuming the last unit of an ingredient frees a slot for the output.");
            Assert.AreEqual(1, inv.GetItemCount(wall));
            Assert.AreEqual(0, inv.GetItemCount(wood));
            Assert.AreEqual(0, inv.GetItemCount(stone));

            // Now keep 2 wood and 2 stone in slots 23 & 24 (consuming 1 each leaves both stacks >= 1, so NO slot freed)
            inv.ClearAllContainers();
            FillBackpackWithFiller(inv, filler, 23);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 23, wood, 2);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, stone, 2);

            var blocked = combo.TryDirectCraft(inv, recipe);
            Assert.IsFalse(blocked.Executed);
            Assert.IsFalse(blocked.Success);
            Assert.AreEqual(2, inv.GetItemCount(wood), "Wood must NOT be consumed when output does not fit.");
            Assert.AreEqual(2, inv.GetItemCount(stone), "Stone must NOT be consumed when output does not fit.");
            Assert.AreEqual(0, inv.GetItemCount(wall));
        }

        [Test]
        public void Shop_Quest_TownChest_Smelter_Equipment_SecretChest_And_Pickup_ProtectFullBackpack()
        {
            var filler = MakeItem("filler", "Relleno", ItemCategory.Weapon, maxStack: 1);
            var potion = MakeItem("potion", "Poción", ItemCategory.Consumable, maxStack: 1);
            var key = MakeItem("silver_key", "Llave de Plata", ItemCategory.Key, maxStack: 10);
            var rewardSword = MakeItem("copper_sword", "Espada de Cobre", ItemCategory.Weapon, maxStack: 1);
            var ingot = MakeItem("copper_ingot", "Lingote de Cobre", ItemCategory.Material, maxStack: 99);
            var ore = MakeItem("copper_ore", "Mena de Cobre");
            var coal = MakeItem("coal", "Carbón");
            var card = MakeItem("card_atk", "Carta ATK", ItemCategory.Card, maxStack: 10);

            var inv = CreateTestInventory(out ItemDatabaseSO itemDb, filler, potion, key, rewardSword, ingot, ore, coal, card);

            // Setup isolated GameManager with temp save dir
            var gmGo = Track(new GameObject("TestGM"));
            gmGo.SetActive(false);
            var gm = gmGo.AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());
            gm.CurrentSaveData.gold = 200;
            gm.CurrentSaveData.gems = 0;

            // Fill all 25 slots
            FillBackpackWithFiller(inv, filler, 25);

            // 1. ShopUI: BuyOffer must NOT deduct gold when backpack is full
            var catalog = Track(ScriptableObject.CreateInstance<MerchantCatalogSO>());
            catalog.currencyType = MerchantCurrencyType.Gold;
            catalog.offers.Add(new ShopOfferEntry { item = potion, price = 25, quantity = 1 });
            var shopGo = Track(new GameObject("TestShop"));
            shopGo.SetActive(false);
            var shop = shopGo.AddComponent<ShopUI>();
            shop.OpenWithCatalog(catalog);
            typeof(ShopUI).GetMethod("BuyOffer", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(shop, new object[] { 0 });
            Assert.AreEqual(200, gm.CurrentSaveData.gold, "Shop must not charge gold when backpack is full.");
            Assert.AreEqual(0, inv.GetItemCount(potion));

            // 2. QuestManager: full backpack must NOT complete quest or grant gold
            var q1 = Track(ScriptableObject.CreateInstance<QuestDataSO>());
            q1.questId = "q_test_full";
            q1.objectiveType = QuestObjectiveType.ArenaBaptism;
            q1.rewardItems = new[] { rewardSword };
            q1.rewardQuantities = new[] { 1 };
            q1.rewardGold = 120;
            var qmGo = Track(new GameObject("TestQM"));
            qmGo.SetActive(false);
            var qm = qmGo.AddComponent<QuestManager>();
            qm.InitializeForTests(new[] { q1 });
            EventBus.Publish(new ArenaTimerChangedEvent(0f, true, true, "world_grasslands_arena", GameModeType.Arena));
            Assert.IsTrue(qm.AreObjectivesReady(q1, inv));
            Assert.IsFalse(qm.TryCompleteCurrentQuest(inv), "Quest must stay pending when rewards don't fit.");
            Assert.AreEqual(200, gm.CurrentSaveData.gold);
            Assert.IsFalse(qm.IsQuestCompleted("q_test_full"));

            // 3. TownChestSystem: full backpack must NOT consume key
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, key, 2); // 2 keys -> consuming 1 does NOT free slot
            var lootCfg = Track(ScriptableObject.CreateInstance<TownChestLootConfigSO>());
            lootCfg.silverKeyItem = key;
            lootCfg.silverTable = new[] { new ChestLootEntry { item = rewardSword, quantity = 1, weight = 1f } };
            var chestSys = new TownChestSystem(lootCfg);
            Assert.IsFalse(chestSys.TryOpenChestDeterministic(ChestTier.Silver, inv, 0.1f, out _, out _, out _));
            Assert.AreEqual(2, inv.GetItemCount(key), "TownChest must not consume key when reward doesn't fit.");

            // 4. SmeltingSystem: holds pending reward if backpack is full, delivers when slot freed
            var smeltRecipe = Track(ScriptableObject.CreateInstance<SmeltingRecipeSO>());
            smeltRecipe.recipeId = "smelt_copper";
            smeltRecipe.oreItem = ore;
            smeltRecipe.oreQuantity = 1;
            smeltRecipe.coalItem = coal;
            smeltRecipe.coalQuantity = 1;
            smeltRecipe.resultItem = ingot;
            smeltRecipe.resultQuantity = 1;
            smeltRecipe.smeltDurationSeconds = 1f;
            var rDb = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            rDb.smeltingRecipes.Add(smeltRecipe);
            var smeltGo = Track(new GameObject("TestSmelter"));
            smeltGo.SetActive(false);
            var smelter = smeltGo.AddComponent<SmeltingSystem>();
            smelter.InitializeForTests(rDb, 1);

            inv.SetSlotDirect(InventoryContainerType.Backpack, 22, ore, 2);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 23, coal, 2);
            Assert.IsTrue(smelter.StartSmelt(smeltRecipe, inv));
            smelter.Tick(2f, inv);
            Assert.AreEqual(1, smelter.PendingRewards.Count, "Smelter should hold ingot in PendingRewards when backpack is full.");
            Assert.AreEqual(0, inv.GetItemCount(ingot));

            // Free 1 slot and claim pending reward
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, null, 0);
            int claimed = smelter.TryClaimPendingRewards(inv);
            Assert.AreEqual(1, claimed);
            Assert.AreEqual(1, inv.GetItemCount(ingot));
            Assert.AreEqual(0, smelter.PendingRewards.Count);

            // 5. EquipmentManager: unequipping weapon with socketed card when backpack has only 1 free slot (needs 2) must fail safely
            FillBackpackWithFiller(inv, filler, 24);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, rewardSword, 1);
            var eqGo = Track(new GameObject("TestEq"));
            eqGo.SetActive(false);
            var eq = eqGo.AddComponent<EquipmentManager>();
            Assert.IsTrue(eq.EquipFromInventoryToSpecificSlot(inv, InventoryContainerType.Backpack, 24, EquipmentSlot.Weapon));
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, card, 1);
            Assert.IsTrue(eq.TrySocketCard(inv, 24, EquipmentSlot.Weapon));
            inv.SetSlotDirect(InventoryContainerType.Backpack, 24, filler, 1);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 23, null, 0); // only 1 free slot, need 2 (sword + card)
            Assert.IsFalse(eq.UnequipToInventory(inv, EquipmentSlot.Weapon), "Must not unequip when weapon + cards don't fit.");
            Assert.AreEqual(rewardSword, eq.GetEquipped(EquipmentSlot.Weapon));
            Assert.AreEqual(1, eq.GetSocketedCards(EquipmentSlot.Weapon).Count);

            // 6. SecretTreasureChest: must remain closed when backpack is full
            FillBackpackWithFiller(inv, filler, 25);
            var secretGo = Track(new GameObject("SecretChest"));
            var secret = secretGo.AddComponent<SecretTreasureChest>();
            secret.Configure(new[] { rewardSword }, new[] { 1 });
            secret.Interact(null);
            Assert.IsFalse(gm.CurrentSaveData.secretChestOpened, "Secret chest must not open when backpack is full.");
            Assert.AreEqual(200, gm.CurrentSaveData.gold);

            // 7. PickupItem: stays in world when backpack is full
            var pickup = PickupItem.SpawnDynamicDrop(rewardSword, 1, Vector3.zero, Vector2.zero, isLocalDropper: false);
            Track(pickup.gameObject);
            typeof(PickupItem).GetMethod("Collect", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(pickup, null);
            Assert.IsTrue(pickup != null && pickup.gameObject.activeSelf, "Pickup must remain in world when backpack is full.");
            Assert.AreEqual(0, inv.GetItemCount(rewardSword));
        }

        [Test]
        public void BooksAndInvisibleRecipes_NormalizeIdsAndShowAll25WeaponsAndTools()
        {
            Assert.AreEqual("book_1", CombinationSystem.NormalizeBookId("combo_book_1"));
            Assert.AreEqual("book_2", CombinationSystem.NormalizeBookId("combo_book_2"));
            Assert.AreEqual("book_1", CombinationSystem.NormalizeBookId("BOOK_1"));

            var recipeDb = AssetDatabase.LoadAssetAtPath<RecipeDatabaseSO>("Assets/_Project/Data/RecipeDatabase.asset");
            Assert.IsNotNull(recipeDb, "RecipeDatabase.asset must exist.");
            Assert.GreaterOrEqual(recipeDb.combinationRecipes.Count, 58);

            var inv = CreateTestInventory(out _);
            var uiGo = Track(new GameObject("ComboUITest", typeof(RectTransform)));
            var comboUi = uiGo.AddComponent<CombinationUI>();
            comboUi.InitializeForTests(recipeDb);
            comboUi.SelectCategoryForTests(0); // WeaponsAndTools

            Assert.AreEqual(25, comboUi.VisibleRecipeCount, "All 25 WeaponsAndTools recipes must be visible without 20-slot cap.");
            Assert.GreaterOrEqual(comboUi.ActiveSlotCount, 25);

            // Search & Ready-only filter
            comboUi.SetSearchAndFilterForTests("Pico", false);
            Assert.GreaterOrEqual(comboUi.VisibleRecipeCount, 5, "Search for 'Pico' should find pickaxes.");

            // Check that no recipe in RecipeDatabase still uses unnormalized combo_book_*
            foreach (var rec in recipeDb.combinationRecipes)
            {
                if (rec == null || string.IsNullOrEmpty(rec.requiredBookId)) continue;
                Assert.IsFalse(rec.requiredBookId.StartsWith("combo_book", StringComparison.OrdinalIgnoreCase),
                    $"Recipe {rec.recipeId} still uses legacy {rec.requiredBookId}");
            }
        }

        [Test]
        public void ResourceAudit_HerbAndAllQuestIngredientsHavePlayableSources()
        {
            var worldCatalog = AssetDatabase.LoadAssetAtPath<WorldCatalogSO>("Assets/_Project/Data/Worlds/WorldCatalog.asset");
            var goldCatalog = AssetDatabase.LoadAssetAtPath<MerchantCatalogSO>("Assets/_Project/Data/Catalog_GeneralGold.asset");
            var tokenCatalog = AssetDatabase.LoadAssetAtPath<MerchantCatalogSO>("Assets/_Project/Data/Catalog_SurvivalTokens.asset");
            var lootCfg = AssetDatabase.LoadAssetAtPath<TownChestLootConfigSO>("Assets/_Project/Data/TownChestLootConfig.asset");
            var recipeDb = AssetDatabase.LoadAssetAtPath<RecipeDatabaseSO>("Assets/_Project/Data/RecipeDatabase.asset");

            var obtainableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. World resource nodes & enemy drops
            if (worldCatalog != null && worldCatalog.worlds != null)
            {
                foreach (var w in worldCatalog.worlds)
                {
                    if (w == null) continue;
                    if (w.resourcePool != null)
                    {
                        foreach (var nodeGo in w.resourcePool)
                        {
                            if (nodeGo == null) continue;
                            var rn = nodeGo.GetComponent<ResourceNode>();
                            if (rn == null) continue;
                            var so = new SerializedObject(rn);
                            var pickupGo = so.FindProperty("pickupPrefab")?.objectReferenceValue as GameObject;
                            if (pickupGo != null && pickupGo.TryGetComponent(out PickupItem pi) && !string.IsNullOrEmpty(pi.ItemId))
                            {
                                obtainableIds.Add(pi.ItemId);
                            }
                        }
                    }
                    if (w.enemyPool != null)
                    {
                        foreach (var ed in w.enemyPool)
                        {
                            if (ed != null && ed.dropItem != null && !string.IsNullOrEmpty(ed.dropItem.itemId))
                            {
                                obtainableIds.Add(ed.dropItem.itemId);
                            }
                        }
                    }
                }
            }

            // 2. Merchant catalogs
            foreach (var cat in new[] { goldCatalog, tokenCatalog })
            {
                if (cat == null || cat.offers == null) continue;
                foreach (var o in cat.offers)
                {
                    if (o.item != null && !string.IsNullOrEmpty(o.item.itemId)) obtainableIds.Add(o.item.itemId);
                }
            }

            // 3. Chests
            if (lootCfg != null)
            {
                foreach (var table in new[] { lootCfg.silverTable, lootCfg.goldTable, lootCfg.masterTable })
                {
                    if (table == null) continue;
                    foreach (var entry in table)
                    {
                        if (entry.item != null && !string.IsNullOrEmpty(entry.item.itemId)) obtainableIds.Add(entry.item.itemId);
                    }
                }
            }

            // 4. Craftable outputs & smeltable outputs
            if (recipeDb != null)
            {
                foreach (var r in recipeDb.smeltingRecipes)
                {
                    if (r != null && r.resultItem != null) obtainableIds.Add(r.resultItem.itemId);
                }
                foreach (var r in recipeDb.combinationRecipes)
                {
                    if (r != null && r.resultItem != null) obtainableIds.Add(r.resultItem.itemId);
                }
            }

            Assert.IsTrue(obtainableIds.Contains("herb"), "Hierba ('herb') must have a playable source outside Creative catalog.");
            Assert.IsTrue(obtainableIds.Contains("wood"));
            Assert.IsTrue(obtainableIds.Contains("stone"));
            Assert.IsTrue(obtainableIds.Contains("coal"));
            Assert.IsTrue(obtainableIds.Contains("copper_ore"));
            Assert.IsTrue(obtainableIds.Contains("copper_ingot"));
            Assert.IsTrue(obtainableIds.Contains("gelatin"));
            Assert.IsTrue(obtainableIds.Contains("survival_pretzel"));
        }

        [Test]
        public void EnemyIdentity_WorldGeneratorSlimes_And_StrictQuestValidation()
        {
            var beetlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Beetle.prefab");
            var skeletonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Skeleton.prefab");
            var slimePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Slime.prefab");

            Assert.AreEqual("beetle", beetlePrefab.GetComponent<CombatEntityBase>().EnemyId);
            Assert.AreEqual("skeleton", skeletonPrefab.GetComponent<CombatEntityBase>().EnemyId);
            Assert.AreEqual("slime", slimePrefab.GetComponent<CombatEntityBase>().EnemyId);

            var grasslands = AssetDatabase.LoadAssetAtPath<WorldConfigSO>("Assets/_Project/Data/Worlds/world_grasslands_exp.asset");
            var layout = WorldGenerator.GenerateMultizoneLayout(
                grasslands.defaultSeed, grasslands.zoneCount, grasslands.zoneWidth,
                grasslands.resourcePool.Length, grasslands.enemyPool.Length, grasslands.endBossSpawnChance);

            int slimeCount = 0;
            int beetleCount = 0;
            foreach (var e in layout.Enemies)
            {
                if (e.PoolIndex == 0) slimeCount++;
                else beetleCount++;
            }
            Assert.GreaterOrEqual(slimeCount, 10, "Grasslands must generate at least 10 reachable Slimes for Quest 2.");
            Assert.GreaterOrEqual(beetleCount, 5, "Grasslands must also generate Beetles for enemy diversity.");

            // Verify all 5 tutorial quests end-to-end with strict validation
            var wood = MakeItem("wood", "Madera");
            var stone = MakeItem("stone", "Piedra");
            var gelatin = MakeItem("gelatin", "Gelatina");
            var book1 = MakeItem("book_1", "Libro I", ItemCategory.Book);
            book1.unlockedBookId = "book_1";
            var inv = CreateTestInventory(out _, wood, stone, gelatin, book1);
            inv.AddItem(gelatin, 10);

            var q1 = AssetDatabase.LoadAssetAtPath<QuestDataSO>("Assets/_Project/Data/Quests/quest_1_first_shelter.asset");
            var q2 = AssetDatabase.LoadAssetAtPath<QuestDataSO>("Assets/_Project/Data/Quests/quest_2_gelatin_hunt.asset");
            var q3 = AssetDatabase.LoadAssetAtPath<QuestDataSO>("Assets/_Project/Data/Quests/quest_3_art_of_furnace.asset");
            var q4 = AssetDatabase.LoadAssetAtPath<QuestDataSO>("Assets/_Project/Data/Quests/quest_4_arena_baptism.asset");
            var q5 = AssetDatabase.LoadAssetAtPath<QuestDataSO>("Assets/_Project/Data/Quests/quest_5_survive_night.asset");

            if (q2.requiredTurnInItem != null)
            {
                inv.AddItem(q2.requiredTurnInItem, Mathf.Max(1, q2.requiredTurnInCount));
            }

            var qmGo = Track(new GameObject("QuestChainTest"));
            qmGo.SetActive(false);
            var qm = qmGo.AddComponent<QuestManager>();
            qm.InitializeForTests(new[] { q1, q2, q3, q4, q5 });

            // Quest 1
            EventBus.Publish(new ResourceHarvestedEvent("Tree", "wood"));
            EventBus.Publish(new ResourceHarvestedEvent("Rock", "stone"));
            EventBus.Publish(new CombinationResultEvent(true, "Muro", 1, "ok", "wood_wall", ""));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));

            // Quest 2: Beetle must NOT count as slime
            EventBus.Publish(new EnemyKilledEvent("beetle", false));
            Assert.AreEqual(0, qm.GetProgress(q2.questId).stepA);
            for (int i = 0; i < 10; i++) EventBus.Publish(new EnemyKilledEvent("slime", false));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));

            // Quest 3: Pretzel with book_1 + Copper Ingot
            EventBus.Publish(new ItemSmeltedEvent("copper_ingot", 1));
            EventBus.Publish(new CombinationResultEvent(true, "Pretzel", 1, "ok", "survival_pretzel", "combo_book_1"));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));

            // Quest 4: Exploration boss must NOT count; Arena Grasslands Slime King DOES count
            EventBus.Publish(new EnemyKilledEvent("boss_slime_king", true, "world_grasslands_exp", GameModeType.Exploration));
            Assert.IsFalse(qm.AreObjectivesReady(q4, inv), "Exploration boss must not complete ArenaBaptism.");
            EventBus.Publish(new EnemyKilledEvent("boss_slime_king", true, "world_grasslands_arena", GameModeType.Arena));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));

            // Quest 5
            EventBus.Publish(new TrapPlacedEvent("wood_wall"));
            EventBus.Publish(new TrapPlacedEvent("spike_trap"));
            EventBus.Publish(new SurvivalNightCompletedEvent(1));
            Assert.IsTrue(qm.TryCompleteCurrentQuest(inv));
            Assert.IsNull(qm.GetCurrentQuest(), "All 5 tutorial quests completed.");
        }

        [Test]
        public void Survival_TwentyDawnsWithoutHarvesting_And_NoStackedTraps()
        {
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Node_Tree.prefab");
            var herbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Node_HerbBush.prefab");
            Assert.IsNotNull(herbPrefab);

            var swmGo = Track(new GameObject("TestSurvivalWave"));
            swmGo.SetActive(false);
            var swm = swmGo.AddComponent<SurvivalWaveManager>();
            swm.InitializeForTests(null, null, 6, new[] { treePrefab, herbPrefab });

            for (int day = 1; day <= 20; day++)
            {
                swm.SpawnDayResources();
            }

            ResourceNode[] nodes = UnityEngine.Object.FindObjectsByType<ResourceNode>();
            foreach (var n in nodes) Track(n.gameObject);
            Assert.AreEqual(6, nodes.Length, "After 20 dawns without harvesting, exactly 6 resource nodes must exist.");

            // TrapPlacer stacking guard
            var wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Traps/Trap_WoodWall.prefab");
            var placerGo = Track(new GameObject("TestTrapPlacer"));
            var placer = placerGo.AddComponent<TrapPlacer>();
            placer.InitializeForTests(wallPrefab);

            var playerGo = Track(new GameObject("TestPlayer"));
            playerGo.transform.position = Vector3.zero;
            var pc = playerGo.AddComponent<PlayerController>();

            var wallItem = MakeItem("wood_wall", "Muro de Madera", ItemCategory.Trap);
            Assert.IsTrue(placer.TryPlaceFromHotbar(wallItem, pc));
            Assert.IsFalse(placer.TryPlaceFromHotbar(wallItem, pc), "Second wall at same spot must be blocked.");

            var traps = UnityEngine.Object.FindObjectsByType<TrapBase>();
            foreach (var t in traps) Track(t.gameObject);
            Assert.AreEqual(1, traps.Length, "Only 1 trap should exist at the placement position.");
        }

        [Test]
        public void ContextualPause_And_CreativeModeGating()
        {
            var mgrGo = Track(new GameObject("TestModalMgr"));
            var mgr = mgrGo.AddComponent<UIModalManager>();
            var modalGo = Track(new GameObject("TestModal"));
            modalGo.SetActive(false);
            mgr.InitializeForTests(null, null, modalGo);

            // Solo: pauses
            CoopRuntimeBridge.ClearSession();
            mgr.OpenModal(modalGo);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            mgr.CloseModal(modalGo);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // Co-op: stays running
            CoopRuntimeBridge.SetSessionState(true, true, 2);
            mgr.OpenModal(modalGo);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
            mgr.CloseAllModals();
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            // Creative mode gating in release builds
            var item = MakeItem("test_gem", "Gema");
            var inv = CreateTestInventory(out ItemDatabaseSO db, item);
            var gmGo = Track(new GameObject("TestGMCreative"));
            gmGo.SetActive(false);
            var gm = gmGo.AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());

            var creativeGo = Track(new GameObject("TestCreativeUI"));
            creativeGo.SetActive(false);
            var creative = creativeGo.AddComponent<CreativeItemsUI>();
            creative.InitializeForTests(db, inv, gm);

            CreativeItemsUI.TestOverrideCreativeAllowed = false;
            Assert.IsFalse(creative.GrantItem(item, 1));
            Assert.IsFalse(creative.GrantCurrencyBoost(1000, 100, 100));
            Assert.AreEqual(0, inv.GetItemCount(item));
            Assert.AreEqual(0, gm.CurrentSaveData.gold);
        }

        [Test]
        public async Task CloudSync_PreservesSnapshotAndTimestampInBothDirections()
        {
            var gm = Track(new GameObject("SaveTest")).AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());
            Assert.IsTrue(gm.StartNewGame().Success);
            gm.CurrentSaveData.lastSavedUtcUnixMs = 1000;
            var provider = new LocalMockCloudSaveProvider();
            var sync = Track(new GameObject("SyncTest")).AddComponent<CloudSaveManager>();
            sync.SetProvider(provider);
            var previousCapture = CloudSaveManager.OnCaptureLiveManagersToSave;
            try
            {
                CloudSaveManager.OnCaptureLiveManagersToSave = snapshot => snapshot.gold = 250;
                Assert.AreEqual(CloudConflictDecision.UseLocal, (await sync.SyncNowAsync()).Decision);
            }
            finally
            {
                CloudSaveManager.OnCaptureLiveManagersToSave = previousCapture;
            }
            Assert.AreEqual(250, gm.CurrentSaveData.gold);
            Assert.AreEqual(1000, gm.CurrentSaveData.lastSavedUtcUnixMs);
            Assert.AreEqual(1000, gm.SaveSystem.Load().Data.lastSavedUtcUnixMs);
            Assert.AreEqual(CloudConflictDecision.NoChange, (await sync.SyncNowAsync()).Decision);

            var remote = gm.SaveSystem.Load().Data;
            remote.gold = 500;
            remote.lastSavedUtcUnixMs = 2000;
            provider.SeedSave(CloudSaveManager.DefaultCloudSlotKey, remote);
            Assert.AreEqual(CloudConflictDecision.UseCloud, (await sync.SyncNowAsync()).Decision);
            Assert.AreEqual(500, gm.CurrentSaveData.gold);
            Assert.AreEqual(2000, gm.CurrentSaveData.lastSavedUtcUnixMs);
            Assert.AreEqual(2000, gm.SaveSystem.Load().Data.lastSavedUtcUnixMs);
            Assert.AreEqual(CloudConflictDecision.NoChange, (await sync.SyncNowAsync()).Decision);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task CloudConflict_RejectsReentryAndPreservesSelectedTimestamp(bool keepLocal)
        {
            var gm = Track(new GameObject("SaveTest")).AddComponent<GameManager>();
            gm.InitializeServices(CreateTempSaveDir());
            Assert.IsTrue(gm.StartNewGame().Success);
            gm.CurrentSaveData.lastSavedUtcUnixMs = 2000;
            var remote = gm.SaveSystem.Load().Data;
            remote.gold = 1000;
            remote.lastSavedUtcUnixMs = 1000;
            var provider = new LocalMockCloudSaveProvider();
            provider.SeedSave(CloudSaveManager.DefaultCloudSlotKey, remote);
            var sync = Track(new GameObject("SyncTest")).AddComponent<CloudSaveManager>();
            sync.SetProvider(provider);
            Assert.AreEqual(CloudConflictDecision.ManualConflict, (await sync.SyncNowAsync()).Decision);
            Task<CloudSaveOpResult> nested = null;
            EventBus.Subscribe<CloudSyncStatusChangedEvent>(e =>
            {
                if (e.State == CloudSyncState.Syncing) nested = sync.ResolvePendingConflictAsync(!keepLocal);
            });
            Assert.IsTrue((await sync.ResolvePendingConflictAsync(keepLocal)).Success);
            Assert.IsNotNull(nested);
            Assert.IsFalse((await nested).Success);
            Assert.AreEqual(keepLocal ? 2000 : 1000, gm.CurrentSaveData.lastSavedUtcUnixMs);
            Assert.AreEqual(CloudConflictDecision.NoChange, (await sync.SyncNowAsync()).Decision);
        }

        [Test]
        public async Task SaveCompatibility_And_CloudSaveMultiHeroConflictProtection()
        {
            // 1. Legacy v2 JSON without new fields loads cleanly
            string tempDir = CreateTempSaveDir();
            var saveSys = new SaveSystem(tempDir);
            string legacyJson = "{\"schemaVersion\":2,\"lastSavedUtcUnixMs\":1700000000000,\"heroName\":\"Vanguardia\",\"heroArchetype\":\"Vanguard\",\"level\":5,\"gold\":320}";
            var v2Data = JsonUtility.FromJson<PlayerSaveData>(legacyJson);
            var op = saveSys.Save(v2Data, "legacy_slot");
            Assert.IsTrue(op.Success);
            var loaded = saveSys.Load("legacy_slot");
            Assert.IsTrue(loaded.Success);
            Assert.AreEqual(5, loaded.Data.level);
            Assert.AreEqual(320, loaded.Data.gold);
            Assert.IsNotNull(loaded.Data.pendingSmeltRewards);

            // 2. CloudSaveConflictResolver scores inactive slot 1 hero (Lv. 25) and detects multi-hero divergence
            var local = PlayerSaveData.CreateDefault();
            local.CreateOrOverwriteCharacterSlot(0, "H1", "Vanguard", false);
            local.characterSlots[0].level = 10;
            local.lastSavedUtcUnixMs = 1000;

            var cloud = PlayerSaveData.CreateDefault();
            cloud.CreateOrOverwriteCharacterSlot(0, "H1", "Vanguard", false);
            cloud.characterSlots[0].level = 1;
            cloud.CreateOrOverwriteCharacterSlot(1, "H2", "Mystic", false);
            cloud.characterSlots[1].level = 25;
            cloud.lastSavedUtcUnixMs = 9999;

            Assert.Greater(CloudSaveConflictResolver.ComputeProgressScore(cloud),
                CloudSaveConflictResolver.ComputeProgressScore(local),
                "Inactive Lv.25 hero in slot 1 must count toward progress score.");

            var report = CloudSaveConflictResolver.Resolve(local, cloud);
            Assert.AreEqual(CloudConflictDecision.ManualConflict, report.Decision,
                "Divergent hero slots must trigger ManualConflict instead of silently deleting a hero.");

            // 3. CloudSaveManager must NOT mutate lastSavedUtcUnixMs before comparing
            var gmGo = Track(new GameObject("TestGMCloud"));
            gmGo.SetActive(false);
            var gm = gmGo.AddComponent<GameManager>();
            gm.InitializeServices(tempDir);
            gm.CurrentSaveData.CreateOrOverwriteCharacterSlot(0, "LocalHero", "Vanguard", false);
            gm.CurrentSaveData.gold = 50;
            gm.SaveGame();
            long originalTs = gm.CurrentSaveData.lastSavedUtcUnixMs;
            gm.CurrentSaveData.lastSavedUtcUnixMs = originalTs - 50000;

            var mockProvider = new LocalMockCloudSaveProvider(isAvailable: true);
            await mockProvider.UploadSaveAsync(CloudSaveManager.DefaultCloudSlotKey, cloud);

            var csmGo = Track(new GameObject("TestCSM"));
            csmGo.SetActive(false);
            var csm = csmGo.AddComponent<CloudSaveManager>();
            csm.SetProvider(mockProvider);
            var syncReport = await csm.SyncNowAsync();

            Assert.AreEqual(originalTs - 50000, syncReport.LocalTimestampMs,
                "SyncNowAsync must NOT overwrite local timestamp before resolving conflict.");
            Assert.IsTrue(saveSys.CreatePreCloudBackup(gm.ActiveSaveSlot));
            Assert.IsTrue(File.Exists(saveSys.GetPreCloudBackupPath(gm.ActiveSaveSlot)));
        }
    }
}
