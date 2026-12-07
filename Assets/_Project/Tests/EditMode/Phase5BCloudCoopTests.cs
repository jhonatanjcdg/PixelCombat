using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Core.CloudSave;
using PixelFrontier.Inventory;
using PixelFrontier.Multiplayer;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using PixelFrontier.UI;
using PixelFrontier.World;
using UnityEngine;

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

            // Base pet Lv.3
            sync.ApplyRemotePetVisual("pet_slime", level: 3, evolved: false, new Vector2(4f, 2f), flipX: true, petDb);
            Assert.IsTrue(petRoot.activeSelf);
            Assert.AreSame(baseSprite, petSr.sprite);
            Assert.IsTrue(petSr.flipX);
            Assert.AreEqual(1.0f, petRoot.transform.localScale.x, 0.001f);

            // Evolved pet Lv.10 switches sprite and scales to 1.25x
            sync.ApplyRemotePetVisual("pet_slime", level: 10, evolved: true, new Vector2(6f, 2.5f), flipX: false, petDb);
            Assert.AreSame(evoSprite, petSr.sprite);
            Assert.IsFalse(petSr.flipX);
            Assert.AreEqual(1.25f, petRoot.transform.localScale.x, 0.001f);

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
    }
}
