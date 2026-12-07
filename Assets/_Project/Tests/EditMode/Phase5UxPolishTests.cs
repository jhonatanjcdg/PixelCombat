using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEditor;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase5UxPolishTests
    {
        private readonly List<Object> _toDestroy = new();
        private bool _hadControlPref;
        private int _prevControlPref;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _hadControlPref = PlayerPrefs.HasKey(TouchDirectionPad.ControlModePrefKey);
            _prevControlPref = PlayerPrefs.GetInt(TouchDirectionPad.ControlModePrefKey, 0);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _toDestroy.Count; i++)
            {
                if (_toDestroy[i] != null) Object.DestroyImmediate(_toDestroy[i]);
            }
            _toDestroy.Clear();
            EventBus.ClearAll();

            if (_hadControlPref)
                PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, _prevControlPref);
            else
                PlayerPrefs.DeleteKey(TouchDirectionPad.ControlModePrefKey);
        }

        private T Track<T>(T obj) where T : Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void TouchDirectionPad_ContinuousSlideLeftThroughDeadzoneToRight_UpdatesInBothModes()
        {
            var go = Track(new GameObject("PadTest", typeof(RectTransform)));
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(320f, 160f);
            var pad = go.AddComponent<TouchDirectionPad>();
            pad.InitializeForTests(rt, 0.16f);

            var events = new List<float>();
            pad.OnDirectionChanged += val => events.Add(val);

            // 1. D-Pad mode (0): continuous slide Left -> Deadzone -> Right without releasing finger
            PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, 0);
            pad.UpdateFromLocalXForTests(-95f, isInitialDown: true);
            Assert.AreEqual(-1f, pad.HorizontalAxis, 0.001f);

            pad.UpdateFromLocalXForTests(0f); // Center deadzone
            Assert.AreEqual(0f, pad.HorizontalAxis, 0.001f);

            pad.UpdateFromLocalXForTests(95f); // Slid right without pointer up
            Assert.AreEqual(1f, pad.HorizontalAxis, 0.001f);
            Assert.AreEqual(new[] { -1f, 0f, 1f }, events.ToArray());

            // 2. Floating Joystick mode (1): initial touch sets origin, continuous slide switches Left -> Right
            PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, 1);
            pad.InitializeForTests(rt, 0.16f);
            pad.UpdateFromLocalXForTests(-10f, isInitialDown: true);
            Assert.AreEqual(0f, pad.HorizontalAxis, 0.001f);

            pad.UpdateFromLocalXForTests(-80f); // Left of initial anchor
            Assert.Less(pad.HorizontalAxis, -0.5f);

            pad.UpdateFromLocalXForTests(60f); // Slid right past initial anchor
            Assert.Greater(pad.HorizontalAxis, 0.5f);
        }

        [Test]
        public void PlayerController_ComputeStepVelocityX_RespondsQuicklyAndRespectsGroundVsAir()
        {
            float groundAccel = PlayerController.ComputeStepVelocityX(0f, 1f, 5.6f, isGrounded: true, dt: 0.05f);
            float airAccel = PlayerController.ComputeStepVelocityX(0f, 1f, 5.6f, isGrounded: false, dt: 0.05f);
            Assert.Greater(groundAccel, airAccel);

            float groundBrake = PlayerController.ComputeStepVelocityX(5.6f, 0f, 5.6f, isGrounded: true, dt: 0.05f);
            Assert.Less(groundBrake, 2.0f);
        }

        [Test]
        public void HeroSprites_VanguardAndMystic_AllShareBottomCenterPivotToPreventGroundSinking()
        {
            string[] heroSpritePaths =
            {
                "Assets/_Project/Art/Sprites/Characters/Hero_Vanguard.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Walk1.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Walk2.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Attack.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Mystic.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Mystic_Walk1.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Mystic_Walk2.png",
                "Assets/_Project/Art/Sprites/Characters/Hero_Mystic_Attack.png"
            };

            foreach (string path in heroSpritePaths)
            {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(s, $"Missing hero sprite at {path}");
                Assert.AreEqual(20f, s.pixelsPerUnit, 0.001f, path);
                Assert.AreEqual(0f, s.pivot.y, 0.01f, $"Pivot Y must be bottom-aligned (0) on {path}");
            }
        }

        [Test]
        public void CombinationUI_GetCraftableRecipesAndAutoFill_FindsReadyRecipesAndPopulatesSlots()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood"; wood.displayName = "Madera"; wood.maxStack = 99;
            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone"; stone.displayName = "Piedra"; stone.maxStack = 99;
            var wall = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wall.itemId = "wood_wall"; wall.displayName = "Muro de Madera"; wall.maxStack = 99;
            var copperSword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            copperSword.itemId = "copper_sword"; copperSword.displayName = "Espada de Cobre";

            var itemDb = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            itemDb.items.AddRange(new[] { wood, stone, wall, copperSword });
            itemDb.RebuildLookup();

            var rWall = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            rWall.recipeId = "r_wall";
            rWall.ingredients = new[] { wood, stone };
            rWall.resultItem = wall;
            rWall.requiredBookId = string.Empty;

            var rBookSword = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            rBookSword.recipeId = "r_book_sword";
            rBookSword.ingredients = new[] { wood, stone };
            rBookSword.resultItem = copperSword;
            rBookSword.requiredBookId = "book_1";

            var recipeDb = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            recipeDb.combinationRecipes.AddRange(new[] { rWall, rBookSword });

            var invGo = Track(new GameObject("InvTest"));
            invGo.SetActive(false);
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(itemDb);
            inv.AddItem(wood, 2);
            inv.AddItem(stone, 1);

            List<CombinationRecipeSO> withoutBook = CombinationUI.GetCraftableRecipes(recipeDb, inv, string.Empty);
            Assert.AreEqual(1, withoutBook.Count);
            Assert.AreEqual("r_wall", withoutBook[0].recipeId);

            List<CombinationRecipeSO> withBook = CombinationUI.GetCraftableRecipes(recipeDb, inv, "book_1");
            Assert.AreEqual(2, withBook.Count);

            var uiGo = Track(new GameObject("ComboUITest"));
            var comboUi = uiGo.AddComponent<CombinationUI>();
            Assert.IsTrue(comboUi.TryAutoFillRecipe(withoutBook[0]));
        }

        [Test]
        public void InventoryUI_FormatStatDeltaPreview_ComputesSignedDeltaVsEquippedWeapon()
        {
            var woodSword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            woodSword.itemId = "wood_sword";
            woodSword.displayName = "Espada de Madera";
            woodSword.category = ItemCategory.Weapon;
            woodSword.bonusATK = 4;
            woodSword.attackSpeed = 1.1f;

            var copperSword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            copperSword.itemId = "copper_sword";
            copperSword.displayName = "Espada de Cobre";
            copperSword.category = ItemCategory.Weapon;
            copperSword.bonusATK = 10;
            copperSword.attackSpeed = 1.4f;

            var invGo = Track(new GameObject("InvEqTest"));
            invGo.SetActive(false);
            var inv = invGo.AddComponent<InventoryManager>();
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { woodSword, copperSword });
            db.RebuildLookup();
            inv.InitializeForTests(db);
            inv.AddItem(woodSword, 1);

            var eqGo = Track(new GameObject("EqTest"));
            eqGo.SetActive(false);
            var eq = eqGo.AddComponent<EquipmentManager>();
            eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0);

            string preview = InventoryUI.FormatStatDeltaPreview(copperSword, eq);
            StringAssert.Contains("+6 ATK", preview);
            StringAssert.Contains("+0.3 SPD", preview);
        }
    }
}
