using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Core.CloudSave;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Multiplayer;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.UI;
using PixelFrontier.World;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase5BCloudCoopTests
    {
        private readonly List<UnityEngine.Object> _created = new();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            CoopRuntimeBridge.ClearSession();
            CoopDifficultyScaler.ResetToSolo();
        }

        [TearDown]
        public void TearDown()
        {
            CoopRuntimeBridge.ClearSession();
            CoopDifficultyScaler.ResetToSolo();
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            EventBus.ClearAll();
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _created.Add(obj);
            return obj;
        }

        private static PlayerSaveData MakeSave(long timestampMs, int level, int gold, int woodQty, int completedQuests)
        {
            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.lastSavedUtcUnixMs = timestampMs;
            save.level = level;
            save.gold = gold;
            if (woodQty > 0)
            {
                save.inventory.Add(new InventorySlotSaveData { itemId = "wood", quantity = woodQty });
            }
            for (int i = 0; i < completedQuests; i++)
            {
                save.completedQuestIds.Add($"quest_{i + 1}");
            }
            return save;
        }

        [Test]
        public void CloudSaveConflictResolver_LocalNewerWithHigherOrEqualProgress_ChoosesUseLocal()
        {
            PlayerSaveData local = MakeSave(20000, level: 5, gold: 400, woodQty: 25, completedQuests: 3);
            PlayerSaveData cloud = MakeSave(10000, level: 3, gold: 150, woodQty: 10, completedQuests: 1);

            CloudConflictReport report = CloudSaveConflictResolver.Resolve(local, cloud);
            Assert.AreEqual(CloudConflictDecision.UseLocal, report.Decision);
            Assert.Greater(report.LocalProgressScore, report.CloudProgressScore);
        }

        [Test]
        public void CloudSaveConflictResolver_CloudNewerWithHigherOrEqualProgress_ChoosesUseCloud()
        {
            PlayerSaveData local = MakeSave(10000, level: 2, gold: 100, woodQty: 8, completedQuests: 1);
            PlayerSaveData cloud = MakeSave(30000, level: 7, gold: 900, woodQty: 40, completedQuests: 4);

            CloudConflictReport report = CloudSaveConflictResolver.Resolve(local, cloud);
            Assert.AreEqual(CloudConflictDecision.UseCloud, report.Decision);
            Assert.Greater(report.CloudProgressScore, report.LocalProgressScore);
        }

        [Test]
        public void CloudSaveConflictResolver_EmptyLocalNewerThanAdvancedCloud_ProtectsCloudAndChoosesUseCloud()
        {
            // Fresh reinstall on new device has newer timestamp but zero progress -> must NEVER overwrite advanced cloud!
            PlayerSaveData emptyLocal = PlayerSaveData.CreateDefault();
            emptyLocal.lastSavedUtcUnixMs = 999999;

            PlayerSaveData advancedCloud = MakeSave(50000, level: 10, gold: 1200, woodQty: 50, completedQuests: 5);

            Assert.IsTrue(CloudSaveConflictResolver.IsEffectivelyEmpty(emptyLocal));
            Assert.IsFalse(CloudSaveConflictResolver.IsEffectivelyEmpty(advancedCloud));

            CloudConflictReport report = CloudSaveConflictResolver.Resolve(emptyLocal, advancedCloud);
            Assert.AreEqual(CloudConflictDecision.UseCloud, report.Decision);
        }

        [Test]
        public void CloudSaveConflictResolver_EmptyCloudNewerThanAdvancedLocal_ProtectsLocalAndChoosesUseLocal()
        {
            PlayerSaveData advancedLocal = MakeSave(50000, level: 8, gold: 700, woodQty: 30, completedQuests: 3);
            PlayerSaveData emptyCloud = PlayerSaveData.CreateDefault();
            emptyCloud.lastSavedUtcUnixMs = 999999;

            CloudConflictReport report = CloudSaveConflictResolver.Resolve(advancedLocal, emptyCloud);
            Assert.AreEqual(CloudConflictDecision.UseLocal, report.Decision);
        }

        [Test]
        public void CloudSaveConflictResolver_AmbiguousNewerTimestampVsHigherProgress_ReturnsManualConflict()
        {
            // Local was saved more recently, but Cloud has strictly higher progression -> require user choice!
            PlayerSaveData local = MakeSave(50000, level: 3, gold: 150, woodQty: 10, completedQuests: 1);
            PlayerSaveData cloud = MakeSave(40000, level: 9, gold: 1500, woodQty: 60, completedQuests: 5);

            CloudConflictReport report = CloudSaveConflictResolver.Resolve(local, cloud);
            Assert.AreEqual(CloudConflictDecision.ManualConflict, report.Decision);
        }

        [Test]
        public void CloudSaveManager_WithLocalMockProvider_UploadsDownloadsAndResolvesManualConflict()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pf_cloud_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var gmGo = Track(new GameObject("GameManager"));
                var gm = gmGo.AddComponent<GameManager>();
                gm.InitializeServices(tempDir);

                PlayerSaveData local = MakeSave(50000, level: 3, gold: 120, woodQty: 12, completedQuests: 1);
                gm.ApplyExternalSaveData(local);

                var mock = new LocalMockCloudSaveProvider(isAvailable: true);
                PlayerSaveData cloud = MakeSave(40000, level: 10, gold: 1800, woodQty: 75, completedQuests: 5);
                mock.SeedSave(CloudSaveManager.DefaultCloudSlotKey, cloud);

                var cloudGo = Track(new GameObject("CloudSaveManager"));
                var cloudMgr = cloudGo.AddComponent<CloudSaveManager>();
                cloudMgr.SetProvider(mock);

                bool conflictEventFired = false;
                EventBus.Subscribe<CloudSyncConflictEvent>(_ => conflictEventFired = true);

                CloudConflictReport report = cloudMgr.SyncNowAsync().GetAwaiter().GetResult();
                Assert.AreEqual(CloudConflictDecision.ManualConflict, report.Decision);
                Assert.IsTrue(conflictEventFired);
                Assert.IsTrue(cloudMgr.HasPendingConflict);

                // Resolve choosing Cloud -> local GameManager save must now match Cloud level/gold
                CloudSaveOpResult resolved = cloudMgr.ResolvePendingConflictAsync(keepLocal: false).GetAwaiter().GetResult();
                Assert.IsTrue(resolved.Success);
                Assert.AreEqual(CloudSyncState.Synced, cloudMgr.CurrentState);
                Assert.AreEqual(10, gm.CurrentSaveData.level);
                Assert.AreEqual(1800, gm.CurrentSaveData.gold);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void CoopDifficultyScaler_SoloIs1x_AndTwoThreeFourPlayersStrictlyCapAt2x()
        {
            // GDD §4.2 exact specification: 1 player = 1.0x, 2/3/4 players = strict 2.0x cap
            Assert.AreEqual(1.0f, CoopDifficultyScaler.GetEnemyHealthMultiplier(1), 0.0001f);
            Assert.AreEqual(2.0f, CoopDifficultyScaler.GetEnemyHealthMultiplier(2), 0.0001f);
            Assert.AreEqual(2.0f, CoopDifficultyScaler.GetEnemyHealthMultiplier(3), 0.0001f);
            Assert.AreEqual(2.0f, CoopDifficultyScaler.GetEnemyHealthMultiplier(4), 0.0001f);
            Assert.AreEqual(2.0f, CoopDifficultyScaler.GetEnemyHealthMultiplier(8), 0.0001f); // clamped to 4 -> still 2.0x

            Assert.AreEqual(100, CoopDifficultyScaler.ScaleMaxHP(100, 1));
            Assert.AreEqual(200, CoopDifficultyScaler.ScaleMaxHP(100, 2));
            Assert.AreEqual(200, CoopDifficultyScaler.ScaleMaxHP(100, 3));
            Assert.AreEqual(200, CoopDifficultyScaler.ScaleMaxHP(100, 4));
            Assert.AreEqual(440, CoopDifficultyScaler.ScaleMaxHP(220, 4)); // Boss 220 HP -> 440 HP exact

            // Verify live EnemyAI scales HP cleanly when CoopDifficultyScaler changes
            var enemyGo = Track(new GameObject("TestEnemy", typeof(Rigidbody2D)));
            var enemy = enemyGo.AddComponent<EnemyAI>();
            enemy.ApplyCoopDifficultyScale(1);
            int soloHp = enemy.EffectiveMaxHP;
            enemy.ApplyCoopDifficultyScale(3);
            Assert.AreEqual(soloHp * 2, enemy.EffectiveMaxHP);
            enemy.ApplyCoopDifficultyScale(4);
            Assert.AreEqual(soloHp * 2, enemy.EffectiveMaxHP);
        }

        [Test]
        public void CoopSessionManager_SimulatedRoomSlotsAndReset_UpdatesDifficultyAndReturnsCleanlyToSolo()
        {
            Assert.AreEqual("ABC123", CoopSessionManager.NormalizeRoomCode(" abc-123 "));

            var mgrGo = Track(new GameObject("CoopSessionManager"));
            var mgr = mgrGo.AddComponent<CoopSessionManager>();

            int eventCount = 0;
            EventBus.Subscribe<CoopSessionStateChangedEvent>(_ => eventCount++);

            mgr.ApplySimulatedSessionStateForTests(
                asHost: true,
                roomCode: "px429z",
                roomName: "Sala Prueba",
                new CoopPlayerSlotInfo("p1", "HostHero", "Vanguard", isHost: true, isLocal: true),
                new CoopPlayerSlotInfo("p2", "AllyMage", "Mystic", isHost: false, isLocal: false),
                new CoopPlayerSlotInfo("p3", "AllyTwo", "Vanguard", isHost: false, isLocal: false));

            Assert.IsTrue(mgr.IsInSession);
            Assert.IsTrue(mgr.IsHost);
            Assert.AreEqual("PX429Z", mgr.ActiveRoomCode);
            Assert.AreEqual(3, mgr.ActivePlayerCount);
            Assert.AreEqual(3, mgr.PlayerSlots.Count);
            Assert.IsTrue(CoopRuntimeBridge.IsCoopSessionActive);
            Assert.IsTrue(CoopRuntimeBridge.IsHost);
            Assert.AreEqual(2.0f, CoopDifficultyScaler.CurrentEnemyHealthMultiplier, 0.0001f);
            Assert.GreaterOrEqual(eventCount, 1);

            // Clean disconnect / reset restores Solo 1.0x
            mgr.ResetSessionStateForTests();
            Assert.IsFalse(mgr.IsInSession);
            Assert.AreEqual(1, mgr.ActivePlayerCount);
            Assert.IsFalse(CoopRuntimeBridge.IsCoopSessionActive);
            Assert.AreEqual(1.0f, CoopDifficultyScaler.CurrentEnemyHealthMultiplier, 0.0001f);
        }

        [Test]
        public void NetworkSessionState_WorldIdAndSeedSync_UpdatesBridgeAndGeneratesIdenticalLayout()
        {
            var syncedEvents = new List<CoopWorldStateSyncedEvent>();
            EventBus.Subscribe<CoopWorldStateSyncedEvent>(e => syncedEvents.Add(e));

            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
            NetworkSessionState.ApplySimulatedWorldSyncForTests("world_inferno_exp", 778899, "03_Exploration");

            Assert.IsTrue(CoopRuntimeBridge.HasSyncedWorldState);
            Assert.AreEqual("world_inferno_exp", CoopRuntimeBridge.ActiveWorldId);
            Assert.AreEqual(778899, CoopRuntimeBridge.ActiveWorldSeed);
            Assert.AreEqual("03_Exploration", CoopRuntimeBridge.ActiveSceneName);
            Assert.AreEqual(1, syncedEvents.Count);

            // Both Host and Client using synced ActiveWorldSeed generate 100% identical terrain/platforms/chests
            GeneratedWorldLayout hostLayout = WorldGenerator.GenerateLayout(CoopRuntimeBridge.ActiveWorldSeed, 28f, 3, 2);
            GeneratedWorldLayout clientLayout = WorldGenerator.GenerateLayout(CoopRuntimeBridge.ActiveWorldSeed, 28f, 3, 2);
            Assert.AreEqual(hostLayout.Platforms.Count, clientLayout.Platforms.Count);
            Assert.AreEqual(hostLayout.ChestXs.Count, clientLayout.ChestXs.Count);
            for (int i = 0; i < hostLayout.Platforms.Count; i++)
            {
                Assert.AreEqual(hostLayout.Platforms[i].X, clientLayout.Platforms[i].X, 0.0001f);
                Assert.AreEqual(hostLayout.Platforms[i].Y, clientLayout.Platforms[i].Y, 0.0001f);
            }
            for (int i = 0; i < hostLayout.ChestXs.Count; i++)
            {
                Assert.AreEqual(hostLayout.ChestXs[i], clientLayout.ChestXs[i], 0.0001f);
            }
        }

        [Test]
        public void CoopDeath_IndividualDownedDoesNotWipe_RevivesInPlace_AndAllDownedTriggersTeamWipe()
        {
            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
            bool? reportedDowned = null;
            CoopRuntimeBridge.OnLocalPlayerDownedChanged = d => reportedDowned = d;

            var playerGo = Track(new GameObject("TestCoopPlayer"));
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.InitializeVitals();

            // Lethal hit puts local player in Downed/Ghost state (10s auto-revive timer)
            bool killed = stats.ApplyDirectDamage(999);
            Assert.IsTrue(killed);
            Assert.IsFalse(stats.IsAlive);
            Assert.IsTrue(stats.IsDowned);
            Assert.AreEqual(true, reportedDowned);
            Assert.Greater(stats.RemainingRespawnSeconds, 5f);

            // Only 1 of 2 players downed -> NO Team Wipe
            Assert.IsFalse(NetworkSessionState.ShouldTriggerTeamWipe(connectedPlayerCount: 2, downedPlayerCount: 1));
            // Both players downed simultaneously -> Team Wipe triggered!
            Assert.IsTrue(NetworkSessionState.ShouldTriggerTeamWipe(connectedPlayerCount: 2, downedPlayerCount: 2));

            // Teammate presses [E] Revivir -> local player revives in place with 50% HP
            stats.ReviveInPlaceInCoop(0.5f, "HostHero");
            Assert.IsTrue(stats.IsAlive);
            Assert.IsFalse(stats.IsDowned);
            Assert.AreEqual(false, reportedDowned);
            Assert.AreEqual(Mathf.RoundToInt(stats.MaxHP * 0.5f), stats.CurrentHP);
        }

        [Test]
        public void PauseMenuUI_InCoopMode_KeepsTimeScaleAtOneAndPausesLocalInputOnly()
        {
            Time.timeScale = 1f;
            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: true, playerCount: 2);

            var pauseGo = Track(new GameObject("TestPauseMenu"));
            pauseGo.SetActive(false);
            var pause = pauseGo.AddComponent<PauseMenuUI>();

            pause.OpenPause();
            Assert.IsTrue(pause.IsPaused);
            Assert.IsTrue(CoopRuntimeBridge.IsLocalInputPaused);
            Assert.AreEqual(1f, Time.timeScale, 0.0001f); // Must NEVER freeze timeScale in Co-op!

            pause.ResumeGame();
            Assert.IsFalse(pause.IsPaused);
            Assert.IsFalse(CoopRuntimeBridge.IsLocalInputPaused);
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        }

        [Test]
        public void FriendsManager_AddAcceptPresenceAndOneClickJoinCode_WorksWithMockProvider()
        {
            var mock = new LocalMockFriendsProvider(isAvailable: true, initialTag: "HeroHost#1001");
            var mgrGo = Track(new GameObject("FriendsManager"));
            var mgr = mgrGo.AddComponent<FriendsManager>();
            mgr.SetProvider(mock);

            FriendsOperationResult initRes = mgr.EnsureInitializedAsync().GetAwaiter().GetResult();
            Assert.IsTrue(initRes.Success);
            Assert.AreEqual("HeroHost#1001", mgr.LocalPlayerTag);

            // Rename player tag
            FriendsOperationResult renameRes = mgr.UpdatePlayerNameAsync("VanguardOne").GetAwaiter().GetResult();
            Assert.IsTrue(renameRes.Success);
            Assert.AreEqual("VanguardOne#1001", mgr.LocalPlayerTag);

            // Receive incoming request and accept it
            mock.SimulateIncomingRequest("friend_42", "AllyMystic#4242");
            Assert.AreEqual(1, mgr.IncomingRequests.Count);
            FriendsOperationResult acceptRes = mgr.AcceptIncomingRequestAsync("friend_42").GetAwaiter().GetResult();
            Assert.IsTrue(acceptRes.Success);
            Assert.AreEqual(0, mgr.IncomingRequests.Count);
            Assert.AreEqual(1, mgr.Friends.Count);

            // Publish local Co-op presence JSON and verify exact serialization
            mgr.PublishCurrentPresenceAsync(true, "ROOM99", "Caverna Infernal", 2, 4).GetAwaiter().GetResult();
            FriendActivityPayload parsedLocal = FriendActivityPayload.FromJson(mock.LastPublishedActivityJson);
            Assert.IsTrue(parsedLocal.inCoop);
            Assert.AreEqual("ROOM99", parsedLocal.lobbyCode);
            Assert.AreEqual("Caverna Infernal", parsedLocal.worldName);
            Assert.AreEqual(2, parsedLocal.playerCount);
            Assert.AreEqual(4, parsedLocal.maxPlayers);

            // Friend enters a Co-op room -> 1-click Join resolves exact lobbyCode
            mock.SimulateFriendPresenceUpdate("friend_42", true, new FriendActivityPayload(true, "JOIN77", "Tundra Nevada", 2, 4));
            FriendEntryInfo friend = mgr.Friends[0];
            Assert.AreEqual(FriendPresenceStatus.OnlineCoop, friend.Status);
            Assert.IsTrue(friend.CanJoinCoop);

            string joinedCode = null;
            FriendsManager.OnJoinRoomByCodeRequested = (code, playerName) =>
            {
                joinedCode = code;
                return Task.FromResult(true);
            };
            try
            {
                FriendsOperationResult joinRes = mgr.JoinFriendCoopAsync(friend).GetAwaiter().GetResult();
                Assert.IsTrue(joinRes.Success);
                Assert.AreEqual("JOIN77", joinedCode);
            }
            finally
            {
                FriendsManager.OnJoinRoomByCodeRequested = null;
            }
        }

        [Test]
        public void PlayerController_DoubleJump_AllowsSecondMidAirJumpBlocksThirdAndResetsOnGround()
        {
            int jumpsRemaining = 2;
            float coyoteTimer = 0.11f;

            // 1st jump (from ground / coyote time)
            bool firstOk = PlayerController.TryConsumeJump(ref jumpsRemaining, ref coyoteTimer, 2, 12.2f, 0.92f, out float vy1, out bool isDouble1);
            Assert.IsTrue(firstOk);
            Assert.IsFalse(isDouble1);
            Assert.AreEqual(12.2f, vy1, 0.001f);
            Assert.AreEqual(1, jumpsRemaining);
            Assert.AreEqual(0f, coyoteTimer, 0.0001f);

            // 2nd jump (mid-air double jump)
            bool secondOk = PlayerController.TryConsumeJump(ref jumpsRemaining, ref coyoteTimer, 2, 12.2f, 0.92f, out float vy2, out bool isDouble2);
            Assert.IsTrue(secondOk);
            Assert.IsTrue(isDouble2);
            Assert.AreEqual(12.2f * 0.92f, vy2, 0.001f);
            Assert.AreEqual(0, jumpsRemaining);

            // 3rd jump in mid-air must be rejected
            bool thirdOk = PlayerController.TryConsumeJump(ref jumpsRemaining, ref coyoteTimer, 2, 12.2f, 0.92f, out float vy3, out bool isDouble3);
            Assert.IsFalse(thirdOk);
            Assert.AreEqual(0f, vy3, 0.001f);
            Assert.IsFalse(isDouble3);

            // Landing resets coyote time & jumpsRemaining -> can jump twice again
            jumpsRemaining = 2;
            coyoteTimer = 0.11f;
            bool afterLandOk = PlayerController.TryConsumeJump(ref jumpsRemaining, ref coyoteTimer, 2, 12.2f, 0.92f, out _, out bool afterLandDouble);
            Assert.IsTrue(afterLandOk);
            Assert.IsFalse(afterLandDouble);
            Assert.AreEqual(1, jumpsRemaining);
        }

        [Test]
        public void UIModalLayout_FitsInsideParentAndRescalesWhenParentChanges()
        {
            var parent = (RectTransform)Track(new GameObject("SafeArea", typeof(RectTransform))).transform;
            var panel = (RectTransform)Track(new GameObject("Modal", typeof(RectTransform))).transform;
            panel.SetParent(parent, false);
            panel.sizeDelta = new Vector2(920f, 560f);

            parent.sizeDelta = new Vector2(1920f, 1080f);
            UIStyleToolkit.ApplyMobileModalLayout(panel);
            Assert.Greater(panel.localScale.x, 1.35f);

            parent.sizeDelta = new Vector2(480f, 270f);
            UIStyleToolkit.ApplyMobileModalLayout(panel);
            Vector2 visibleSize = Vector2.Scale(panel.rect.size, (Vector2)panel.localScale);
            Assert.LessOrEqual(visibleSize.x, parent.rect.width);
            Assert.LessOrEqual(visibleSize.y, parent.rect.height);
            Assert.AreEqual(panel.localScale.x, panel.localScale.y);
            Assert.AreEqual(Vector2.zero, panel.anchoredPosition);
        }

        [Test]
        public void UIModalManager_OpenModal_EnforcesExclusivityBackdropAndFrontZOrder()
        {
            var canvasGo = Track(new GameObject("TestCanvas", typeof(RectTransform)));
            var bgBtn = Track(new GameObject("BackgroundButton", typeof(RectTransform)));
            bgBtn.transform.SetParent(canvasGo.transform, false);

            var backdrop = Track(new GameObject("ModalBackdrop", typeof(RectTransform)));
            backdrop.transform.SetParent(canvasGo.transform, false);

            var modalA = Track(new GameObject("SettingsPanel", typeof(RectTransform)));
            modalA.transform.SetParent(canvasGo.transform, false);
            modalA.SetActive(false);

            var modalB = Track(new GameObject("CoopLobbyPanel", typeof(RectTransform)));
            modalB.transform.SetParent(canvasGo.transform, false);
            modalB.SetActive(false);

            var mgr = canvasGo.AddComponent<UIModalManager>();
            mgr.InitializeForTests(backdrop, null, modalA, modalB);

            // Opening modalA activates backdrop behind modalA and brings modalA to front above BackgroundButton
            mgr.OpenModal(modalA);
            Assert.IsTrue(modalA.activeSelf);
            Assert.IsFalse(modalB.activeSelf);
            Assert.IsTrue(backdrop.activeSelf);
            Assert.AreSame(modalA, mgr.ActiveModal);
            Assert.Greater(backdrop.transform.GetSiblingIndex(), bgBtn.transform.GetSiblingIndex());
            Assert.Greater(modalA.transform.GetSiblingIndex(), backdrop.transform.GetSiblingIndex());

            // Opening modalB automatically closes modalA and places modalB on top of backdrop
            mgr.OpenModal(modalB);
            Assert.IsFalse(modalA.activeSelf);
            Assert.IsTrue(modalB.activeSelf);
            Assert.IsTrue(backdrop.activeSelf);
            Assert.AreSame(modalB, mgr.ActiveModal);
            Assert.Greater(modalB.transform.GetSiblingIndex(), backdrop.transform.GetSiblingIndex());

            // Closing modalB hides backdrop cleanly
            mgr.CloseModal(modalB);
            Assert.IsFalse(modalB.activeSelf);
            Assert.IsFalse(backdrop.activeSelf);
            Assert.IsFalse(mgr.HasOpenModal);
        }

        [Test]
        public void CreativeItemsUI_GrantItemAndCurrencyBoost_AddsItemsAndCurrenciesToInventoryAndSave()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pf_creative_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var gmGo = Track(new GameObject("GameManager"));
                var gm = gmGo.AddComponent<GameManager>();
                gm.InitializeServices(tempDir);
                int startGold = gm.CurrentSaveData.gold;
                int startTokens = gm.CurrentSaveData.survivalTokens;
                int startGems = gm.CurrentSaveData.gems;

                var sword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
                sword.itemId = "test_master_sword";
                sword.displayName = "Espada Maestra";
                sword.category = ItemCategory.Weapon;
                sword.rarity = ItemRarity.Master;
                sword.maxStack = 10;

                var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
                wood.itemId = "test_wood";
                wood.displayName = "Madera";
                wood.category = ItemCategory.Material;
                wood.maxStack = 99;

                var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
                db.items = new List<ItemDataSO> { sword, wood };

                var invGo = Track(new GameObject("InventoryManager"));
                var inv = invGo.AddComponent<InventoryManager>();
                inv.InitializeForTests(db);

                var cuiGo = Track(new GameObject("CreativeItemsUI"));
                var cui = cuiGo.AddComponent<CreativeItemsUI>();
                cui.InitializeForTests(db, inv, gm);

                Assert.AreEqual(2, cui.GetFilteredItems(CreativeCategoryFilter.All).Count);
                Assert.AreEqual(1, cui.GetFilteredItems(CreativeCategoryFilter.Equipment).Count);
                Assert.AreEqual(1, cui.GetFilteredItems(CreativeCategoryFilter.Materials).Count);

                Assert.IsTrue(cui.GrantItem(sword, 1));
                Assert.IsTrue(cui.GrantItem(wood, 10));
                Assert.AreEqual(1, inv.GetItemCount("test_master_sword"));
                Assert.AreEqual(10, inv.GetItemCount("test_wood"));

                Assert.IsTrue(cui.GrantCurrencyBoost(1000, 100, 100));
                Assert.AreEqual(startGold + 1000, gm.CurrentSaveData.gold);
                Assert.AreEqual(startTokens + 100, gm.CurrentSaveData.survivalTokens);
                Assert.AreEqual(startGems + 100, gm.CurrentSaveData.gems);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void NetworkPlayerSync_RemotePetSync_AppliesEvolvedSpriteScaleAndPassiveSummary()
        {
            var baseTex = Track(new Texture2D(16, 16));
            var evoTex = Track(new Texture2D(16, 16));
            Sprite baseSprite = Track(Sprite.Create(baseTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16));
            Sprite evoSprite = Track(Sprite.Create(evoTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16));

            var petData = Track(ScriptableObject.CreateInstance<PetDataSO>());
            petData.petId = "pet_slime";
            petData.displayName = "Slime Aliado";
            petData.evolvedDisplayName = "Rey Slime Mini";
            petData.baseSprite = baseSprite;
            petData.evolvedSprite = evoSprite;
            petData.evolveLevel = 10;
            petData.passiveType = PetPassiveType.BonusDefense;
            petData.passiveValue = 5f;

            var petDb = Track(ScriptableObject.CreateInstance<PetDatabaseSO>());
            petDb.pets = new List<PetDataSO> { petData };

            // Clear passive descriptions verified
            StringAssert.Contains("+5 DEF", petData.GetPassiveSummaryForLevel(1));
            StringAssert.Contains("+8 DEF", petData.GetPassiveSummaryForLevel(10));

            var avatarGo = Track(new GameObject("RemoteAvatar"));
            var sync = avatarGo.AddComponent<NetworkPlayerSync>();
            var petRoot = Track(new GameObject("RemotePetVisual"));
            petRoot.transform.SetParent(avatarGo.transform, false);
            var petSr = petRoot.AddComponent<SpriteRenderer>();
            sync.ConfigureRemotePetVisualForTests(petRoot, petSr, petDb);

            // Base pet Lv.3 (proportional scale = visualScale default 0.65f)
            sync.ApplyRemotePetVisual("pet_slime", level: 3, evolved: false, new Vector2(4f, 2f), flipX: true, petDb);
            Assert.IsTrue(petRoot.activeSelf);
            Assert.AreSame(baseSprite, petSr.sprite);
            Assert.IsTrue(petSr.flipX);
            Assert.AreEqual(petData.GetEffectiveScale(3), petRoot.transform.localScale.x, 0.001f);

            // Evolved pet Lv.10 switches sprite and scales proportionally (+16% over base visualScale)
            sync.ApplyRemotePetVisual("pet_slime", level: 10, evolved: true, new Vector2(6f, 2.5f), flipX: false, petDb);
            Assert.AreSame(evoSprite, petSr.sprite);
            Assert.IsFalse(petSr.flipX);
            Assert.AreEqual(petData.GetEffectiveScale(10), petRoot.transform.localScale.x, 0.001f);

            // Unequipped pet hides visual cleanly
            sync.ApplyRemotePetVisual(string.Empty, level: 1, evolved: false, Vector2.zero, false, petDb);
            Assert.IsFalse(petRoot.activeSelf);
        }

        [Test]
        public void FriendsManager_SendFriendRequestFromRoomById_SendsOneClickRequestAndMarksPending()
        {
            var mock = new LocalMockFriendsProvider(isAvailable: true, initialTag: "HostPlayer#1001");
            var mgrGo = Track(new GameObject("FriendsManager"));
            var mgr = mgrGo.AddComponent<FriendsManager>();
            mgr.SetProvider(mock);
            mgr.EnsureInitializedAsync().GetAwaiter().GetResult();

            Assert.IsFalse(mgr.IsAlreadyFriendOrPending("ugs_teammate_77", "AllyRanger#7777"));

            FriendsOperationResult res = mgr.SendFriendRequestFromRoomAsync("ugs_teammate_77", "AllyRanger#7777").GetAwaiter().GetResult();
            Assert.IsTrue(res.Success);
            Assert.AreEqual(1, mgr.OutgoingRequests.Count);
            Assert.AreEqual("ugs_teammate_77", mgr.OutgoingRequests[0].MemberId);
            Assert.IsTrue(mgr.IsAlreadyFriendOrPending("ugs_teammate_77", "AllyRanger#7777"));
        }

        // ==================== v0.6.3 TESTS ====================

        [Test]
        public void InventoryManager_Row1Backpack_LinksDirectlyToHotbarAndConsumesOnUse()
        {
            var potion = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            potion.itemId = "minor_hp_potion";
            potion.displayName = "Poción Salud";
            potion.category = ItemCategory.Consumable;
            potion.maxStack = 99;
            potion.healAmount = 30;

            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood";
            wood.displayName = "Madera";
            wood.category = ItemCategory.Material;
            wood.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { potion, wood };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvRow1"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // Place wood in slot 0 and potion in Row 2 (index 6)
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, wood, 10);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 6, potion, 3);

            // Row 1 slot 0 reflects wood automatically in Linked Hotbar
            Assert.AreSame(wood, inv.GetLinkedHotbarSlot(0).item);
            Assert.IsTrue(inv.GetLinkedHotbarSlot(2).IsEmpty);

            // Drag/Move potion from Row 2 (6) to Row 1 (2) -> immediately appears in Hotbar slot 3 (index 2)!
            Assert.IsTrue(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 6, InventoryContainerType.Backpack, 2));
            Assert.AreSame(potion, inv.GetLinkedHotbarSlot(2).item);
            Assert.AreEqual(3, inv.GetLinkedHotbarSlot(2).quantity);

            // Using Hotbar slot 2 heals injured player and consumes 1 potion directly from Backpack[2]
            var playerGo = Track(new GameObject("HeroRow1"));
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.InitializeVitals();
            var dmg = new DamageInfo(45, 1f, 1f, 0f, null);
            stats.TakeDamage(in dmg);
            int hpBefore = stats.CurrentHP;

            Assert.IsTrue(inv.UseHotbarSlot(2, stats, out _));
            Assert.Greater(stats.CurrentHP, hpBefore);
            Assert.AreEqual(2, inv.GetSlot(InventoryContainerType.Backpack, 2).quantity);
            Assert.AreEqual(2, inv.GetLinkedHotbarSlot(2).quantity);
        }

        [Test]
        public void InventoryManager_DragDropBackpackToStorage_MergesSwapsAndRejectsLockedSlot()
        {
            var ore = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            ore.itemId = "iron_ore";
            ore.displayName = "Mena Hierro";
            ore.category = ItemCategory.Material;
            ore.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { ore };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvStorageDrag"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            inv.SetSlotDirect(InventoryContainerType.Backpack, 3, ore, 15);
            inv.SetSlotDirect(InventoryContainerType.StorageVault, 2, ore, 10);

            // Reject dropping into locked storage tab 3 (slot >= 50)
            Assert.IsFalse(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 3, InventoryContainerType.StorageVault, 50));
            Assert.AreEqual(15, inv.GetSlot(InventoryContainerType.Backpack, 3).quantity);

            // Merge same stack into unlocked storage slot 2 (10 + 15 = 25)
            Assert.IsTrue(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 3, InventoryContainerType.StorageVault, 2));
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 3).IsEmpty);
            Assert.AreEqual(25, inv.GetSlot(InventoryContainerType.StorageVault, 2).quantity);

            // Move back from Storage[2] to Backpack Row 1[1]
            Assert.IsTrue(inv.MoveOrSwapSlot(InventoryContainerType.StorageVault, 2, InventoryContainerType.Backpack, 1));
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.StorageVault, 2).IsEmpty);
            Assert.AreEqual(25, inv.GetLinkedHotbarSlot(1).quantity);
        }

        [Test]
        public void InventoryManager_ExpandStorageWithGoldAndGems_UnlocksStorageTabsAndPersists()
        {
            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO>();
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvExpand"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            var save = PlayerSaveData.CreateDefault();
            save.gold = 250;
            save.gems = 20;

            Assert.AreEqual(2, inv.UnlockedStorageTabs);
            Assert.AreEqual(50, inv.UnlockedStorageSlots);
            Assert.IsFalse(inv.IsStorageSlotUnlocked(50));

            // Unlock Storage Tab 3 with Gold (150 Gold -> 3 tabs = 75 slots)
            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGold(save, out _));
            Assert.AreEqual(3, inv.UnlockedStorageTabs);
            Assert.AreEqual(75, inv.UnlockedStorageSlots);
            Assert.AreEqual(100, save.gold);
            Assert.IsTrue(inv.IsStorageSlotUnlocked(74));
            Assert.IsFalse(inv.IsStorageSlotUnlocked(75));

            // Unlock Storage Tab 4 with Gems (10 Gems -> 4 tabs = 100 slots)
            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGems(save, out _));
            Assert.AreEqual(4, inv.UnlockedStorageTabs);
            Assert.AreEqual(100, inv.UnlockedStorageSlots);
            Assert.AreEqual(10, save.gems);
            Assert.AreEqual(4, save.unlockedStorageTabs);

            // Verify reload preserves expanded storage tab count
            inv.InitializeForTests(db);
            Assert.AreEqual(2, inv.UnlockedStorageTabs);
            inv.LoadFromPlayerData(save);
            Assert.AreEqual(4, inv.UnlockedStorageTabs);
            Assert.AreEqual(100, inv.UnlockedStorageSlots);
            Assert.IsTrue(inv.IsStorageSlotUnlocked(99));
            Assert.IsFalse(inv.IsStorageSlotUnlocked(100));
        }

        [Test]
        public void InventoryManager_TrashQuickSell_AwardsHalfSellPriceWithMinOneGold()
        {
            var gemOre = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            gemOre.itemId = "sell_test_ore";
            gemOre.displayName = "Mineral Valioso";
            gemOre.category = ItemCategory.Material;
            gemOre.maxStack = 99;
            gemOre.sellPrice = 20; // 50% = 10 gold each

            var cheapItem = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            cheapItem.itemId = "cheap_twig";
            cheapItem.displayName = "Ramita";
            cheapItem.category = ItemCategory.Material;
            cheapItem.maxStack = 99;
            cheapItem.sellPrice = 1; // 50% -> min 1 gold each

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { gemOre, cheapItem };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvTrash"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            var save = PlayerSaveData.CreateDefault();
            save.gold = 100;

            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, gemOre, 4);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, cheapItem, 3);

            Assert.IsTrue(inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, 0, save, out int earned1, out _, out int qty1));
            Assert.AreEqual(4, qty1);
            Assert.AreEqual(40, earned1);
            Assert.AreEqual(140, save.gold);
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 0).IsEmpty);

            Assert.IsTrue(inv.TryTrashOrQuickSellSlot(InventoryContainerType.Backpack, 1, save, out int earned2, out _, out _));
            Assert.AreEqual(3, earned2); // min 1 Gold per unit
            Assert.AreEqual(143, save.gold);
        }

        [Test]
        public void PetQuickSwitcherUI_SelectPetById_SwitchesActivePetWithoutHatcheryUI()
        {
            var petA = Track(ScriptableObject.CreateInstance<PetDataSO>());
            petA.petId = "pet_slime";
            petA.displayName = "Slime";
            petA.incubationSeconds = 1f;

            var petB = Track(ScriptableObject.CreateInstance<PetDataSO>());
            petB.petId = "pet_bat";
            petB.displayName = "Murciélago";
            petB.incubationSeconds = 1f;

            var petDb = Track(ScriptableObject.CreateInstance<PetDatabaseSO>());
            petDb.pets = new List<PetDataSO> { petA, petB };

            var hatchGo = Track(new GameObject("TestHatcherySwitch"));
            var hatchery = hatchGo.AddComponent<PetHatchery>();
            hatchery.InitializeForTests(petDb);

            var save = PlayerSaveData.CreateDefault();
            save.ownedPets.Add(new PetSaveData { petId = "pet_slime", level = 2, xp = 10 });
            save.ownedPets.Add(new PetSaveData { petId = "pet_bat", level = 4, xp = 25 });
            save.activePetId = "pet_slime";
            hatchery.LoadFromPlayerData(save);

            Assert.AreEqual("pet_slime", hatchery.ActivePetId);

            var swGo = Track(new GameObject("PetQuickSwitcher"));
            var switcher = swGo.AddComponent<PetQuickSwitcherUI>();
            switcher.InitializeForTests(hatchery);
            Assert.IsTrue(switcher.SelectPetById("pet_bat"));
            Assert.AreEqual("pet_bat", hatchery.ActivePetId);
        }

        [Test]
        public void CardSocketing_InventoryUIRefresh_UsesPixelStarIconAndEmitsZeroWarnings()
        {
            var sword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            sword.itemId = "iron_sword";
            sword.displayName = "Espada de Hierro";
            sword.category = ItemCategory.Weapon;
            sword.maxStack = 1;
            sword.bonusATK = 14;

            var card = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            card.itemId = "card_atk_1";
            card.displayName = "Carta de Ataque";
            card.category = ItemCategory.Card;
            card.maxStack = 99;
            card.cardBonusATK = 5;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { sword, card };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvCardWarn"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            var eqGo = Track(new GameObject("EqCardWarn"));
            var eq = eqGo.AddComponent<EquipmentManager>();

            inv.AddItem(sword, 1);
            inv.AddItem(card, 1);
            Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0));

            // Create minimal InventoryUI with real star Image + TMP label to verify ZERO \u2605 Unicode warnings
            var uiGo = Track(new GameObject("InvUICardTest"));
            var invUi = uiGo.AddComponent<InventoryUI>();

            var eqBtns = new Button[7];
            var eqIcons = new Image[7];
            var eqBorders = new Image[7];
            var eqLabels = new TextMeshProUGUI[7];
            var eqStars = new Image[7];

            for (int i = 0; i < 7; i++)
            {
                var slotGo = Track(new GameObject($"Slot_{i}"));
                slotGo.transform.SetParent(uiGo.transform, false);
                eqBtns[i] = slotGo.AddComponent<Button>();
                eqBorders[i] = slotGo.AddComponent<Image>();

                var icGo = Track(new GameObject("Ic"));
                icGo.transform.SetParent(slotGo.transform, false);
                eqIcons[i] = icGo.AddComponent<Image>();

                var stGo = Track(new GameObject("Star"));
                stGo.transform.SetParent(slotGo.transform, false);
                eqStars[i] = stGo.AddComponent<Image>();

                var lblGo = Track(new GameObject("Lbl"));
                lblGo.transform.SetParent(slotGo.transform, false);
                eqLabels[i] = lblGo.AddComponent<TextMeshProUGUI>();
            }

            invUi.InitializeForTests(eqStars, eqLabels, eqIcons, eqBorders, eqBtns, inv, eq);

            Assert.IsTrue(eq.TrySocketCard(inv, 1, EquipmentSlot.Weapon));
            invUi.RefreshAll();

            // Weapon slot (0) displays pixel star Image + clean ASCII "1" (never U+2605!)
            Assert.IsTrue(eqStars[0].enabled);
            Assert.AreEqual("1", eqLabels[0].text);
            Assert.IsFalse(eqLabels[0].text.Contains("\u2605"));
            LogAssert.NoUnexpectedReceived();
        }

        // ==================== v0.7.0 PSG2 MECHANICS & UX TESTS ====================

        [Test]
        public void CharacterSlots_ThreeSlotsShareTownStorageGoldPetsAndQuests_WhileKeepingSeparateBackpacks()
        {
            PlayerSaveData save = PlayerSaveData.CreateDefault();
            Assert.IsTrue(save.smelterUnlocked, "Smelter should be FREE & unlocked from minute 1 in v0.7.0.");
            Assert.IsFalse(save.secondaryWeaponUnlocked, "Secondary weapon slot should start locked.");

            // Create 3 distinct characters in slots 0, 1, 2
            save.CreateOrOverwriteCharacterSlot(0, "Aldric", "Vanguard");
            save.gold = 450;
            save.survivalTokens = 18;
            save.gems = 12;
            save.unlockedStorageSlots = 27;
            save.storageVault.Add(new InventorySlotSaveData { itemId = "obsidian", quantity = 5 });
            save.ownedPets.Add(new PetSaveData { petId = "pet_slime", level = 3, xp = 10 });
            save.completedQuestIds.Add("quest_1_first_shelter");
            save.inventory.Add(new InventorySlotSaveData { itemId = "iron_ingot", quantity = 9 });
            save.SyncRootToActiveCharacterSlot();

            // Create Slot 1 (Mystic) and Slot 2 (Vanguard)
            save.CreateOrOverwriteCharacterSlot(1, "Lyra", "Mystic");
            save.CreateOrOverwriteCharacterSlot(2, "Thorne", "Vanguard");

            // Starter tools (Pico & Hacha de Madera) must be auto-granted to newly created heroes
            Assert.AreEqual("Thorne", save.heroName);
            Assert.AreEqual("Vanguard", save.heroArchetype);
            Assert.IsTrue(save.inventory.Count >= 2 && save.inventory[0].itemId == "wooden_pickaxe");
            Assert.IsTrue(save.inventory.Count >= 2 && save.inventory[1].itemId == "wooden_axe");
            Assert.IsFalse(save.inventory.Exists(b => b.itemId == "iron_ingot"), "Slot 2 must NOT inherit Slot 0's backpack.");

            // Shared town assets remain 100% preserved across all 3 character slots
            Assert.AreEqual(450, save.gold);
            Assert.AreEqual(18, save.survivalTokens);
            Assert.AreEqual(12, save.gems);
            Assert.AreEqual(27, save.unlockedStorageSlots);
            Assert.AreEqual(1, save.storageVault.Count);
            Assert.AreEqual("obsidian", save.storageVault[0].itemId);
            Assert.AreEqual(1, save.ownedPets.Count);
            Assert.Contains("quest_1_first_shelter", save.completedQuestIds);

            // Switch back to Slot 0 and confirm Aldric's unique backpack is restored intact
            Assert.IsTrue(save.SwitchActiveCharacterSlot(0));
            Assert.AreEqual("Aldric", save.heroName);
            Assert.IsTrue(save.inventory.Exists(b => b.itemId == "iron_ingot" && b.quantity == 9));

            // Deleting Slot 1 must NOT harm Slot 0, Slot 2, or shared town Gold/Storage
            Assert.IsTrue(save.DeleteCharacterSlot(1));
            Assert.IsFalse(save.characterSlots[1].isCreated);
            Assert.IsTrue(save.characterSlots[0].isCreated);
            Assert.IsTrue(save.characterSlots[2].isCreated);
            Assert.AreEqual(450, save.gold);
            Assert.AreEqual(1, save.storageVault.Count);
        }

        [Test]
        public void ResourceNode_PickaxeAndAxeTiers_BlockInsufficientToolAndAccelerateHigherTier()
        {
            var nodeGo = Track(new GameObject("GoldOreNode"));
            var node = nodeGo.AddComponent<ResourceNode>();
            node.ConfigureToolRequirement(ToolType.Pickaxe, 3, 100); // Requires Iron Pickaxe (Tier 3+)

            // Hitting with Wooden Pickaxe (Tier 1) deals 0 damage and emits a clear message
            Assert.IsFalse(node.CanHarvestWith(ToolType.Pickaxe, 1, out string lowTierMsg));
            Assert.IsTrue(lowTierMsg.Contains("Hierro"));
            int hpBefore = node.CurrentHP;
            node.TakeDamage(new DamageInfo(15, 1f, 1f, 0f, null, ToolType.Pickaxe, 1));
            Assert.AreEqual(hpBefore, node.CurrentHP, "Tier 1 pickaxe must deal 0 damage to Tier 3 ore.");

            // Hitting with Wrong tool type (Gold Axe Tier 4) also deals 0 damage
            Assert.IsFalse(node.CanHarvestWith(ToolType.Axe, 4, out _));
            node.TakeDamage(new DamageInfo(20, 1f, 1f, 0f, null, ToolType.Axe, 4));
            Assert.AreEqual(hpBefore, node.CurrentHP, "Axe must NOT mine Pickaxe ore nodes.");

            // Hitting with Tier 3 Pickaxe succeeds cleanly
            Assert.IsTrue(node.CanHarvestWith(ToolType.Pickaxe, 3, out _));
            node.TakeDamage(new DamageInfo(10, 1f, 1f, 0f, null, ToolType.Pickaxe, 3));
            int hpAfterTier3 = node.CurrentHP;
            int dmgTier3 = hpBefore - hpAfterTier3;
            Assert.Greater(dmgTier3, 0);

            // Hitting with Tier 5 Pickaxe accelerates damage via tier advantage bonus!
            var fastNodeGo = Track(new GameObject("FastGoldOreNode"));
            var fastNode = fastNodeGo.AddComponent<ResourceNode>();
            fastNode.ConfigureToolRequirement(ToolType.Pickaxe, 3, 100);
            int fastHpBefore = fastNode.CurrentHP;
            fastNode.TakeDamage(new DamageInfo(10, 1f, 1f, 0f, null, ToolType.Pickaxe, 5));
            int dmgTier5 = fastHpBefore - fastNode.CurrentHP;
            Assert.Greater(dmgTier5, dmgTier3, "Higher-tier pickaxe must break lower-tier nodes noticeably faster.");
        }

        [Test]
        public void EquipmentManager_SecondaryWeaponSlot_StartsLockedAndUnlocksAccountWide()
        {
            var sword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            sword.itemId = "copper_sword";
            sword.displayName = "Espada de Cobre";
            sword.category = ItemCategory.Weapon;
            sword.maxStack = 1;
            sword.bonusATK = 14;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { sword };
            db.RebuildLookup();

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            var invGo = Track(new GameObject("InvSecWep"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.AddItem(sword, 1);

            var eqGo = Track(new GameObject("EqSecWep"));
            var eq = eqGo.AddComponent<EquipmentManager>();
            eq.LoadFromPlayerData(save, db);

            Assert.IsTrue(eq.IsSecondaryWeaponLocked);
            Assert.IsFalse(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0),
                "Cannot equip Secondary Weapon before defeating Profundidades Ígneas.");

            // Unlock account-wide after defeating Profundidades Ígneas boss
            eq.SetSecondaryWeaponUnlocked(true, save);
            Assert.IsTrue(save.secondaryWeaponUnlocked);
            Assert.IsTrue(eq.IsSecondaryWeaponUnlocked);
            Assert.IsTrue(eq.EquipFromInventory(inv, InventoryContainerType.Backpack, 0));
            Assert.AreEqual(sword, eq.GetEquipped(EquipmentSlot.Weapon));
        }

        [Test]
        public void DamageCalculator_Psg2DefenseFormula_AppliesVariableRangeBoostsAndDefExceedsAtkRule()
        {
            // 1) When DEF > enemy ATK, incoming damage always collapses to 1
            var clamped = DamageCalculator.CalculatePsg2Deterministic(80, 85, 1f, 0f, 0.99f, 0f);
            Assert.AreEqual(1, clamped.Damage);
            Assert.IsFalse(clamped.IsCritical);

            // 2) Variable DEF absorption between 35% (roll=0) and 100% (roll=1)
            var minRoll = DamageCalculator.CalculatePsg2Deterministic(100, 40, 1f, 0f, 0.99f, 0f);
            var maxRoll = DamageCalculator.CalculatePsg2Deterministic(100, 40, 1f, 1f, 0.99f, 0f);
            Assert.AreEqual(86, minRoll.Damage); // 100 - (40 * 0.35) = 86
            Assert.AreEqual(60, maxRoll.Damage); // 100 - (40 * 1.00) = 60

            // 3) Defense Boost I at DEF >= 100 (50% floor + 10 flat)
            Assert.AreEqual(0, DamageCalculator.GetDefenseBoostTier(99));
            Assert.AreEqual(1, DamageCalculator.GetDefenseBoostTier(100));
            var boost1 = DamageCalculator.CalculatePsg2Deterministic(140, 100, 1f, 0f, 0.99f, 0f);
            Assert.AreEqual(80, boost1.Damage); // 140 - (100 * 0.50 + 10) = 80

            // 4) Defense Boost II at DEF >= 150 (68% floor + 20 flat)
            Assert.AreEqual(2, DamageCalculator.GetDefenseBoostTier(150));
            var boost2 = DamageCalculator.CalculatePsg2Deterministic(200, 150, 1f, 0f, 0.99f, 0f);
            Assert.AreEqual(78, boost2.Damage); // 200 - (150 * 0.68 + 20) = 78
        }

        [Test]
        public void InventoryManager_SplitHalfAndAutoStackWithOverflow_WorksCleanly()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood";
            wood.displayName = "Madera";
            wood.category = ItemCategory.Material;
            wood.maxStack = 10;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { wood };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvSplitStack"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // Put 9 wood in slot 0 and split in half -> 5 stays in slot 0, 4 moves to slot 1
            inv.AddItem(wood, 9);
            Assert.IsTrue(inv.TrySplitSlotHalf(InventoryContainerType.Backpack, 0, out int splitTarget));
            Assert.AreEqual(1, splitTarget);
            Assert.AreEqual(5, inv.GetSlot(InventoryContainerType.Backpack, 0).quantity);
            Assert.AreEqual(4, inv.GetSlot(InventoryContainerType.Backpack, 1).quantity);

            // Top up slot 0 to 10, split again -> slot 0=5, slot 2=5 (slot 1 still has 4)
            inv.AddItem(wood, 5);
            Assert.IsTrue(inv.TrySplitSlotHalf(InventoryContainerType.Backpack, 0, out int splitTarget2));
            Assert.AreEqual(2, splitTarget2);

            // Drag slot 0 (5) onto slot 1 (4) -> 9 in slot 1, slot 0 cleared
            Assert.IsTrue(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 0, InventoryContainerType.Backpack, 1));
            Assert.AreEqual(9, inv.GetSlot(InventoryContainerType.Backpack, 1).quantity);
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 0).IsEmpty);

            // Drag slot 2 (5) onto slot 1 (9) -> slot 1 capped at 10, overflow 4 stays in slot 2!
            Assert.IsTrue(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 2, InventoryContainerType.Backpack, 1));
            Assert.AreEqual(10, inv.GetSlot(InventoryContainerType.Backpack, 1).quantity);
            Assert.AreEqual(4, inv.GetSlot(InventoryContainerType.Backpack, 2).quantity);

            // Verify fixed 25-slot backpack & shared 6-tab storage chest unlock progression
            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.gold = 200;
            Assert.AreEqual(25, InventoryManager.BackpackSize);
            Assert.IsTrue(inv.GetNextStorageTabUnlockCost(out int goldCost1, out int gemCost1));
            Assert.AreEqual(150, goldCost1);
            Assert.AreEqual(6, gemCost1);
            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGold(save, out _));
            Assert.AreEqual(3, inv.UnlockedStorageTabs);
            Assert.AreEqual(50, save.gold);
        }

        [Test]
        public void InventoryManager_DropItemToWorld_SpawnsPickupWithDropperProtectionAndCoopSyncBridge()
        {
            var ore = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            ore.itemId = "gold_ore";
            ore.displayName = "Mineral de Oro";
            ore.category = ItemCategory.Material;
            ore.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { ore };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvDropWorld"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.AddItem(ore, 3);

            // Solo drop spawns PickupItem with 1.5s dropper pickup protection and removes stack from Backpack
            bool dropped = inv.TryDropSlotToWorld(InventoryContainerType.Backpack, 0, new Vector3(4f, 1f, 0f), 1, out ItemDataSO dItem, out int dQty);
            Assert.IsTrue(dropped);
            Assert.AreEqual(ore, dItem);
            Assert.AreEqual(3, dQty);
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 0).IsEmpty);

            PickupItem spawned = UnityEngine.Object.FindAnyObjectByType<PickupItem>();
            Assert.IsNotNull(spawned);
            Track(spawned.gameObject);
            Assert.AreEqual("gold_ore", spawned.ItemId);
            Assert.AreEqual(3, spawned.Amount);
            Assert.GreaterOrEqual(spawned.RemainingPickupDelay, PickupItem.DropperProtectionSeconds - 0.05f);

            // Co-op drop routes through CoopRuntimeBridge.OnCoopRequestDropItem cleanly
            inv.AddItem(ore, 2);
            string capturedItemId = null;
            int capturedQty = 0;
            CoopRuntimeBridge.SetSessionState(true, true, 2);
            CoopRuntimeBridge.OnCoopRequestDropItem = (id, qty, pos, vel) =>
            {
                capturedItemId = id;
                capturedQty = qty;
                return true;
            };

            Assert.IsTrue(inv.TryDropSlotToWorld(InventoryContainerType.Backpack, 0, new Vector3(6f, 2f, 0f), 1, out _, out _));
            Assert.AreEqual("gold_ore", capturedItemId);
            Assert.AreEqual(2, capturedQty);
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 0).IsEmpty);
        }

        // ==================== v0.7.1 HOTBAR-STRICT, NO-STAMINA, 6-TAB BAG & INDEPENDENT CO-OP PORTALS ====================

        [Test]
        public void PlayerCombat_HotbarStrictActions_ZeroDamageOnEmptyOrMaterial_WeaponAndToolDamage_AndPotionConsumption()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood"; wood.displayName = "Madera"; wood.category = ItemCategory.Material; wood.maxStack = 99;

            var sword = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            sword.itemId = "copper_sword"; sword.displayName = "Espada de Cobre"; sword.category = ItemCategory.Weapon;
            sword.maxStack = 1; sword.bonusATK = 16; sword.attackSpeed = 1.5f;

            var pick = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            pick.itemId = "iron_pickaxe"; pick.displayName = "Pico de Hierro"; pick.category = ItemCategory.Tool;
            pick.maxStack = 1; pick.bonusATK = 14; pick.toolType = ToolType.Pickaxe; pick.toolTier = 3;

            var potion = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            potion.itemId = "minor_health_potion"; potion.displayName = "Poción Menor"; potion.category = ItemCategory.Consumable;
            potion.maxStack = 20; potion.healAmount = 35;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { wood, sword, pick, potion };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvHotbarStrict"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            var playerGo = Track(new GameObject("PlayerHotbarStrict"));
            playerGo.AddComponent<Rigidbody2D>();
            var stats = playerGo.AddComponent<PlayerStats>();
            var status = playerGo.AddComponent<StatusEffectHandler>();
            stats.BindStatusHandler(status);
            status.InitializeForTests(stats);
            stats.InitializeVitals();
            playerGo.AddComponent<PlayerController>();
            var combat = playerGo.AddComponent<PlayerCombat>();
            combat.InitializeForTests(inv);

            // 1) Empty Hotbar slot -> NO attack, 0 damage!
            inv.SelectHotbarSlot(0);
            Assert.IsFalse(combat.TryPerformAttack());
            Assert.AreEqual(HotbarActionKind.None, combat.LastActionKind);
            Assert.AreEqual(0, combat.ComputeHitDamageForTarget(null, HotbarActionKind.None, DamageTargetType.Enemy));

            // 2) Material selected in Hotbar (wood) -> NO attack, 0 damage!
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, wood, 5);
            Assert.IsFalse(combat.TryPerformAttack());
            Assert.AreEqual(HotbarActionKind.None, combat.LastActionKind);
            Assert.AreEqual(0, combat.ComputeHitDamageForTarget(wood, HotbarActionKind.None, DamageTargetType.Enemy));

            // 3) Weapon selected -> attacks freely without Stamina and computes exact base + weapon ATK!
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, sword, 1);
            inv.SelectHotbarSlot(1);
            Assert.AreEqual(stats.Attack + 16, combat.ComputeHitDamageForTarget(sword, HotbarActionKind.Weapon, DamageTargetType.Enemy));
            Assert.IsTrue(combat.TryPerformAttack());
            Assert.AreEqual(HotbarActionKind.Weapon, combat.LastActionKind);

            // Weakness (Fatigue) reduces ATK by 25% without blocking attacks!
            int normalWeaponDmg = combat.ComputeHitDamageForTarget(sword, HotbarActionKind.Weapon, DamageTargetType.Enemy);
            status.ApplyEffect(StatusEffectType.Fatigue, 10f);
            int weakWeaponDmg = combat.ComputeHitDamageForTarget(sword, HotbarActionKind.Weapon, DamageTargetType.Enemy);
            Assert.Less(weakWeaponDmg, normalWeaponDmg);
            status.CureEffect(StatusEffectType.Fatigue);

            // 4) Tool selected -> full mining power on ResourceNode, minimal tool damage on Enemy!
            inv.SetSlotDirect(InventoryContainerType.Backpack, 2, pick, 1);
            inv.SelectHotbarSlot(2);
            int nodeDmg = combat.ComputeHitDamageForTarget(pick, HotbarActionKind.Tool, DamageTargetType.ResourceNode);
            int enemyToolDmg = combat.ComputeHitDamageForTarget(pick, HotbarActionKind.Tool, DamageTargetType.Enemy);
            Assert.Greater(nodeDmg, enemyToolDmg);

            // 5) Consumable selected -> pressing ATK drinks potion immediately, heals HP & consumes 1!
            stats.ApplyDirectDamage(40, false);
            int hpDamaged = stats.CurrentHP;
            inv.SetSlotDirect(InventoryContainerType.Backpack, 3, potion, 3);
            inv.SelectHotbarSlot(3);
            // Create a fresh PlayerCombat with 0 cooldown so we can invoke immediately in EditMode
            var combat2Go = Track(new GameObject("PlayerPotionAtk"));
            combat2Go.AddComponent<Rigidbody2D>();
            var stats2 = combat2Go.AddComponent<PlayerStats>();
            stats2.InitializeVitals();
            stats2.ApplyDirectDamage(40, false);
            int hpBeforePotion = stats2.CurrentHP;
            combat2Go.AddComponent<PlayerController>();
            var combat2 = combat2Go.AddComponent<PlayerCombat>();
            combat2.InitializeForTests(inv);

            Assert.IsTrue(combat2.TryPerformAttack());
            Assert.AreEqual(HotbarActionKind.Consumable, combat2.LastActionKind);
            Assert.AreEqual(hpBeforePotion + 35, stats2.CurrentHP);
            Assert.AreEqual(2, inv.GetSlot(InventoryContainerType.Backpack, 3).quantity);
            Assert.Greater(hpDamaged, 0);
        }

        [Test]
        public void SceneCleanup_ObjectPoolAndPickupItem_ClearAllActivePickupsOnSceneTransition()
        {
            var poolGo = Track(new GameObject("PoolCleanupTest"));
            var pool = poolGo.AddComponent<ObjectPool>();

            var prefab = Track(new GameObject("PooledPickupPrefab"));
            prefab.AddComponent<Rigidbody2D>();
            prefab.AddComponent<PickupItem>();
            prefab.SetActive(false);

            GameObject spawnedPooled = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
            Assert.AreEqual(1, pool.ActiveTotalCount);
            Assert.IsTrue(spawnedPooled.activeSelf);

            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone"; stone.displayName = "Piedra"; stone.category = ItemCategory.Material;
            PickupItem dynamicDrop = PickupItem.SpawnDynamicDrop(stone, 4, Vector3.one, Vector2.up, true);
            Assert.IsNotNull(dynamicDrop);
            Assert.GreaterOrEqual(PickupItem.ActivePickupCount, 1);

            // Trigger pre-scene-load cleanup -> ALL pooled objects & dynamic drops vanish before TownHub loads!
            SceneLoader.PerformPreLoadCleanup();
            PickupItem.DespawnAllActive();
            Assert.AreEqual(0, pool.ActiveTotalCount);
            Assert.AreEqual(0, PickupItem.ActivePickupCount);
            Assert.IsFalse(spawnedPooled.activeSelf);
        }

        [Test]
        public void InventoryManager_SixTabStorage_StartsWithTwoTabs_UnlocksUpToSixAndMovesItemsBetweenTabs()
        {
            var gemOre = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            gemOre.itemId = "silver_ore"; gemOre.displayName = "Mineral de Plata"; gemOre.category = ItemCategory.Material; gemOre.maxStack = 99;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { gemOre };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvSixTabsStorage"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);

            // Backpack is fixed at 25 slots; Storage starts with 2 unlocked tabs (50 slots); Tab 3 (index 50) is locked!
            Assert.AreEqual(25, InventoryManager.BackpackSize);
            Assert.AreEqual(2, inv.UnlockedStorageTabs);
            Assert.AreEqual(50, inv.UnlockedStorageSlots);
            Assert.IsTrue(inv.IsStorageTabUnlocked(0));
            Assert.IsTrue(inv.IsStorageTabUnlocked(1));
            Assert.IsFalse(inv.IsStorageTabUnlocked(2));

            inv.AddItem(gemOre, 12);
            Assert.IsFalse(inv.MoveOrSwapSlot(InventoryContainerType.Backpack, 0, InventoryContainerType.StorageVault, 50),
                "Locked storage tab 3 must reject items.");

            // Unlock Storage Tab 3 with Gold (150g) and Tab 4 with Gems (10)
            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.gold = 200;
            save.gems = 15;
            Assert.IsTrue(inv.GetNextStorageTabUnlockCost(out int gCost, out int mCost));
            Assert.AreEqual(150, gCost);
            Assert.AreEqual(6, mCost);

            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGold(save, out _));
            Assert.AreEqual(3, inv.UnlockedStorageTabs);
            Assert.AreEqual(50, save.gold);

            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGems(save, out _));
            Assert.AreEqual(4, inv.UnlockedStorageTabs);
            Assert.AreEqual(5, save.gems);

            // Drag/Move item directly from Backpack[0] into newly unlocked Storage Tab 3 (index 2 -> slots 50..74)
            Assert.IsTrue(inv.TryMoveSlotToStorageTab(InventoryContainerType.Backpack, 0, 2));
            Assert.IsTrue(inv.GetSlot(InventoryContainerType.Backpack, 0).IsEmpty);
            Assert.AreEqual(12, inv.GetSlot(InventoryContainerType.StorageVault, 50).quantity);

            // Verify save/load persists unlocked storage tabs & slot 50 intact
            inv.SaveToPlayerData(save);
            Assert.AreEqual(4, save.unlockedStorageTabs);
            var inv2Go = Track(new GameObject("InvSixTabsStorageReload"));
            var inv2 = inv2Go.AddComponent<InventoryManager>();
            inv2.InitializeForTests(db);
            inv2.LoadFromPlayerData(save);
            Assert.AreEqual(4, inv2.UnlockedStorageTabs);
            Assert.AreEqual(12, inv2.GetSlot(InventoryContainerType.StorageVault, 50).quantity);
        }

        [Test]
        public void CoopIndependentPortals_HostOpensTownPortalWithoutForcedTeleport_AndRemotePlayerFilteredByScene()
        {
            // 1) Host opens physical Town Portal -> Bridge marks portal open with world name, NO forced scene load!
            CoopRuntimeBridge.SetSessionState(true, true, 2);
            CoopRuntimeBridge.SetSyncedWorldState("world_mushroom_exp", 33131, "03_Exploration", true, "3. Valle de Hongos");
            Assert.IsTrue(CoopRuntimeBridge.IsTownPortalOpen);
            Assert.AreEqual("3. Valle de Hongos", CoopRuntimeBridge.OpenPortalDisplayName);
            Assert.AreEqual("03_Exploration", CoopRuntimeBridge.ActiveSceneName);

            // 2) NetworkPlayerSync filters remote avatar & pet strictly by matching scene name
            var syncGo = Track(new GameObject("RemotePlayerSceneFilter"));
            var sync = syncGo.AddComponent<NetworkPlayerSync>();
            var visRoot = Track(new GameObject("VisRoot"));
            var petRoot = Track(new GameObject("PetRoot"));

            // Remote is in 03_Exploration while Local returned independently to 02_TownHub -> HIDDEN!
            sync.ApplySceneFilterForTests(visRoot, petRoot, "03_Exploration", "02_TownHub");
            Assert.IsFalse(visRoot.activeSelf, "Remote player in another scene must be hidden.");
            Assert.IsFalse(petRoot.activeSelf, "Remote pet in another scene must be hidden.");

            // Both players in 03_Exploration -> VISIBLE!
            sync.ApplySceneFilterForTests(visRoot, petRoot, "03_Exploration", "03_Exploration");
            Assert.IsTrue(visRoot.activeSelf, "Remote player in the SAME scene must be visible.");
        }

        // ==================== v0.7.2 RANGED/HEALING WEAPONS, GROUND/FLYING PETS, PICKUPS, PARALLAX & CLEAN UI ====================

        [Test]
        public void PlayerCombat_RangedBowAndMagicStaff_FirePooledProjectiles_SpendMpAndApplyElementalFlags()
        {
            var bow = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            bow.itemId = "bow_wood"; bow.displayName = "Arco de Madera"; bow.category = ItemCategory.Weapon;
            bow.maxStack = 1; bow.bonusATK = 10; bow.weaponAttackType = WeaponAttackType.RangedBow;
            bow.projectileType = ProjectileVisualType.Arrow; bow.projectileSpeed = 16f; bow.manaCost = 0;

            var fireStaff = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            fireStaff.itemId = "staff_fire"; fireStaff.displayName = "Báculo de Fuego"; fireStaff.category = ItemCategory.Weapon;
            fireStaff.maxStack = 1; fireStaff.bonusATK = 24; fireStaff.weaponAttackType = WeaponAttackType.MagicStaff;
            fireStaff.projectileType = ProjectileVisualType.Fireball; fireStaff.projectileSpeed = 13f;
            fireStaff.manaCost = 9; fireStaff.inflictsBurn = true;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { bow, fireStaff };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvRanged"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, bow, 1);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 1, fireStaff, 1);

            var poolGo = Track(new GameObject("PoolRanged"));
            poolGo.AddComponent<ObjectPool>();

            // 1) Bow fires Arrow without consuming MP
            var p1Go = Track(new GameObject("PlayerBow"));
            p1Go.AddComponent<Rigidbody2D>();
            var stats1 = p1Go.AddComponent<PlayerStats>();
            stats1.InitializeVitals();
            p1Go.AddComponent<PlayerController>();
            var combat1 = p1Go.AddComponent<PlayerCombat>();
            combat1.InitializeForTests(inv);

            inv.SelectHotbarSlot(0);
            int mpBeforeBow = stats1.CurrentMP;
            Assert.IsTrue(combat1.TryPerformAttack());
            Assert.AreEqual(WeaponAttackType.RangedBow, combat1.LastWeaponAttackType);
            Assert.AreEqual(mpBeforeBow, stats1.CurrentMP, "Bow must not spend MP.");
            Assert.IsNotNull(combat1.LastFiredProjectile);
            Assert.AreEqual(ProjectileVisualType.Arrow, combat1.LastFiredProjectile.VisualType);
            Assert.Greater(combat1.LastFiredProjectile.Velocity.x, 10f);

            // 2) Fire Staff spends 9 MP & fires Fireball with Burn flag
            var p2Go = Track(new GameObject("PlayerFireStaff"));
            p2Go.AddComponent<Rigidbody2D>();
            var stats2 = p2Go.AddComponent<PlayerStats>();
            stats2.InitializeVitals();
            p2Go.AddComponent<PlayerController>();
            var combat2 = p2Go.AddComponent<PlayerCombat>();
            combat2.InitializeForTests(inv);

            inv.SelectHotbarSlot(1);
            int mpBeforeFire = stats2.CurrentMP;
            Assert.IsTrue(combat2.TryPerformAttack());
            Assert.AreEqual(WeaponAttackType.MagicStaff, combat2.LastWeaponAttackType);
            Assert.AreEqual(mpBeforeFire - 9, stats2.CurrentMP, "Fire Staff must consume 9 MP.");
            Assert.IsNotNull(combat2.LastFiredProjectile);
            Assert.AreEqual(ProjectileVisualType.Fireball, combat2.LastFiredProjectile.VisualType);
            Assert.IsTrue(combat2.LastFiredProjectile.InflictsBurn);

            // 3) Insufficient MP cleanly blocks Magic Staff cast!
            stats2.TrySpendMana(stats2.CurrentMP); // empty MP to 0
            var p3Go = Track(new GameObject("PlayerNoMp"));
            p3Go.AddComponent<Rigidbody2D>();
            var stats3 = p3Go.AddComponent<PlayerStats>();
            stats3.InitializeVitals();
            stats3.TrySpendMana(stats3.CurrentMP);
            p3Go.AddComponent<PlayerController>();
            var combat3 = p3Go.AddComponent<PlayerCombat>();
            combat3.InitializeForTests(inv);
            Assert.IsFalse(combat3.TryPerformAttack(), "Magic Staff must not cast when MP < manaCost.");

            PlayerProjectile.DespawnAllActive();
        }

        [Test]
        public void PlayerCombat_HealingStaff_ConsumesMp_HealsSelfAndBroadcastsCoopAllyWave()
        {
            var healStaff = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            healStaff.itemId = "staff_heal_minor"; healStaff.displayName = "Báculo de Curación Menor";
            healStaff.category = ItemCategory.Weapon; healStaff.maxStack = 1;
            healStaff.weaponAttackType = WeaponAttackType.HealingStaff;
            healStaff.manaCost = 12; healStaff.healAmount = 35;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { healStaff };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvHealStaff"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 0, healStaff, 1);
            inv.SelectHotbarSlot(0);

            var playerGo = Track(new GameObject("PlayerHealer"));
            playerGo.AddComponent<Rigidbody2D>();
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.InitializeVitals();
            stats.ApplyDirectDamage(50, false);
            playerGo.AddComponent<PlayerController>();
            var combat = playerGo.AddComponent<PlayerCombat>();
            combat.InitializeForTests(inv);

            int hpBefore = stats.CurrentHP;
            int mpBefore = stats.CurrentMP;

            int broadcastedHeal = 0;
            CoopRuntimeBridge.SetSessionState(true, true, 2);
            CoopRuntimeBridge.OnCoopBroadcastHealingWave = (pos, amount, radius, caster, scene) => broadcastedHeal = amount;

            Assert.IsTrue(combat.TryPerformAttack());
            Assert.AreEqual(WeaponAttackType.HealingStaff, combat.LastWeaponAttackType);
            Assert.AreEqual(mpBefore - 12, stats.CurrentMP, "Healing Staff must consume 12 MP.");
            Assert.AreEqual(hpBefore + 35, stats.CurrentHP, "Healing Staff must restore +35 HP.");
            Assert.AreEqual(35, combat.LastHealedAmount);
            Assert.AreEqual(35, broadcastedHeal, "Healing Staff must broadcast Co-op AoE heal wave to nearby allies.");
        }

        [Test]
        public void PetController_GroundVsFlyingMovement_AndProportionalScales()
        {
            var slimeData = Track(ScriptableObject.CreateInstance<PetDataSO>());
            slimeData.petId = "pet_slime"; slimeData.displayName = "Slime Bebé";
            slimeData.movementMode = PetMovementMode.Ground; slimeData.visualScale = 0.58f; slimeData.followSpeed = 6.5f;

            var batData = Track(ScriptableObject.CreateInstance<PetDataSO>());
            batData.petId = "pet_bat"; batData.displayName = "Murciélago";
            batData.movementMode = PetMovementMode.Flying; batData.visualScale = 0.60f; batData.followSpeed = 6.5f;

            var petDb = Track(ScriptableObject.CreateInstance<PetDatabaseSO>());
            petDb.pets = new List<PetDataSO> { slimeData, batData };

            var hatcheryGo = Track(new GameObject("PetHatcheryMoveTest"));
            var hatchery = hatcheryGo.AddComponent<PetHatchery>();
            hatchery.InitializeForTests(petDb);
            PlayerSaveData petSave = PlayerSaveData.CreateDefault();
            petSave.ownedPets.Add(new PetSaveData { petId = "pet_slime", level = 1, xp = 0 });
            petSave.ownedPets.Add(new PetSaveData { petId = "pet_bat", level = 1, xp = 0 });
            petSave.activePetId = "pet_slime";
            hatchery.LoadFromPlayerData(petSave);

            var playerGo = Track(new GameObject("PlayerForPet"));
            playerGo.transform.position = new Vector3(0f, 0f, 0f);
            playerGo.AddComponent<Rigidbody2D>();
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.InitializeVitals();
            playerGo.AddComponent<PlayerController>();

            var petGo = Track(new GameObject("PetTestObj"));
            petGo.AddComponent<SpriteRenderer>();
            var petCtrl = petGo.AddComponent<PetController>();

            // 1) Ground Pet (Slime): smaller scale (~0.58x) and stays grounded at floor y ≈ 0
            hatchery.SetActivePet("pet_slime");
            petCtrl.InitializeForTests(playerGo.transform, stats, hatchery);
            for (int i = 0; i < 10; i++) petCtrl.StepFollowForTests(0.05f);
            Assert.AreEqual(PetMovementMode.Ground, petCtrl.CurrentMovementMode);
            Assert.LessOrEqual(petCtrl.CurrentVisualScale, 0.65f, "Slime pet must be smaller than hero (~0.55x-0.65x).");
            Assert.Less(petGo.transform.position.y, 0.25f, "Grounded Slime pet must stay on the floor when player is on the ground.");

            // 2) Flying Pet (Bat): proportional scale (~0.60x) and hovers smoothly in the air (y > 0.7)
            hatchery.SetActivePet("pet_bat");
            petCtrl.RefreshVisualAndPassive();
            for (int i = 0; i < 15; i++) petCtrl.StepFollowForTests(0.05f);
            Assert.AreEqual(PetMovementMode.Flying, petCtrl.CurrentMovementMode);
            Assert.LessOrEqual(petCtrl.CurrentVisualScale, 0.65f, "Bat pet must have proportional scale (~0.55x-0.65x).");
            Assert.Greater(petGo.transform.position.y, 0.7f, "Flying Bat pet must hover in the air above ground.");
        }

        [Test]
        public void PickupItem_SmallerVisualScale_AndReducedMagnetRadius()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood"; wood.displayName = "Madera"; wood.category = ItemCategory.Material;

            PickupItem drop = PickupItem.SpawnDynamicDrop(wood, 2, Vector3.zero, Vector2.zero, isLocalDropper: false);
            Assert.IsNotNull(drop);
            Track(drop.gameObject);

            Assert.LessOrEqual(drop.VisualScale, 0.70f, "Pickups must be scaled down (~0.65x) proportionally to the hero.");
            Assert.LessOrEqual(drop.transform.localScale.x, 0.70f);
            Assert.LessOrEqual(drop.MagnetRadius, 1.30f, "Pickup magnet radius must be tightened (~1.1-1.25 units).");
            Assert.GreaterOrEqual(drop.MagnetRadius, 0.90f);
            PickupItem.DespawnAllActive();
        }

        [Test]
        public void ParallaxBackground2D_VerticalJump_NeverLiftsHorizonLayer()
        {
            var bgGo = Track(new GameObject("ParallaxHorizonTest"));
            var parallax = bgGo.AddComponent<ParallaxBackground2D>();
            Assert.IsTrue(parallax.LockVerticalToHorizon);
            Assert.LessOrEqual(parallax.ParallaxFactorY, 0.05f);

            Vector3 startPos = new(0f, -0.05f, 0f);
            Vector3 camStart = new(0f, 1.5f, -10f);
            Vector3 camAfterJump = new(4f, 7.5f, -10f); // Player jumped +6 units high!

            Vector3 result = parallax.ComputeParallaxPosition(startPos, camStart, camAfterJump);
            Assert.AreEqual(startPos.y, result.y, 0.0001f, "Horizon parallax must NEVER lift vertically when jumping.");
        }

        [Test]
        public void InventoryUI_NoMoveToRow1Button_And_StorageUI_SixTabsExpandAndPersist()
        {
            var gelatin = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            gelatin.itemId = "gelatin"; gelatin.displayName = "Gelatina"; gelatin.category = ItemCategory.Material; gelatin.maxStack = 99;

            var potion = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            potion.itemId = "minor_health_potion"; potion.displayName = "Poción Menor"; potion.category = ItemCategory.Consumable;
            potion.maxStack = 20; potion.healAmount = 35;

            var db = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            db.items = new List<ItemDataSO> { gelatin, potion };
            db.RebuildLookup();

            var invGo = Track(new GameObject("InvNoRow1Btn"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(db);
            inv.SetSlotDirect(InventoryContainerType.Backpack, 6, gelatin, 10); // Row 2 material
            inv.SetSlotDirect(InventoryContainerType.Backpack, 7, potion, 3);   // Row 2 potion

            var uiGo = Track(new GameObject("InvUiTest"));
            var invUi = uiGo.AddComponent<InventoryUI>();
            var btnGo = Track(new GameObject("PrimaryBtn", typeof(Image), typeof(Button)));
            var lblGo = Track(new GameObject("PrimaryLbl", typeof(TextMeshProUGUI)));
            var primaryBtn = btnGo.GetComponent<Button>();
            var primaryLbl = lblGo.GetComponent<TextMeshProUGUI>();
            invUi.InitializeForTests(null, null, null, null, null, inv, null, primaryBtn, primaryLbl);

            // Selecting a Material in Row 2 MUST hide the primary action button (ZERO "A FILA 1" button!)
            invUi.SelectBackpackSlot(6);
            Assert.IsFalse(primaryBtn.gameObject.activeSelf, "Material selection must NOT show any 'A FILA 1' button.");

            // Selecting a Consumable shows the real "USAR" action cleanly
            invUi.SelectBackpackSlot(7);
            Assert.IsTrue(primaryBtn.gameObject.activeSelf);
            Assert.AreEqual("USAR", primaryLbl.text);

            // StorageUI manages 6 tabs (2 unlocked initially, Tabs 3-6 unlockable with Gold/Gems)
            var stGo = Track(new GameObject("StorageUiTest"));
            var storageUi = stGo.AddComponent<StorageUI>();
            var tabBtns = new Button[6];
            var tabBgs = new Image[6];
            var tabLocks = new Image[6];
            for (int t = 0; t < 6; t++)
            {
                var tGo = Track(new GameObject($"Tab_{t}", typeof(Image), typeof(Button)));
                tabBtns[t] = tGo.GetComponent<Button>();
                tabBgs[t] = tGo.GetComponent<Image>();
                var lkGo = Track(new GameObject($"Lock_{t}", typeof(Image)));
                tabLocks[t] = lkGo.GetComponent<Image>();
            }
            storageUi.InitializeForTests(inv, tabBtns, tabBgs, tabLocks);
            storageUi.Refresh();

            Assert.AreEqual(6, storageUi.StorageTabButtons.Length);
            Assert.IsFalse(tabLocks[0].enabled);
            Assert.IsFalse(tabLocks[1].enabled);
            Assert.IsTrue(tabLocks[2].enabled, "Tab 3 must start locked in StorageUI.");

            storageUi.SelectStorageTab(1);
            Assert.AreEqual(1, storageUi.ActiveStorageTab);
            Assert.AreEqual(25, storageUi.ToGlobalStorageIndex(0));

            PlayerSaveData save = PlayerSaveData.CreateDefault();
            save.gold = 200;
            Assert.IsTrue(inv.TryUnlockNextStorageTabWithGold(save, out _));
            storageUi.Refresh();
            Assert.IsFalse(tabLocks[2].enabled, "Tab 3 lock icon must clear once unlocked.");
            storageUi.SelectStorageTab(2);
            Assert.AreEqual(2, storageUi.ActiveStorageTab);
            Assert.AreEqual(50, storageUi.ToGlobalStorageIndex(0));
        }

        [Test]
        public void SmeltingSystem_UpgradeLevels1To5_ScalesSpeedParallelQueuesDoubleIngotAndPersists()
        {
            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone"; stone.displayName = "Piedra"; stone.maxStack = 99;
            var copperOre = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            copperOre.itemId = "copper_ore"; copperOre.displayName = "Mena de Cobre"; copperOre.maxStack = 99;
            var coal = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            coal.itemId = "coal"; coal.displayName = "Carbón"; coal.maxStack = 99;
            var copperIngot = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            copperIngot.itemId = "copper_ingot"; copperIngot.displayName = "Lingote de Cobre"; copperIngot.maxStack = 99;
            var ironIngot = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            ironIngot.itemId = "iron_ingot"; ironIngot.displayName = "Lingote de Hierro"; ironIngot.maxStack = 99;
            var goldOre = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            goldOre.itemId = "gold_ore"; goldOre.displayName = "Mena de Oro"; goldOre.maxStack = 99;

            var itemDb = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            itemDb.items = new List<ItemDataSO> { stone, copperOre, coal, copperIngot, ironIngot, goldOre };
            itemDb.RebuildLookup();

            var smeltRec = Track(ScriptableObject.CreateInstance<SmeltingRecipeSO>());
            smeltRec.recipeId = "smelt_copper";
            smeltRec.oreItem = copperOre; smeltRec.oreQuantity = 5;
            smeltRec.coalItem = coal; smeltRec.coalQuantity = 1;
            smeltRec.resultItem = copperIngot; smeltRec.resultQuantity = 1;
            smeltRec.smeltDurationSeconds = 10f;

            var recDb = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            recDb.smeltingRecipes = new List<SmeltingRecipeSO> { smeltRec };

            var invGo = Track(new GameObject("InvSmeltTest"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(itemDb);
            inv.AddItem(stone, 20);
            inv.AddItem(copperIngot, 10);
            inv.AddItem(ironIngot, 10);
            inv.AddItem(goldOre, 20);
            inv.AddItem(copperOre, 30);
            inv.AddItem(coal, 10);

            var smeltGo = Track(new GameObject("SmeltSysTest"));
            var sys = smeltGo.AddComponent<SmeltingSystem>();
            sys.InitializeForTests(recDb, 1);

            var save = PlayerSaveData.CreateDefault();
            save.gold = 3000;

            Assert.AreEqual(1, sys.SmelterLevel);
            Assert.AreEqual(1, sys.MaxParallelSlots);
            Assert.AreEqual(1.0f, sys.SpeedMultiplier, 0.01f);

            // Upgrade 1 -> 2 -> 3 -> 4 -> 5
            for (int target = 2; target <= 5; target++)
            {
                Assert.IsTrue(sys.TryUpgradeSmelter(save, inv, out _), $"Upgrade to level {target} failed.");
                Assert.AreEqual(target, sys.SmelterLevel);
                Assert.AreEqual(target, sys.MaxParallelSlots);
            }
            Assert.AreEqual(3.0f, sys.SpeedMultiplier, 0.01f);
            Assert.AreEqual(0.25f, sys.DoubleIngotChance, 0.01f);

            // Start 3 parallel copper smelts (each 10s base -> at 3.0x speed, 3.5s tick completes ALL 3 in parallel!)
            int ingotsBefore = inv.GetItemCount("copper_ingot");
            Assert.IsTrue(sys.StartSmelt(smeltRec, inv));
            Assert.IsTrue(sys.StartSmelt(smeltRec, inv));
            Assert.IsTrue(sys.StartSmelt(smeltRec, inv));
            sys.Tick(3.5f, inv, () => 0.05f); // 0.05 < 0.25 -> triggers double ingot on all 3 (3 * 2 = 6)!

            Assert.AreEqual(0, sys.Queue.Count);
            Assert.AreEqual(ingotsBefore + 6, inv.GetItemCount("copper_ingot"));

            // Persist & reload smelterLevel
            sys.SaveToPlayerData(save);
            Assert.AreEqual(5, save.smelterLevel);
            sys.InitializeForTests(recDb, 1);
            sys.LoadFromPlayerData(save);
            Assert.AreEqual(5, sys.SmelterLevel);
        }

        [Test]
        public void CombinationUI_BuildSortedFilteredRecipes_SortsCraftableFirstAndFiltersBySearchAndReadyOnly()
        {
            var wood = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            wood.itemId = "wood"; wood.displayName = "Madera"; wood.maxStack = 99;
            var stone = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            stone.itemId = "stone"; stone.displayName = "Piedra"; stone.maxStack = 99;
            var diamond = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            diamond.itemId = "diamond"; diamond.displayName = "Diamante"; diamond.maxStack = 99;

            var resLocked = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            resLocked.itemId = "aaa_locked"; resLocked.displayName = "AAA Espada Diamante";
            var resReady = Track(ScriptableObject.CreateInstance<ItemDataSO>());
            resReady.itemId = "zzz_ready"; resReady.displayName = "ZZZ Antorcha Madera";

            var recLocked = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            recLocked.recipeId = "r_locked"; recLocked.resultItem = resLocked;
            recLocked.ingredients = new[] { diamond, stone };

            var recReady = Track(ScriptableObject.CreateInstance<CombinationRecipeSO>());
            recReady.recipeId = "r_ready"; recReady.resultItem = resReady;
            recReady.ingredients = new[] { wood, stone };

            var itemDb = Track(ScriptableObject.CreateInstance<ItemDatabaseSO>());
            itemDb.items = new List<ItemDataSO> { wood, stone, diamond, resLocked, resReady };
            itemDb.RebuildLookup();

            var recDb = Track(ScriptableObject.CreateInstance<RecipeDatabaseSO>());
            recDb.combinationRecipes = new List<CombinationRecipeSO> { recLocked, recReady };

            var invGo = Track(new GameObject("InvSortTest"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.InitializeForTests(itemDb);
            inv.AddItem(wood, 5);
            inv.AddItem(stone, 5);

            // Even though "AAA..." is alphabetically before "ZZZ...", ready recipe MUST be first!
            List<CombinationRecipeSO> sorted = CombinationUI.BuildSortedFilteredRecipes(
                recDb, inv, string.Empty, string.Empty, false, out HashSet<CombinationRecipeSO> readySet);

            Assert.AreEqual(2, sorted.Count);
            Assert.AreSame(recReady, sorted[0], "Craftable recipe must sort to top before locked recipes.");
            Assert.IsTrue(readySet.Contains(recReady));

            // readyOnly = true returns only craftable recipes
            List<CombinationRecipeSO> onlyReady = CombinationUI.BuildSortedFilteredRecipes(
                recDb, inv, string.Empty, string.Empty, true, out _);
            Assert.AreEqual(1, onlyReady.Count);
            Assert.AreSame(recReady, onlyReady[0]);

            // Search query filters by name or ingredient
            List<CombinationRecipeSO> search = CombinationUI.BuildSortedFilteredRecipes(
                recDb, inv, string.Empty, "Diamante", false, out _);
            Assert.AreEqual(1, search.Count);
            Assert.AreSame(recLocked, search[0]);
        }

        [Test]
        public void WorldGenerator_GenerateMultizoneLayout_CreatesProgressiveZonesAndEndBossInFinalZone()
        {
            GeneratedWorldLayout layout = WorldGenerator.GenerateMultizoneLayout(
                seed: 12345, zoneCount: 4, zoneWidth: 34f, resourcePoolLength: 3, enemyPoolLength: 3, endBossSpawnChance: 1.0f);

            Assert.AreEqual(4, layout.ZoneCount);
            Assert.GreaterOrEqual(layout.EndX - layout.StartX, 130f);
            Assert.IsTrue(layout.HasEndBoss);
            Assert.Greater(layout.EndBossX, layout.StartX + 3f * 34f);

            int zone0Enemies = 0;
            int zone3Enemies = 0;
            for (int i = 0; i < layout.Enemies.Count; i++)
            {
                if (layout.Enemies[i].ZoneIndex == 0) zone0Enemies++;
                if (layout.Enemies[i].ZoneIndex == 3) zone3Enemies++;
            }
            Assert.Greater(zone3Enemies, zone0Enemies, "Final zone should have higher enemy density than Zone 0.");
        }

        [Test]
        public void EnemyAI_GlobalArenaChase_DetectsPlayerAtInfiniteDistance()
        {
            var go = Track(new GameObject("EnemyGlobalTest", typeof(Rigidbody2D), typeof(EnemyAI)));
            var enemy = go.GetComponent<EnemyAI>();

            enemy.SetGlobalArenaChase(false);
            Assert.IsFalse(enemy.CanDetectTargetAtDistance(50f, 12f), "Normal mode should not detect player 50 units away.");

            enemy.SetGlobalArenaChase(true);
            Assert.IsTrue(enemy.GlobalArenaChase);
            Assert.IsTrue(enemy.CanDetectTargetAtDistance(999f, 50f), "Arena GlobalChase must detect player at any distance.");
        }

        [Test]
        public void BossAI_PhaseTwoAtHalfHP_ActivatesEnrageAndCyclesFourTelegraphedPatterns()
        {
            var go = Track(new GameObject("BossPhase2Test", typeof(Rigidbody2D), typeof(BossAI)));
            var boss = go.GetComponent<BossAI>();
            boss.InitializeForTests(200);

            int phaseEventVal = 1;
            boss.OnPhaseChanged += p => phaseEventVal = p;

            Assert.AreEqual(1, boss.CurrentPhase);
            Assert.IsFalse(boss.IsPhaseTwo);

            var heavyHit = new DamageInfo(150, 1.0f, 1f, 0f, null);
            boss.TakeDamage(in heavyHit);

            Assert.AreEqual(2, boss.CurrentPhase);
            Assert.IsTrue(boss.IsPhaseTwo);
            Assert.AreEqual(2, phaseEventVal);

            Assert.AreEqual(BossAttackPattern.HeavyDashSlam, boss.SelectNextPattern(1.5f, true, 0, true, true));
            Assert.AreEqual(BossAttackPattern.SeismicJumpSlam, boss.SelectNextPattern(1.5f, true, 1, true, true));
            Assert.AreEqual(BossAttackPattern.ProjectileVolley, boss.SelectNextPattern(4.0f, true, 2, true, true));
            Assert.AreEqual(BossAttackPattern.MinionSummon, boss.SelectNextPattern(3.0f, true, 3, true, true));
        }

        [Test]
        public void CoopSurvivalStructures_ServerAuthoritativeIds_LevelHpReplication_AndLateJoinSnapshot()
        {
            var netGo = Track(new GameObject("NetStateStructTest", typeof(NetworkSessionState)));
            var net = netGo.GetComponent<NetworkSessionState>();

            var clientPlacerGo = Track(new GameObject("ClientTrapPlacer", typeof(TrapPlacer)));
            var clientPlacer = clientPlacerGo.GetComponent<TrapPlacer>();
            clientPlacer.BindNetworkCallbacksForTests();

            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
            CoopRuntimeBridge.OnCoopRequestStructureAction = (actionType, structureId, trapTypeInt, pos, hp, level) =>
            {
                if (net.TryProcessServerStructureAction(
                    actionType, structureId, trapTypeInt, pos, hp, level,
                    out int resolvedId, out int resolvedHp, out int resolvedLevel))
                {
                    CoopRuntimeBridge.OnApplyNetworkStructureAction?.Invoke(
                        actionType, resolvedId, trapTypeInt, TrapPlacer.SnapToGrid(pos), resolvedHp, resolvedLevel);
                    return true;
                }
                return false;
            };

            // Simultaneous placements from two players (both send structureId=0) -> Server assigns unique IDs 1 & 2
            Vector3 posA = new(2f, 0f, 0f);
            Vector3 posB = new(6f, 0f, 0f);
            Assert.IsTrue(clientPlacer.TryPlaceStructure(TrapType.WoodWall, posA, null, out TrapBase wallA, consumeMaterials: false));
            Track(wallA.gameObject);
            Assert.IsTrue(clientPlacer.TryPlaceStructure(TrapType.StoneWall, posB, null, out TrapBase wallB, consumeMaterials: false));
            Track(wallB.gameObject);

            Assert.AreEqual(1, wallA.StructureId);
            Assert.AreEqual(2, wallB.StructureId);
            Assert.AreNotEqual(wallA.StructureId, wallB.StructureId);

            // Upgrade wallA to Level 2, then Level 3, then damage & repair -> must NEVER reset to Level 1
            Assert.IsTrue(clientPlacer.TryUpgradeStructure(wallA, null));
            Assert.AreEqual(2, wallA.Level);
            Assert.AreEqual(TrapBase.ComputeMaxHpForLevel(TrapType.WoodWall, 2), wallA.MaxHP);

            Assert.IsTrue(clientPlacer.TryUpgradeStructure(wallA, null));
            Assert.AreEqual(3, wallA.Level);
            int lvl3MaxHp = TrapBase.ComputeMaxHpForLevel(TrapType.WoodWall, 3);
            Assert.AreEqual(lvl3MaxHp, wallA.MaxHP);

            // Damage snapshot keeps Level 3 and updates real HP
            Assert.IsTrue(net.TryProcessServerStructureAction(4, wallA.StructureId, (int)TrapType.WoodWall, posA, 35, 3,
                out int dmgId, out int dmgHp, out int dmgLvl));
            CoopRuntimeBridge.OnApplyNetworkStructureAction?.Invoke(4, dmgId, (int)TrapType.WoodWall, posA, dmgHp, dmgLvl);
            Assert.AreEqual(3, wallA.Level);
            Assert.AreEqual(35, wallA.CurrentHP);

            // Repair keeps Level 3 and restores full Level 3 HP
            Assert.IsTrue(clientPlacer.TryRepairStructure(wallA, null));
            Assert.AreEqual(3, wallA.Level);
            Assert.AreEqual(lvl3MaxHp, wallA.CurrentHP);

            // Late-joiner replays ActiveStructuresSnapshot -> receives full base with real Level & HP
            var latePlacerGo = Track(new GameObject("LateJoinTrapPlacer", typeof(TrapPlacer)));
            var latePlacer = latePlacerGo.GetComponent<TrapPlacer>();
            foreach (NetworkSessionState.PlacedStructureRecord rec in net.ActiveStructuresSnapshot)
            {
                latePlacer.SpawnStructureRuntime((TrapType)rec.TrapTypeInt, rec.Position, rec.StructureId, rec.Level, rec.CurrentHp);
            }

            Assert.AreEqual(2, latePlacer.ActiveStructures.Count);
            TrapBase lateWallA = null;
            for (int i = 0; i < latePlacer.ActiveStructures.Count; i++)
            {
                Track(latePlacer.ActiveStructures[i].gameObject);
                if (latePlacer.ActiveStructures[i].StructureId == wallA.StructureId)
                {
                    lateWallA = latePlacer.ActiveStructures[i];
                }
            }
            Assert.IsNotNull(lateWallA);
            Assert.AreEqual(3, lateWallA.Level);
            Assert.AreEqual(lvl3MaxHp, lateWallA.CurrentHP);
        }

        [Test]
        public void CoopSurvivalNightRewards_ClientReceivesTokensAndGoldWithoutLossOrDuplication_AndSoloPreserved()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "pf_coop_night_" + Guid.NewGuid().ToString("N"));
            try
            {
                var gmGo = Track(new GameObject("GameManagerNight"));
                var gm = gmGo.AddComponent<GameManager>();
                gm.InitializeServices(tempDir);
                int startTokens = gm.CurrentSaveData.survivalTokens;
                int startGold = gm.CurrentSaveData.gold;

                var cycleGo = Track(new GameObject("CycleNight", typeof(DayNightCycle)));
                var cycle = cycleGo.GetComponent<DayNightCycle>();
                cycle.InitializeForTests(10f, 10f);

                var waveGo = Track(new GameObject("WaveNight", typeof(SurvivalWaveManager)));
                var wave = waveGo.GetComponent<SurvivalWaveManager>();
                wave.InitializeForTests(cycle, null, 6);

                var placerGo = Track(new GameObject("PlacerNight", typeof(TrapPlacer)));
                var placer = placerGo.GetComponent<TrapPlacer>();

                var sessGo = Track(new GameObject("SessNight", typeof(SurvivalSessionManager)));
                var sess = sessGo.GetComponent<SurvivalSessionManager>();
                sess.InitializeForTests(cycle, wave, placer, 123);

                // 1) Co-op Client: local HandleNightSurvived must NOT grant local tokens or block HandleNetworkNightReward
                CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
                wave.HandleNightSurvived(1);
                Assert.AreEqual(startTokens, gm.CurrentSaveData.survivalTokens);
                Assert.AreEqual(0, sess.Stats.rewardTokens);
                Assert.AreEqual(0, sess.Stats.rewardGold);

                // Authoritative network reward grants exact 5 tokens + 25 gold once
                CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward?.Invoke(1, 5, 25);
                Assert.AreEqual(startTokens + 5, gm.CurrentSaveData.survivalTokens);
                Assert.AreEqual(startGold + 25, gm.CurrentSaveData.gold);
                Assert.AreEqual(5, sess.Stats.rewardTokens);
                Assert.AreEqual(25, sess.Stats.rewardGold);

                // Duplicate network reward for same day is ignored
                CoopRuntimeBridge.OnApplyNetworkSurvivalNightReward?.Invoke(1, 5, 25);
                Assert.AreEqual(startTokens + 5, gm.CurrentSaveData.survivalTokens);
                Assert.AreEqual(startGold + 25, gm.CurrentSaveData.gold);

                // 2) Solo mode compatibility: HandleNightSurvived still grants tokens normally
                CoopRuntimeBridge.ClearSession();
                wave.HandleNightSurvived(2);
                Assert.AreEqual(startTokens + 10, gm.CurrentSaveData.survivalTokens);
                Assert.AreEqual(10, sess.Stats.rewardTokens);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void NetworkEnemySync_ValidatesRangeCooldownInflatedStats_AndPropagatesElementType()
        {
            var enemyData = Track(ScriptableObject.CreateInstance<EnemyDataSO>());
            enemyData.enemyId = "test_golem";
            enemyData.maxHP = 5000;
            enemyData.defense = 0;
            enemyData.attackDamage = 10;

            var enemyGo = Track(new GameObject("EnemyNetAuth", typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(EnemyAI), typeof(NetworkObject), typeof(NetworkEnemySync)));
            enemyGo.transform.position = new Vector3(10f, 0f, 0f);
            var enemy = enemyGo.GetComponent<EnemyAI>();
            enemy.BindEnemyData(enemyData);
            enemy.ApplyZoneDifficultyMultiplier(0);
            var netSync = enemyGo.GetComponent<NetworkEnemySync>();
            int key = CoopCombatRegistry.RegisterEnemy(enemy);
            enemy.SetCoopEntityKeyForTests(key);

            try
            {
                // Out-of-range melee rejected with zero damage
                bool outOfRange = netSync.TryApplyValidatedServerDamage(
                    77UL, Vector3.zero, 50, 1.0f, 1f, 0f, (int)ElementType.Physical, 10f, out string oorReason);
                Assert.IsFalse(outOfRange);
                Assert.AreEqual("OutOfRange", oorReason);
                Assert.AreEqual(5000, enemy.CurrentHP);

                // Inflated ATK (99999) and multiplier (50f) are clamped to authoritative caps (500 * 3.0 = ~1500) + Fire element
                bool validFire = netSync.TryApplyValidatedServerDamage(
                    77UL, new Vector3(8.5f, 0f, 0f), 99999, 50f, 1f, 2f, (int)ElementType.Fire, 10f, out _);
                Assert.IsTrue(validFire);
                Assert.IsTrue(enemy.IsBurning, "ElementType.Fire must propagate through NetworkEnemySync and ignite enemy.");
                Assert.Greater(enemy.CurrentHP, 3000, "Inflated stats must be clamped rather than one-shotting 5000 HP.");

                // Cooldown spam rejected
                bool spam = netSync.TryApplyValidatedServerDamage(
                    77UL, new Vector3(8.5f, 0f, 0f), 50, 1.0f, 1f, 0f, (int)ElementType.Physical, 10.02f, out string spamReason);
                Assert.IsFalse(spam);
                Assert.AreEqual("Cooldown", spamReason);

                // DirectNetworkDamageHandler propagates ElementType (Ice triggers ThermalShock on burning enemy)
                ElementType capturedElement = ElementType.Physical;
                CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
                enemy.SetCoopClientPuppetMode(true);
                enemy.DirectNetworkDamageHandler = (atk, mult, dir, kb, elemInt) =>
                {
                    capturedElement = (ElementType)elemInt;
                    return true;
                };

                var iceHit = new DamageInfo(40, 1f, 1f, 0f, null, element: ElementType.Ice);
                enemy.TakeDamage(in iceHit);
                Assert.AreEqual(ElementType.Ice, capturedElement);

                // Host authoritative damage with Ice after Fire triggers ThermalShock
                CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: true, playerCount: 2);
                enemy.SetCoopClientPuppetMode(false);
                Assert.IsTrue(netSync.TryApplyValidatedServerDamage(
                    77UL, new Vector3(8.5f, 0f, 0f), 40, 1.0f, 1f, 0f, (int)ElementType.Ice, 11.0f, out _));
                Assert.IsTrue(enemy.IsFrozen);
                Assert.AreEqual(ElementalReactionType.ThermalShock, enemy.LastReaction);
            }
            finally
            {
                CoopCombatRegistry.UnregisterEnemy(key);
            }
        }

        [Test]
        public void WorldGenerator_CoopClientGetsReturnPortalAndSyncedEvents_AndHostSpawnsWanderingMiniBossViaBridge()
        {
            var worldCfg = Track(ScriptableObject.CreateInstance<WorldConfigSO>());
            worldCfg.worldId = "world_coop_test";
            worldCfg.mode = GameModeType.Exploration;
            worldCfg.zoneCount = 4;
            worldCfg.zoneWidth = 30f;
            worldCfg.endBossSpawnChance = 0f; // No boss -> EndZoneReturnPortal spawns at end of zone

            var enemyData = Track(ScriptableObject.CreateInstance<EnemyDataSO>());
            enemyData.enemyId = "slime";
            enemyData.maxHP = 40;
            enemyData.prefab = Track(new GameObject("SlimePrefab", typeof(Rigidbody2D), typeof(EnemyAI)));
            worldCfg.enemyPool = new[] { enemyData };

            // 1) Co-op Client generates world and receives EndZoneReturnPortal + synced RandomEvents
            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
            var genClientGo = Track(new GameObject("WorldGenClient", typeof(WorldGenerator)));
            var genClient = genClientGo.GetComponent<WorldGenerator>();
            genClient.GenerateFromConfig(worldCfg, 424242);

            GameObject clientPortal = GameObject.Find("EndZoneReturnPortal");
            Assert.IsNotNull(clientPortal, "Co-op Client must receive EndZoneReturnPortal in 03_Exploration.");
            Track(clientPortal);
            GameObject genRoot = GameObject.Find("GeneratedWorld");
            if (genRoot != null) Track(genRoot);

            // 2) Co-op Host spawns WanderingMiniBoss through CoopRuntimeBridge.OnHostSpawnNetworkEnemy (not local Instantiate)
            worldCfg.randomEventTable = new[]
            {
                new RandomEventWeightEntry { eventType = WorldRandomEventType.WanderingMiniBoss, weight = 100f }
            };
            int hostEnemySpawns = 0;
            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: true, playerCount: 2);
            CoopRuntimeBridge.OnHostSpawnNetworkEnemy = (prefab, pos, rot) =>
            {
                hostEnemySpawns++;
                return Track(UnityEngine.Object.Instantiate(prefab, pos, rot));
            };

            var genHostGo = Track(new GameObject("WorldGenHost", typeof(WorldGenerator)));
            var genHost = genHostGo.GetComponent<WorldGenerator>();
            genHost.GenerateFromConfig(worldCfg, 515151);

            Assert.Greater(hostEnemySpawns, 0, "Host must spawn exploration enemies and WanderingMiniBoss via OnHostSpawnNetworkEnemy.");
        }

        [Test]
        public void NetworkSessionState_TeamWipeByCombatScene_DisconnectCounting_AndPlayerStatsCoopEdgeCase()
        {
            var netGo = Track(new GameObject("NetWipeSceneTest", typeof(NetworkSessionState)));
            var net = netGo.GetComponent<NetworkSessionState>();

            // Client 0 (Host) and Client 1 in 03_Exploration; Client 2 safe in 02_TownHub
            net.RegisterClientSceneForTests(0UL, "03_Exploration");
            net.RegisterClientSceneForTests(1UL, "03_Exploration");
            net.RegisterClientSceneForTests(2UL, "02_TownHub");

            // Only 1 of 2 players in 03_Exploration downed -> NO wipe
            net.SetClientDownedForTests(0UL, true);
            Assert.IsFalse(net.EvaluateTeamWipeForSceneForTests("03_Exploration"));
            Assert.IsFalse(net.EvaluateTeamWipeForSceneForTests("02_TownHub"));

            // Both players in 03_Exploration downed -> Wipe ONLY in 03_Exploration (TownHub player is NOT counted!)
            net.SetClientDownedForTests(1UL, true);
            Assert.IsTrue(net.EvaluateTeamWipeForSceneForTests("03_Exploration"));
            Assert.IsFalse(net.EvaluateTeamWipeForSceneForTests("02_TownHub"));

            // Disconnect counting: if Client 1 was alive and disconnects, remaining downed Client 0 triggers wipe in 03_Exploration
            net.SetClientDownedForTests(1UL, false);
            Assert.IsFalse(net.EvaluateTeamWipeForSceneForTests("03_Exploration"));
            net.RemoveClientForTests(1UL);
            Assert.IsTrue(net.EvaluateTeamWipeForSceneForTests("03_Exploration"));

            // PlayerStats edge case: IsCoopSessionActive && !IsDowned && !IsAlive must promote to Downed (never Solo respawn)
            CoopRuntimeBridge.SetSessionState(isCoopActive: false, isHost: false, playerCount: 1);
            var playerGo = Track(new GameObject("EdgePlayerStats", typeof(PlayerStats)));
            var stats = playerGo.GetComponent<PlayerStats>();
            stats.InitializeVitals();
            stats.ApplyDirectDamage(999); // Solo death: !IsAlive && !IsDowned
            Assert.IsFalse(stats.IsAlive);
            Assert.IsFalse(stats.IsDowned);

            bool? reportedDowned = null;
            CoopRuntimeBridge.OnLocalPlayerDownedChanged = d => reportedDowned = d;
            CoopRuntimeBridge.SetSessionState(isCoopActive: true, isHost: false, playerCount: 2);
            stats.StepDeathTimerForTests(0.1f, 0.1f);
            Assert.IsTrue(stats.IsDowned, "Co-op edge case (!IsAlive && !IsDowned) must enter Downed instead of Solo respawn.");
            Assert.AreEqual(true, reportedDowned);
        }

        [Test]
        public void CoopSessionManager_ReconnectionPolicy_RetriesWithBackoffAndFallsBackCleanly()
        {
            var mgrGo = Track(new GameObject("CoopReconnectTest", typeof(CoopSessionManager)));
            var mgr = mgrGo.GetComponent<CoopSessionManager>();

            mgr.ApplySimulatedSessionStateForTests(
                asHost: false,
                roomCode: "TEST99",
                roomName: "Sala Reconexión",
                new CoopPlayerSlotInfo("p1", "Host", "Vanguard", isHost: true, isLocal: false),
                new CoopPlayerSlotInfo("p2", "Client", "Mystic", isHost: false, isLocal: true));

            int attempts = 0;
            bool shouldSucceed = false;
            mgr.SetReconnectAttemptOverrideForTests((code, name) =>
            {
                attempts++;
                if (shouldSucceed)
                {
                    mgr.ApplySimulatedSessionStateForTests(false, code, "Sala Reconexión");
                    return Task.FromResult(true);
                }
                return Task.FromResult(false);
            });

            // 1) Transient disconnect -> enters Connecting/reconnecting with 1.5s backoff (does NOT kick to Solo)
            mgr.TriggerTransientDisconnectForTests("Drop");
            Assert.IsTrue(mgr.IsReconnecting);
            Assert.AreEqual(CoopSessionState.Connecting, mgr.State);
            Assert.AreEqual(1.5f, mgr.ReconnectCountdownSeconds, 0.01f);

            // 2) Attempt 1 fails -> schedules Attempt 2 with 3.0s backoff
            Assert.IsFalse(mgr.ExecuteReconnectAttemptForTestsAsync().GetAwaiter().GetResult());
            Assert.AreEqual(1, attempts);
            Assert.IsTrue(mgr.IsReconnecting);
            Assert.AreEqual(3.0f, mgr.ReconnectCountdownSeconds, 0.01f);

            // 3) Attempt 2 succeeds -> resets AttemptCount and clears IsReconnecting
            shouldSucceed = true;
            Assert.IsTrue(mgr.ExecuteReconnectAttemptForTestsAsync().GetAwaiter().GetResult());
            Assert.AreEqual(2, attempts);
            Assert.IsFalse(mgr.IsReconnecting);
            Assert.AreEqual(0, mgr.ReconnectionPolicy.AttemptCount);

            // 4) Exhausting MaxAttempts falls back cleanly to OfflineSolo/OfflineUnavailable
            shouldSucceed = false;
            mgr.TriggerTransientDisconnectForTests("Drop1"); // Attempt 1 (1.5s)
            for (int i = 0; i < CoopReconnectionPolicy.MaxAttempts; i++)
            {
                if (!mgr.IsReconnecting) break;
                mgr.ExecuteReconnectAttemptForTestsAsync().GetAwaiter().GetResult();
            }
            Assert.IsFalse(mgr.IsReconnecting);
            Assert.IsFalse(mgr.IsInSession);
            Assert.IsFalse(CoopRuntimeBridge.IsCoopSessionActive);
        }
    }
}
