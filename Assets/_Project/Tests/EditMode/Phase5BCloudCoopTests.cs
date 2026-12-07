using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Core.CloudSave;
using PixelFrontier.Multiplayer;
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
    }
}
