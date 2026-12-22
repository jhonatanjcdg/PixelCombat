using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Multiplayer;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase9ReleaseReadinessTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            EntityRegistry.ClearAll();
            GraphicsQualitySettings.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _toDestroy.Count - 1; i >= 0; i--)
            {
                if (_toDestroy[i] != null) UnityEngine.Object.DestroyImmediate(_toDestroy[i]);
            }
            _toDestroy.Clear();
            EntityRegistry.ClearAll();
            EventBus.ClearAll();
            GraphicsQualitySettings.ResetToDefaults();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void SaveSystem_NewGame_Migration_AndCorruptBackupRecovery()
        {
            PlayerSaveData fresh = PlayerSaveData.CreateDefault();
            fresh.EnsureCharacterSlotsInitialized(true);
            Assert.IsTrue(fresh.HasAnyCreatedCharacter());

            string tempDir = Path.Combine(Path.GetTempPath(), $"PF_P9_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                var sys = new SaveSystem(tempDir);
                SaveOperationResult r1 = sys.Save(fresh, "slot_0");
                Assert.IsTrue(r1.Success);
                fresh.gold = 999;
                SaveOperationResult r2 = sys.Save(fresh, "slot_0"); // Creates .bak
                Assert.IsTrue(r2.Success);

                // Corrupt primary file and verify automatic recovery from .bak
                File.WriteAllText(r2.PrimaryPath, "{BROKEN_JSON");
                SaveLoadResult recovered = ExpectedDiagnostic.LoadExpectingRecovery(sys, "slot_0");
                Assert.IsTrue(recovered.Success);
                Assert.IsTrue(recovered.LoadedFromBackup);
                Assert.IsNotNull(recovered.Data);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void Inventory_Economy_AndCrafting_ValidateTransactionsEndToEnd()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood"; wood.displayName = "Madera"; wood.maxStack = 99;
            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone"; stone.displayName = "Piedra"; stone.maxStack = 99;
            var wall = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wall.itemId = "wood_wall"; wall.displayName = "Muro"; wall.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items.AddRange(new[] { wood, stone, wall });
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvP9", typeof(InventoryManager)));
            invGo.SetActive(false);
            var inv = invGo.GetComponent<InventoryManager>();
            inv.InitializeForTests(db);
            Assert.AreEqual(0, inv.AddItem(wood, 10)); // 0 remainder = all 10 added
            Assert.AreEqual(0, inv.AddItem(stone, 5));
            Assert.AreEqual(10, inv.GetItemCount("wood"));

            int buyPrice = EconomySystem.ComputeRecommendedBuyPrice(wood);
            int sellPrice = EconomySystem.ComputeSafeSellPrice(wood, buyPrice);
            Assert.Greater(buyPrice, 0);
            Assert.LessOrEqual(sellPrice, buyPrice);

            var calc = DamageCalculator.Calculate(25, 5, 1.2f);
            Assert.Greater(calc.Damage, 0);
        }

        [Test]
        public void CoopReconnectionPolicy_ExponentialBackoff_AndMaxRetries()
        {
            var policy = new CoopReconnectionPolicy();
            Assert.AreEqual(1.5f, policy.RecordDisconnect("ABCD12"), 0.01f);
            Assert.IsTrue(policy.CanRetry);
            Assert.AreEqual(3.0f, policy.RecordDisconnect("ABCD12"), 0.01f);
            Assert.AreEqual(6.0f, policy.RecordDisconnect("ABCD12"), 0.01f);
            Assert.AreEqual(-1f, policy.RecordDisconnect("ABCD12"), 0.01f);
            Assert.IsFalse(policy.CanRetry);

            policy.RecordReconnectSuccess();
            Assert.IsTrue(policy.CanRetry);
        }

        [Test]
        public void GraphicsQualityProfiles_AutoResolution_Fps_AndVfxBudgets()
        {
            Assert.AreEqual(GraphicsQualityPreset.Low, GraphicsQualitySettings.ResolveEffectivePreset(GraphicsQualityPreset.Auto, 2048, 4));
            Assert.AreEqual(GraphicsQualityPreset.Medium, GraphicsQualitySettings.ResolveEffectivePreset(GraphicsQualityPreset.Auto, 4096, 8));
            Assert.AreEqual(GraphicsQualityPreset.High, GraphicsQualitySettings.ResolveEffectivePreset(GraphicsQualityPreset.Auto, 8192, 8));

            GraphicsQualitySettings.TargetFps = 30;
            Assert.AreEqual(30, Application.targetFrameRate);
            GraphicsQualitySettings.TargetFps = 60;
            Assert.AreEqual(60, Application.targetFrameRate);

            var vfxGo = Track(new GameObject("VfxP9", typeof(VFXManager)));
            var vfx = vfxGo.GetComponent<VFXManager>();
            GraphicsQualitySettings.Preset = GraphicsQualityPreset.Low;
            GraphicsQualitySettings.AmbientEffectsEnabled = false;
            vfx.ApplyQualityBudget(GraphicsQualitySettings.GetParticleBudget(GraphicsQualitySettings.GetEffectivePreset()), GraphicsQualitySettings.AmbientEffectsEnabled);
            Assert.AreEqual(20, vfx.MaxParticleBudget);
            Assert.IsFalse(vfx.AmbientEnabled);
            Assert.AreEqual(48, GraphicsQualitySettings.GetParticleBudget(GraphicsQualityPreset.Medium));
            Assert.AreEqual(96, GraphicsQualitySettings.GetParticleBudget(GraphicsQualityPreset.High));
        }

        [Test]
        public void PerformanceSystems_EntityRegistry_DistanceActivation_AndSpriteAtlases()
        {
            Assert.IsTrue(DistanceActivationController.EvaluateActivation(0f, 10f, 28f, true));
            Assert.IsFalse(DistanceActivationController.EvaluateActivation(0f, 35f, 28f, true));
            // Hysteresis: must be within radius - 2 (26f) to re-enable
            Assert.IsFalse(DistanceActivationController.EvaluateActivation(0f, 27f, 28f, false));
            Assert.IsTrue(DistanceActivationController.EvaluateActivation(0f, 25f, 28f, false));

            string[] atlases =
            {
                "Assets/_Project/Art/Atlases/Characters_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/Town_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/UI_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/World_Atlas.spriteatlasv2"
            };
            foreach (string path in atlases)
            {
                Assert.IsTrue(File.Exists(path), $"Missing SpriteAtlas: {path}");
            }
        }

        [Test]
        public void AndroidPlayerSettings_MeetProductionAndPlayStoreBaseline()
        {
            var androidTarget = UnityEditor.Build.NamedBuildTarget.Android;
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(androidTarget));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.IsTrue(PlayerSettings.stripEngineCode);
            Assert.IsTrue(PlayerSettings.Android.forceInternetPermission);
            Assert.AreEqual("com.jhonatan.pixelfrontier", PlayerSettings.GetApplicationIdentifier(androidTarget));
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft || PlayerSettings.allowedAutorotateToLandscapeRight);
            Assert.AreEqual(AndroidSdkVersions.AndroidApiLevel26, PlayerSettings.Android.minSdkVersion);

            string androidDefines = PlayerSettings.GetScriptingDefineSymbols(androidTarget);
            string standaloneDefines = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone);
            Assert.IsFalse(androidDefines.Contains("SENTIS_ANALYTICS_ENABLED"), "SENTIS_ANALYTICS_ENABLED must be removed from Android defines.");
            Assert.IsFalse(standaloneDefines.Contains("SENTIS_ANALYTICS_ENABLED"), "SENTIS_ANALYTICS_ENABLED must be removed from Standalone defines.");

            Assert.IsNotNull(GraphicsSettings.defaultRenderPipeline, "GraphicsSettings.defaultRenderPipeline must be assigned.");

            Assert.IsTrue(File.Exists("Assets/_Project/link.xml"), "Missing Assets/_Project/link.xml");
            string linkXml = File.ReadAllText("Assets/_Project/link.xml");
            Assert.IsTrue(linkXml.Contains("PixelFrontier.Gameplay"));
            Assert.IsTrue(linkXml.Contains("Unity.Netcode.Runtime"));
            Assert.IsTrue(linkXml.Contains("Unity.Services.Core"));

            string[] atlases =
            {
                "Assets/_Project/Art/Atlases/Characters_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/Town_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/UI_Atlas.spriteatlasv2",
                "Assets/_Project/Art/Atlases/World_Atlas.spriteatlasv2"
            };
            foreach (string path in atlases)
            {
                var imp = AssetImporter.GetAtPath(path) as SpriteAtlasImporter;
                Assert.IsNotNull(imp, $"Missing SpriteAtlasImporter: {path}");
                Assert.AreEqual(FilterMode.Point, imp.textureSettings.filterMode, path);
                var androidPlatform = imp.GetPlatformSettings("Android");
                Assert.IsTrue(androidPlatform.overridden, path);
                Assert.AreEqual(TextureImporterFormat.ASTC_4x4, androidPlatform.format, path);
            }
        }

        [Test]
        public void EntityRegistry_ObjectPool_And_OddResolutionGuard_WorkCorrectly()
        {
            var trapGo = Track(new GameObject("RegTrap", typeof(TrapBase)));
            var trap = trapGo.GetComponent<TrapBase>();
            trap.InitializeForTests(TrapType.WoodWall, 50, 0);
            Assert.Contains(trap, (System.Collections.ICollection)EntityRegistry.Traps);

            var nodeGo = Track(new GameObject("RegNode", typeof(ResourceNode)));
            var node = nodeGo.GetComponent<ResourceNode>();
            node.ConfigureToolRequirement(ToolType.Any, 0, 25);
            Assert.Contains(node, (System.Collections.ICollection)EntityRegistry.ResourceNodes);

            var playerGo = Track(new GameObject("RegPlayer", typeof(PlayerStats)));
            var ps = playerGo.GetComponent<PlayerStats>();
            ps.InitializeVitals();
            Assert.AreSame(ps, EntityRegistry.GetPlayerStats());
            Assert.AreSame(playerGo.transform, EntityRegistry.GetPlayerTransform());

            var poolGo = Track(new GameObject("RegPool"));
            var pool = poolGo.AddComponent<ObjectPool>();
            var prefab = Track(new GameObject("PooledProjPrefab", typeof(EnemyProjectile)));
            prefab.SetActive(false);

            GameObject instA = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
            Assert.AreEqual(1, pool.ActiveTotalCount);
            Assert.AreEqual(1, pool.GetActiveCount(prefab));
            Assert.AreEqual(1, pool.DespawnAllActive());
            Assert.AreEqual(0, pool.ActiveTotalCount);
            Assert.AreEqual(0, pool.GetActiveCount(prefab));

            GameObject instB = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
            Assert.AreSame(instA, instB);
            pool.ClearPool(prefab);
            Assert.AreEqual(0, pool.ActiveTotalCount);
            Assert.AreEqual(0, pool.GetActiveCount(prefab));

            pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
            pool.ClearAllPools();
            Assert.AreEqual(0, pool.ActiveTotalCount);

            Assert.IsTrue(CameraFollow2D.NeedsOddResolutionGuard(1365, 768));
            Assert.IsTrue(CameraFollow2D.NeedsOddResolutionGuard(1920, 1081));
            Assert.IsFalse(CameraFollow2D.NeedsOddResolutionGuard(1920, 1080));
            Assert.IsFalse(CameraFollow2D.NeedsOddResolutionGuard(2400, 1080));
        }
    }
}
