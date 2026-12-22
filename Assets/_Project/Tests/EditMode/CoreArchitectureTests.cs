using System;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    // Capture only the specific diagnostic under test, for the duration of one synchronous call.
    // Any unrelated message still reaches Unity's original handler and the test runner.
    internal sealed class ExpectedDiagnostic : ILogHandler, IDisposable
    {
        private readonly ILogHandler _original = Debug.unityLogger.logHandler;
        private readonly Exception _expectedException;
        private readonly string _backupPath;
        private int _count;
        private string _warning;

        private ExpectedDiagnostic(Exception exception, string backupPath)
        {
            _expectedException = exception;
            _backupPath = backupPath;
            Debug.unityLogger.logHandler = this;
        }

        public void Dispose() => Debug.unityLogger.logHandler = _original;

        public static void AssertLogged(Exception expected, Action action)
        {
            using var capture = new ExpectedDiagnostic(expected, null);
            action();
            Assert.AreEqual(1, capture._count, "The listener exception must be reported exactly once.");
        }

        public static SaveLoadResult LoadExpectingRecovery(SaveSystem system, string slot)
        {
            using var capture = new ExpectedDiagnostic(null, system.GetBackupPath(slot));
            SaveLoadResult result = system.Load(slot);
            Assert.AreEqual(1, capture._count, "Recovery must report exactly one warning.");
            Assert.AreEqual($"[SaveSystem] {result.ErrorMessage} ({capture._backupPath})", capture._warning);
            return result;
        }

        public void LogException(Exception exception, UnityEngine.Object context)
        {
            if (ReferenceEquals(exception, _expectedException)) _count++;
            else _original.LogException(exception, context);
        }

        public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args)
        {
            if (type == LogType.Warning && _backupPath != null)
            {
                string message = string.Format(format, args);
                if (message.StartsWith("[SaveSystem] Primary save ", StringComparison.Ordinal)
                    && message.EndsWith($"Recovered from backup. ({_backupPath})", StringComparison.Ordinal))
                {
                    _warning = message;
                    _count++;
                    return;
                }
            }
            _original.LogFormat(type, context, format, args);
        }
    }

    public sealed class CoreArchitectureTests
    {
        private sealed class DummyPoolable : MonoBehaviour, IPoolable
        {
            public int SpawnCount { get; private set; }
            public int ReturnCount { get; private set; }

            public void OnSpawnFromPool() => SpawnCount++;
            public void OnReturnToPool() => ReturnCount++;
        }

        private string _tempSaveDir;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempSaveDir = Path.Combine(Path.GetTempPath(), $"PixelFrontierTests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempSaveDir);
        }

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            if (!string.IsNullOrEmpty(_tempSaveDir) && Directory.Exists(_tempSaveDir))
            {
                Directory.Delete(_tempSaveDir, true);
            }
        }

        [Test]
        public void EventBus_PublishSubscribeAndReentrantUnsubscribe_WorksSafely()
        {
            int callCount = 0;
            Action<GameStateChangedEvent> firstListener = null;
            firstListener = _ =>
            {
                callCount++;
                EventBus.Unsubscribe(firstListener);
            };

            int secondCallCount = 0;
            void SecondListener(GameStateChangedEvent evt)
            {
                if (evt.CurrentState == GameState.TownHub)
                {
                    secondCallCount++;
                }
            }

            EventBus.Subscribe(firstListener);
            EventBus.Subscribe<GameStateChangedEvent>(SecondListener);

            EventBus.Publish(new GameStateChangedEvent(GameState.Boot, GameState.TownHub));
            EventBus.Publish(new GameStateChangedEvent(GameState.TownHub, GameState.Exploring));

            Assert.AreEqual(1, callCount);
            Assert.AreEqual(1, secondCallCount);
            Assert.AreEqual(1, EventBus.GetSubscriberCount<GameStateChangedEvent>());
        }

        [Test]
        public void EventBus_ListenerException_DoesNotBlockOtherListeners()
        {
            var expected = new InvalidOperationException("Simulated listener error");

            bool secondCalled = false;
            EventBus.Subscribe<GameStateChangedEvent>(_ => throw expected);
            EventBus.Subscribe<GameStateChangedEvent>(_ => secondCalled = true);

            ExpectedDiagnostic.AssertLogged(expected, () =>
                EventBus.Publish(new GameStateChangedEvent(GameState.Boot, GameState.MainMenu)));

            Assert.IsTrue(secondCalled);
        }

        [Test]
        public void ObjectPool_PrewarmSpawnDespawn_ReusesInstanceAndInvokesCallbacks()
        {
            var poolGo = new GameObject("TestPool");
            var pool = poolGo.AddComponent<ObjectPool>();

            var prefab = new GameObject("TestPrefab");
            prefab.AddComponent<DummyPoolable>();

            try
            {
                pool.Prewarm(prefab, 2);
                Assert.AreEqual(2, pool.GetAvailableCount(prefab));
                Assert.AreEqual(0, pool.GetActiveCount(prefab));

                GameObject first = pool.Spawn(prefab, Vector3.one, Quaternion.identity);
                var poolable = first.GetComponent<DummyPoolable>();

                Assert.IsTrue(first.activeSelf);
                Assert.AreEqual(1, poolable.SpawnCount);
                Assert.AreEqual(1, pool.GetAvailableCount(prefab));
                Assert.AreEqual(1, pool.GetActiveCount(prefab));

                pool.Despawn(first);
                pool.Despawn(first); // Double despawn must be safe no-op.

                Assert.IsFalse(first.activeSelf);
                Assert.AreEqual(1, poolable.ReturnCount);
                Assert.AreEqual(2, pool.GetAvailableCount(prefab));
                Assert.AreEqual(0, pool.GetActiveCount(prefab));

                GameObject second = pool.Spawn(prefab, Vector3.zero, Quaternion.identity);
                Assert.AreSame(first, second);
                Assert.AreEqual(2, poolable.SpawnCount);

                pool.Despawn(second);
                pool.ClearAllPools();
                Assert.AreEqual(0, pool.GetAvailableCount(prefab));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(prefab);
                UnityEngine.Object.DestroyImmediate(poolGo);
            }
        }

        [Test]
        public void SaveSystem_AtomicSaveAndLoad_PreservesDataAndCreatesBackup()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            var data = PlayerSaveData.CreateDefault();
            data.heroName = "Kael";
            data.heroArchetype = "Mystic";
            data.level = 7;
            data.gold = 1250;
            data.survivalTokens = 30;
            data.gems = 15;
            data.smelterUnlocked = true;
            data.inventory.Add(new InventorySlotSaveData { itemId = "wood", quantity = 42 });
            data.discoveredRecipeIds.Add("wood_wall");
            data.completedQuestIds.Add("quest_01");

            SaveOperationResult saveResult = saveSystem.Save(data, "slot_test");

            Assert.IsTrue(saveResult.Success, saveResult.ErrorMessage);
            Assert.IsTrue(File.Exists(saveSystem.GetPrimaryPath("slot_test")));
            Assert.IsTrue(File.Exists(saveSystem.GetBackupPath("slot_test")));
            Assert.IsFalse(File.Exists(saveSystem.GetTempPath("slot_test")));
            Assert.IsFalse(string.IsNullOrEmpty(saveResult.Checksum));

            SaveLoadResult loadResult = saveSystem.Load("slot_test");

            Assert.IsTrue(loadResult.Success, loadResult.ErrorMessage);
            Assert.IsFalse(loadResult.LoadedFromBackup);
            Assert.IsFalse(loadResult.CreatedNew);
            Assert.AreEqual("Kael", loadResult.Data.heroName);
            Assert.AreEqual("Mystic", loadResult.Data.heroArchetype);
            Assert.AreEqual(7, loadResult.Data.level);
            Assert.AreEqual(1250, loadResult.Data.gold);
            Assert.AreEqual(30, loadResult.Data.survivalTokens);
            Assert.AreEqual(15, loadResult.Data.gems);
            Assert.IsTrue(loadResult.Data.smelterUnlocked);
            Assert.AreEqual(1, loadResult.Data.inventory.Count);
            Assert.AreEqual("wood", loadResult.Data.inventory[0].itemId);
            Assert.AreEqual(42, loadResult.Data.inventory[0].quantity);
        }

        [Test]
        public void SaveSystem_CorruptedJson_RecoversFromBackupAndRepairsPrimary()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            var initial = PlayerSaveData.CreateDefault();
            initial.gold = 500;
            Assert.IsTrue(saveSystem.Save(initial, "slot_corrupt").Success);

            File.WriteAllText(saveSystem.GetPrimaryPath("slot_corrupt"), "{ broken json !!!");

            SaveLoadResult recovered = ExpectedDiagnostic.LoadExpectingRecovery(saveSystem, "slot_corrupt");

            Assert.IsTrue(recovered.Success, recovered.ErrorMessage);
            Assert.IsTrue(recovered.LoadedFromBackup);
            Assert.AreEqual(500, recovered.Data.gold);

            // Primary should now be auto-repaired.
            SaveLoadResult secondLoad = saveSystem.Load("slot_corrupt");
            Assert.IsTrue(secondLoad.Success);
            Assert.IsFalse(secondLoad.LoadedFromBackup);
            Assert.AreEqual(500, secondLoad.Data.gold);
        }

        [Test]
        public void SaveSystem_TamperedChecksum_RecoversFromBackup()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            var initial = PlayerSaveData.CreateDefault();
            initial.gold = 300;
            Assert.IsTrue(saveSystem.Save(initial, "slot_tamper").Success);

            string primaryPath = saveSystem.GetPrimaryPath("slot_tamper");
            string content = File.ReadAllText(primaryPath);
            string tampered = content.Replace("\\\"gold\\\":300", "\\\"gold\\\":999999");
            Assert.AreNotEqual(content, tampered);
            File.WriteAllText(primaryPath, tampered);

            SaveLoadResult recovered = ExpectedDiagnostic.LoadExpectingRecovery(saveSystem, "slot_tamper");

            Assert.IsTrue(recovered.Success, recovered.ErrorMessage);
            Assert.IsTrue(recovered.LoadedFromBackup);
            Assert.AreEqual(300, recovered.Data.gold);
        }

        [Test]
        public void SaveSystem_MissingPrimary_RecoversFromBackup()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            var initial = PlayerSaveData.CreateDefault();
            initial.gold = 777;
            Assert.IsTrue(saveSystem.Save(initial, "slot_missing").Success);

            File.Delete(saveSystem.GetPrimaryPath("slot_missing"));

            SaveLoadResult recovered = ExpectedDiagnostic.LoadExpectingRecovery(saveSystem, "slot_missing");

            Assert.IsTrue(recovered.Success);
            Assert.IsTrue(recovered.LoadedFromBackup);
            Assert.AreEqual(777, recovered.Data.gold);
            Assert.IsTrue(File.Exists(saveSystem.GetPrimaryPath("slot_missing")));
        }

        [Test]
        public void SaveSystem_NoFilesExist_CreatesDefaultSaveData()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            SaveLoadResult result = saveSystem.Load("slot_new");

            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.CreatedNew);
            Assert.IsFalse(result.LoadedFromBackup);
            Assert.NotNull(result.Data);
            Assert.AreEqual(1, result.Data.level);
        }

        [Test]
        public void SaveSystem_BothPrimaryAndBackupCorrupted_ReturnsFailure()
        {
            var saveSystem = new SaveSystem(_tempSaveDir);
            var initial = PlayerSaveData.CreateDefault();
            Assert.IsTrue(saveSystem.Save(initial, "slot_both_bad").Success);

            File.WriteAllText(saveSystem.GetPrimaryPath("slot_both_bad"), "corrupt1");
            File.WriteAllText(saveSystem.GetBackupPath("slot_both_bad"), "corrupt2");

            SaveLoadResult result = saveSystem.Load("slot_both_bad");

            Assert.IsFalse(result.Success);
            Assert.IsNull(result.Data);
        }

        [Test]
        public void GameManager_SetStateAndSaveLoad_PublishesEvents()
        {
            var gmGo = new GameObject("TestGameManager");
            var gm = gmGo.AddComponent<GameManager>();

            try
            {
                bool stateEventReceived = false;
                bool saveEventReceived = false;
                bool loadEventReceived = false;

                EventBus.Subscribe<GameStateChangedEvent>(e =>
                {
                    if (e.PreviousState == GameState.Boot && e.CurrentState == GameState.TownHub)
                    {
                        stateEventReceived = true;
                    }
                });
                EventBus.Subscribe<SaveCompletedEvent>(e => saveEventReceived = e.Success);
                EventBus.Subscribe<SaveLoadedEvent>(e => loadEventReceived = e.Success);

                gm.InitializeServices(_tempSaveDir);
                gm.SetState(GameState.TownHub);
                gm.CurrentSaveData.gold = 250;
                SaveOperationResult saveResult = gm.SaveGame();
                SaveLoadResult loadResult = gm.LoadGame();

                Assert.IsTrue(stateEventReceived);
                Assert.IsTrue(saveEventReceived);
                Assert.IsTrue(loadEventReceived);
                Assert.IsTrue(saveResult.Success);
                Assert.IsTrue(loadResult.Success);
                Assert.AreEqual(250, gm.CurrentSaveData.gold);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gmGo);
            }
        }
    }
}
