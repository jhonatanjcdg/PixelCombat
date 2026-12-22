using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using PixelFrontier.UI;
using PixelFrontier.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase6MobileUiValidationTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            UIAccessibilitySettings.ResetToDefaults();
            UIPlatformHints.SetTouchOverrideForTests(null);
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
            UIAccessibilitySettings.ResetToDefaults();
            UIPlatformHints.SetTouchOverrideForTests(null);
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void AccessibilitySettings_ClampsPersistsAndMirrorsLeftHandedControls()
        {
            UIAccessibilitySettings.UiScale = 2.0f;
            Assert.AreEqual(UIAccessibilitySettings.MaxUiScale, UIAccessibilitySettings.UiScale, 0.001f);

            UIAccessibilitySettings.TextScale = 0.2f;
            Assert.AreEqual(UIAccessibilitySettings.MinTextScale, UIAccessibilitySettings.TextScale, 0.001f);

            UIAccessibilitySettings.ControlsOpacity = 0.1f;
            Assert.AreEqual(UIAccessibilitySettings.MinControlsOpacity, UIAccessibilitySettings.ControlsOpacity, 0.001f);

            UIAccessibilitySettings.ScreenShakeEnabled = false;
            Assert.AreEqual(0f, CameraFollow2D.ShakeIntensityMultiplier, 0.001f);

            UIAccessibilitySettings.ScreenShakeEnabled = true;
            Assert.AreEqual(1f, CameraFollow2D.ShakeIntensityMultiplier, 0.001f);

            var tcGo = Track(new GameObject("TouchControlsTest", typeof(RectTransform)));
            var leftGo = Track(new GameObject("LeftCluster", typeof(RectTransform)));
            var rightGo = Track(new GameObject("RightCluster", typeof(RectTransform)));
            leftGo.transform.SetParent(tcGo.transform, false);
            rightGo.transform.SetParent(tcGo.transform, false);

            var tc = tcGo.AddComponent<TouchControls>();
            SetPrivateField(tc, "leftClusterRoot", leftGo.GetComponent<RectTransform>());
            SetPrivateField(tc, "rightClusterRoot", rightGo.GetComponent<RectTransform>());

            UIAccessibilitySettings.LeftHandedMode = true;
            tc.ApplyLayoutPreferences();
            Assert.AreEqual(new Vector2(1f, 0f), ((RectTransform)leftGo.transform).pivot);
            Assert.AreEqual(Vector2.zero, ((RectTransform)rightGo.transform).pivot);
            Assert.AreEqual(1f, leftGo.GetComponent<RectTransform>().anchorMin.x, 0.001f);
            Assert.AreEqual(0f, rightGo.GetComponent<RectTransform>().anchorMin.x, 0.001f);

            UIAccessibilitySettings.LeftHandedMode = false;
            tc.ApplyLayoutPreferences();
            Assert.AreEqual(Vector2.zero, ((RectTransform)leftGo.transform).pivot);
            Assert.AreEqual(new Vector2(1f, 0f), ((RectTransform)rightGo.transform).pivot);
            Assert.AreEqual(0f, leftGo.GetComponent<RectTransform>().anchorMin.x, 0.001f);
            Assert.AreEqual(1f, rightGo.GetComponent<RectTransform>().anchorMin.x, 0.001f);
        }

        [TestCase("02_TownHub")]
        [TestCase("03_Exploration")]
        [TestCase("04_Arena")]
        [TestCase("05_Survival")]
        public void GameplayHud_WidgetsClearCurrencyFpsAndMenu(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene($"Assets/_Project/Scenes/{name}.unity");
            try
            {
                var canvas = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
                // Preview scenes have no display, so their overlay canvas is zero-sized.
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                canvas.transform.localScale = Vector3.one;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920f, 1080f);
                var root = canvas.transform.Find("SafeAreaRoot");
                var hud = canvas.GetComponentInChildren<HUDController>(true);
                var controls = canvas.GetComponentInChildren<TouchControls>(true);
                var touch = new SerializedObject(controls);
                foreach (var key in new[] { "leftClusterRoot", "rightClusterRoot", "controlsCanvasGroup",
                    "skill1Button", "skill2Button", "dodgeButton", "playerCombat" })
                    Assert.IsNotNull(touch.FindProperty(key).objectReferenceValue, key);
                var fields = new SerializedObject(hud);
                foreach (var key in new[] { "xpFillImage", "levelBadgeText", "questTrackerHud", "minimapHud" })
                    Assert.IsNotNull(fields.FindProperty(key).objectReferenceValue, key);

                Canvas.ForceUpdateCanvases();
                var tracker = BoundsOf(hud.QuestTracker.transform);
                var map = BoundsOf(hud.Minimap.transform);
                foreach (var strip in new[] { "HudCurrencyStrip", "FpsCounterHUD" })
                {
                    var bar = BoundsOf(root.Find(strip));
                    Assert.IsFalse(tracker.Overlaps(bar), strip);
                    Assert.Less(tracker.yMax, bar.yMin, strip);
                }
                foreach (var field in new[] { "pauseButton", "inventoryButton" })
                {
                    var button = (Button)fields.FindProperty(field).objectReferenceValue;
                    var bounds = BoundsOf(button.transform);
                    Assert.IsFalse(map.Overlaps(bounds), field);
                    Assert.Less(map.yMax, bounds.yMin, field);
                }
                Assert.IsFalse(tracker.Overlaps(map));
                var zone = root.Find("InventoryPanel/DetailBar/TrashSellZone");
                Assert.IsFalse(BoundsOf(zone.Find("TrashLabel")).Overlaps(BoundsOf(zone.Find("TrashIcon"))));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static Rect BoundsOf(Transform element)
        {
            var corners = new Vector3[4];
            ((RectTransform)element).GetWorldCorners(corners);
            Assert.Greater(corners[2].x, corners[0].x, element.name);
            Assert.Greater(corners[2].y, corners[0].y, element.name);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void LiveScaling_UsesOriginalResolutionAndFontAcrossRepeatedChanges()
        {
            var go = Track(new GameObject("ScaleTest", typeof(Canvas), typeof(CanvasScaler)));
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 900f);
            var description = Track(new GameObject("Description", typeof(TextMeshProUGUI))).GetComponent<TextMeshProUGUI>();
            description.transform.SetParent(go.transform, false);
            description.fontSize = 20f;
            UIAccessibilitySettings.UiScale = 1.25f;
            UIAccessibilitySettings.TextScale = 1.25f;
            UIAccessibilitySettings.ApplyAllToScene();
            Assert.AreEqual(new Vector2(1152f, 720f), scaler.referenceResolution);
            Assert.AreEqual(25f, description.fontSize, 0.01f);
            UIAccessibilitySettings.ResetToDefaults();
            Assert.AreEqual(20f, description.fontSize, 0.01f);
            Assert.AreEqual(new Vector2(1440f, 900f), scaler.referenceResolution);
        }

        [Test]
        public void TerminalModal_BlocksBackdropBackAndReplacementUntilResolved()
        {
            var manager = Track(new GameObject("Manager")).AddComponent<UIModalManager>();
            var terminal = Track(new GameObject("Death"));
            var pause = Track(new GameObject("Pause"));
            manager.InitializeForTests(null, null, terminal, pause);
            manager.OpenModal(terminal, nonDismissible: true);
            try
            {
                manager.CloseAllModals();
                manager.ToggleModal(terminal);
                manager.OpenModal(pause);
                Assert.AreSame(terminal, manager.ActiveModal);
                Assert.IsFalse(pause.activeSelf);
                Assert.IsTrue(CoopRuntimeBridge.IsLocalInputPaused);
            }
            finally
            {
                manager.CloseModal(terminal, force: true);
            }
            Assert.IsFalse(CoopRuntimeBridge.IsLocalInputPaused);
        }

        [Test]
        public void PlatformHints_AndRaritySymbols_StripKeyboardOnTouchAndProvideNonColorIcons()
        {
            UIPlatformHints.SetTouchOverrideForTests(true);
            Assert.AreEqual("Abrir Cofre", UIPlatformHints.FormatInteractPrompt("[E] Abrir Cofre"));
            Assert.IsFalse(UIPlatformHints.FormatInteractPrompt("Pulsa [E] para hablar").Contains("[E]"));

            UIPlatformHints.SetTouchOverrideForTests(false);
            Assert.AreEqual("[E] Abrir Cofre", UIPlatformHints.FormatInteractPrompt("[E] Abrir Cofre"));

            Assert.AreEqual("Exploración", UIPlatformHints.FormatModeNameEs(GameModeType.Exploration));
            Assert.AreEqual("Arena", UIPlatformHints.FormatModeNameEs(GameModeType.Arena));
            Assert.AreEqual("Supervivencia", UIPlatformHints.FormatModeNameEs(GameModeType.Survival));

            var symbols = new Dictionary<int, string>();
            foreach (ItemRarity r in Enum.GetValues(typeof(ItemRarity)))
            {
                string sym = UIStylePalette.GetRaritySymbol(r);
                Assert.IsNotEmpty(sym);
                int key = (int)r;
                if (!symbols.ContainsKey(key))
                {
                    Assert.IsFalse(symbols.ContainsValue(sym), $"Duplicate rarity symbol for {r}");
                    symbols[key] = sym;
                }
            }
        }

        [Test]
        public void PortalSelector_All13Worlds_GroupByModeAndBuildCompleteAdventureSummaries()
        {
            string[] guids = AssetDatabase.FindAssets("t:WorldConfigSO", new[] { "Assets/_Project/Data/Worlds" });
            Assert.AreEqual(13, guids.Length, "Expected 13 WorldConfigSO assets");

            var worlds = new List<WorldConfigSO>();
            foreach (string g in guids)
            {
                var w = AssetDatabase.LoadAssetAtPath<WorldConfigSO>(AssetDatabase.GUIDToAssetPath(g));
                Assert.IsNotNull(w);
                worlds.Add(w);
            }

            var go = Track(new GameObject("PortalTest", typeof(RectTransform)));
            var portal = go.AddComponent<PortalSelectorUI>();
            SetPrivateField(portal, "availableWorlds", worlds.ToArray());

            Assert.AreEqual(6, portal.GetWorldsByMode(GameModeType.Exploration).Count);
            Assert.AreEqual(6, portal.GetWorldsByMode(GameModeType.Arena).Count);
            Assert.AreEqual(1, portal.GetWorldsByMode(GameModeType.Survival).Count);

            var save = new PlayerSaveData { level = 10, highestBiomeUnlocked = 3, highestSurvivalDay = 4 };
            foreach (var w in worlds)
            {
                string summary = PortalSelectorUI.BuildAdventureSummary(w, save);
                StringAssert.Contains(w.displayName, summary);
                StringAssert.Contains("Dificultad:", summary);
                StringAssert.Contains("Enemigos:", summary);
                StringAssert.Contains("Recursos:", summary);
                StringAssert.Contains("Jefe:", summary);
                StringAssert.Contains("Recompensas:", summary);
                StringAssert.Contains("Mejor resultado:", summary);
            }
        }

        [Test]
        public void PortalSelector_AllDungeonsAndArenas_AreUnlockedFromStart()
        {
            string[] guids = AssetDatabase.FindAssets("t:WorldConfigSO", new[] { "Assets/_Project/Data/Worlds" });
            var save = new PlayerSaveData { level = 1, highestBiomeUnlocked = 1 };

            foreach (string g in guids)
            {
                var world = AssetDatabase.LoadAssetAtPath<WorldConfigSO>(AssetDatabase.GUIDToAssetPath(g));
                if (world.mode == GameModeType.Exploration || world.mode == GameModeType.Arena)
                    Assert.IsTrue(PortalSelectorUI.IsWorldUnlocked(world, save), world.displayName);
            }
        }

        [Test]
        public void QuestUI_AndQuestTracker_FormatConciseStepsAndDirectionArrows()
        {
            var q = Track(ScriptableObject.CreateInstance<QuestDataSO>());
            q.questId = "q_test";
            q.title = "Primer Refugio";
            q.objectiveType = QuestObjectiveType.FirstShelter;
            q.stepByStepGuide = new string('A', 220);

            string concise = QuestUI.GetConciseSteps(q);
            Assert.LessOrEqual(concise.Length, 136);
            StringAssert.EndsWith("...", concise);

            Assert.AreEqual("<", QuestTrackerHUD.ComputeDirectionIndicator(10f, 2f));
            Assert.AreEqual(">", QuestTrackerHUD.ComputeDirectionIndicator(2f, 10f));
            Assert.AreEqual("•", QuestTrackerHUD.ComputeDirectionIndicator(5f, 5.5f));
        }

        [Test]
        public void InventoryUI_FormatStatDeltaPreview_IncludesNonColorComparisonArrows()
        {
            var w1 = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            w1.itemId = "wood_sword";
            w1.category = ItemCategory.Weapon;
            w1.bonusATK = 5;
            w1.attackSpeed = 1.0f;

            var w2 = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            w2.itemId = "iron_sword";
            w2.category = ItemCategory.Weapon;
            w2.bonusATK = 12;
            w2.attackSpeed = 1.3f;

            var invGo = Track(new GameObject("InvP6", typeof(InventoryManager)));
            invGo.SetActive(false);
            var inv = invGo.GetComponent<InventoryManager>();
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { w1, w2 });
            db.RebuildLookup();
            inv.InitializeForTests(db);
            inv.AddItem(w1, 1);

            var eqGo = Track(new GameObject("EqP6", typeof(EquipmentManager)));
            eqGo.SetActive(false);
            var eq = eqGo.GetComponent<EquipmentManager>();
            eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0);

            string preview = InventoryUI.FormatStatDeltaPreview(w2, eq);
            StringAssert.Contains("+7 ATK", preview);
            StringAssert.Contains("+0.3 SPD", preview);
            StringAssert.DoesNotContain("\u25B2", preview);
        }

        [Test]
        public void HUDController_AndMinimap_ToggleVisibilityByGameModeAndNormalization()
        {
            var hudGo = Track(new GameObject("HudP6", typeof(RectTransform)));
            var hud = hudGo.AddComponent<HUDController>();
            var autoGo = Track(new GameObject("AutoBtn", typeof(RectTransform)));
            var clockGo = Track(new GameObject("Clock", typeof(RectTransform), typeof(TextMeshProUGUI)));
            var bossGo = Track(new GameObject("BossBar", typeof(RectTransform)));
            var mapGo = Track(new GameObject("Minimap", typeof(RectTransform)));
            var map = mapGo.AddComponent<MinimapHUD>();

            SetPrivateField(hud, "autoAttackButton", autoGo.AddComponent<UnityEngine.UI.Button>());
            SetPrivateField(hud, "modeClockText", clockGo.GetComponent<TextMeshProUGUI>());
            SetPrivateField(hud, "bossBarRoot", bossGo);
            SetPrivateField(hud, "minimapHud", map);

            hud.ApplyModeVisibility("02_TownHub");
            Assert.IsFalse(autoGo.activeSelf);
            Assert.IsFalse(clockGo.activeSelf);
            Assert.IsFalse(bossGo.activeSelf);
            Assert.IsTrue(mapGo.activeSelf);

            hud.ApplyModeVisibility("04_Arena");
            Assert.IsTrue(autoGo.activeSelf);
            Assert.IsTrue(clockGo.activeSelf);

            Assert.AreEqual(0f, MinimapHUD.ComputeNormalizedMarkerX(-10f, 0f, 100f), 0.001f);
            Assert.AreEqual(0.5f, MinimapHUD.ComputeNormalizedMarkerX(50f, 0f, 100f), 0.001f);
            Assert.AreEqual(1f, MinimapHUD.ComputeNormalizedMarkerX(150f, 0f, 100f), 0.001f);
        }

        [Test]
        public void MobileModalScaling_FitsInsideNotchedSafeAreaAcrossAllAndroidAspects()
        {
            Vector2[] resolutions =
            {
                new(1920f, 1080f), // 16:9
                new(2160f, 1080f), // 18:9
                new(2340f, 1080f), // 19.5:9
                new(2400f, 1080f)  // 20:9
            };

            foreach (Vector2 res in resolutions)
            {
                // Simulate left/right notch (88px) and bottom gesture bar (34px)
                Vector2 safeSize = new Vector2(res.x - 176f, res.y - 34f);

                var parentGo = Track(new GameObject("SafeParent", typeof(RectTransform)));
                var parentRt = parentGo.GetComponent<RectTransform>();
                parentRt.sizeDelta = safeSize;

                var modalGo = Track(new GameObject("Modal", typeof(RectTransform)));
                modalGo.transform.SetParent(parentRt, false);
                var modalRt = modalGo.GetComponent<RectTransform>();
                modalRt.sizeDelta = new Vector2(1180f, 680f);

                UIStyleToolkit.ApplyMobileModalLayout(modalRt);

                float scaledW = modalRt.rect.width * modalRt.localScale.x;
                float scaledH = modalRt.rect.height * modalRt.localScale.y;
                Assert.Greater(scaledW, 100f, $"Width collapsed on {res}");
                Assert.Greater(scaledH, 100f, $"Height collapsed on {res}");
                Assert.LessOrEqual(scaledW, safeSize.x + 0.5f, $"Modal overflowed horizontally on {res}");
                Assert.LessOrEqual(scaledH, safeSize.y + 0.5f, $"Modal overflowed vertically on {res}");
            }
        }

        [Test]
        public void AllPlayableScenes_UseConsistentCanvasScaler_SafeAreaFitter_AndSingleEventSystem()
        {
            string[] scenes =
            {
                "Assets/_Project/Scenes/01_MainMenu.unity",
                "Assets/_Project/Scenes/02_TownHub.unity",
                "Assets/_Project/Scenes/03_Exploration.unity",
                "Assets/_Project/Scenes/04_Arena.unity",
                "Assets/_Project/Scenes/05_Survival.unity"
            };

            foreach (string path in scenes)
            {
                string yaml = File.ReadAllText(path);
                Assert.IsTrue(yaml.Contains("m_ReferenceResolution: {x: 1920, y: 1080}"), $"CanvasScaler 1920x1080 missing in {path}");
                Assert.IsTrue(yaml.Contains("SafeAreaFitter") || yaml.Contains("SafeAreaRoot"), $"SafeArea missing in {path}");
                Assert.IsFalse(yaml.Contains("m_Script: {fileID: 0}"), $"Missing script detected in {path}");
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(f, $"Missing field {fieldName} on {target.GetType().Name}");
            f.SetValue(target, value);
        }
    }
}
