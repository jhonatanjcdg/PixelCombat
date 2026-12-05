using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase5PolishAudioTests
    {
        private string _tempDir;
        private readonly List<GameObject> _createdObjects = new List<GameObject>();
        private bool _hadMusicPref;
        private float _prevMusicPref;
        private bool _hadSfxPref;
        private float _prevSfxPref;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempDir = Path.Combine(Path.GetTempPath(), $"PixelFrontierP5Tests_{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            _hadMusicPref = PlayerPrefs.HasKey(AudioManager.MusicVolumePrefKey);
            _prevMusicPref = PlayerPrefs.GetFloat(AudioManager.MusicVolumePrefKey, 0.7f);
            _hadSfxPref = PlayerPrefs.HasKey(AudioManager.SfxVolumePrefKey);
            _prevSfxPref = PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey, 0.85f);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }
            _createdObjects.Clear();
            EventBus.ClearAll();

            if (_hadMusicPref)
                PlayerPrefs.SetFloat(AudioManager.MusicVolumePrefKey, _prevMusicPref);
            else
                PlayerPrefs.DeleteKey(AudioManager.MusicVolumePrefKey);

            if (_hadSfxPref)
                PlayerPrefs.SetFloat(AudioManager.SfxVolumePrefKey, _prevSfxPref);
            else
                PlayerPrefs.DeleteKey(AudioManager.SfxVolumePrefKey);

            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        private GameObject TrackGo(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        [Test]
        public void PlayerStats_ApplyArchetype_AppliesVanguardAndMysticBaseStats()
        {
            var go = TrackGo("PlayerStatsArchetypeTest");
            var stats = go.AddComponent<PlayerStats>();

            stats.ApplyArchetype("Vanguard");
            Assert.AreEqual("Vanguard", stats.ActiveArchetype);
            Assert.AreEqual(120, stats.MaxHP);
            Assert.AreEqual(5, stats.Defense);
            Assert.AreEqual(40, stats.MaxMP);
            Assert.AreEqual(10, stats.Attack);
            Assert.AreEqual(120, stats.CurrentHP);
            Assert.AreEqual(40, stats.CurrentMP);

            stats.ApplyArchetype("Mística");
            Assert.AreEqual("Mystic", stats.ActiveArchetype);
            Assert.AreEqual(95, stats.MaxHP);
            Assert.AreEqual(8, stats.Defense);
            Assert.AreEqual(70, stats.MaxMP);
            Assert.AreEqual(9, stats.Attack);
            Assert.AreEqual(95, stats.CurrentHP);
            Assert.AreEqual(70, stats.CurrentMP);
        }

        [Test]
        public void GameManager_StartNewGame_PersistsArchetypeAndResolvesTownContinueScene()
        {
            var go = TrackGo("GameManagerArchetypeTest");
            go.SetActive(false);
            var gm = go.AddComponent<GameManager>();
            gm.InitializeServices(_tempDir);

            Assert.IsFalse(gm.HasExistingSave());

            SaveOperationResult result = gm.StartNewGame("Mystic");
            Assert.IsTrue(result.Success, result.ErrorMessage);
            Assert.IsTrue(gm.HasExistingSave());
            Assert.AreEqual("Mystic", gm.CurrentSaveData.heroArchetype);
            Assert.AreEqual("02_TownHub", gm.CurrentSaveData.lastSceneName);
            Assert.AreEqual("02_TownHub", SceneLoader.ResolveContinueScene(gm.CurrentSaveData));

            var saveSystem = new SaveSystem(_tempDir);
            SaveLoadResult reloaded = saveSystem.Load();
            Assert.IsTrue(reloaded.Success);
            Assert.AreEqual("Mystic", reloaded.Data.heroArchetype);

            var playerGo = TrackGo("ReloadedPlayer");
            var stats = playerGo.AddComponent<PlayerStats>();
            stats.ApplyArchetype(reloaded.Data.heroArchetype);
            Assert.AreEqual(95, stats.MaxHP);
            Assert.AreEqual(8, stats.Defense);
            Assert.AreEqual(70, stats.MaxMP);
            Assert.AreEqual(9, stats.Attack);
        }

        [Test]
        public void AudioManager_ResolveTrackForScene_MapsAllCoreScenes()
        {
            Assert.AreEqual(MusicTrack.MenuTown, AudioManager.ResolveTrackForScene("00_Boot"));
            Assert.AreEqual(MusicTrack.MenuTown, AudioManager.ResolveTrackForScene("01_MainMenu"));
            Assert.AreEqual(MusicTrack.MenuTown, AudioManager.ResolveTrackForScene("02_TownHub"));
            Assert.AreEqual(MusicTrack.Exploration, AudioManager.ResolveTrackForScene("03_Exploration"));
            Assert.AreEqual(MusicTrack.ArenaBoss, AudioManager.ResolveTrackForScene("04_Arena"));
            Assert.AreEqual(MusicTrack.Exploration, AudioManager.ResolveTrackForScene("05_Survival"));
        }

        [Test]
        public void AudioManager_VolumeSetters_ClampAndPersistInPlayerPrefs()
        {
            var go = TrackGo("AudioManagerVolumeTest");
            var audio = go.AddComponent<AudioManager>();
            audio.InitializeForTests();

            audio.SetMusicVolume(0.42f);
            audio.SetSfxVolume(0.65f);

            Assert.AreEqual(0.42f, audio.MusicVolume, 0.001f);
            Assert.AreEqual(0.65f, audio.SfxVolume, 0.001f);
            Assert.AreEqual(0.42f, PlayerPrefs.GetFloat(AudioManager.MusicVolumePrefKey), 0.001f);
            Assert.AreEqual(0.65f, PlayerPrefs.GetFloat(AudioManager.SfxVolumePrefKey), 0.001f);

            audio.SetMusicVolume(2.5f);
            audio.SetSfxVolume(-0.3f);
            Assert.AreEqual(1f, audio.MusicVolume, 0.001f);
            Assert.AreEqual(0f, audio.SfxVolume, 0.001f);
        }

        [Test]
        public void AudioManager_PlaySFX_ReturnsPitchWithinRetroVariationBounds()
        {
            var go = TrackGo("AudioManagerPitchTest");
            var audio = go.AddComponent<AudioManager>();
            audio.InitializeForTests();

            for (int i = 0; i < 30; i++)
            {
                float pitch = audio.PlaySFX(SfxId.Hit);
                Assert.GreaterOrEqual(pitch, AudioManager.MinSfxPitch);
                Assert.LessOrEqual(pitch, AudioManager.MaxSfxPitch);
            }
        }

        [Test]
        public void SceneLoader_ResolveContinueScene_DefaultsToTownHubWhenMissingOrMenu()
        {
            Assert.AreEqual("02_TownHub", SceneLoader.ResolveContinueScene(null));

            var save = PlayerSaveData.CreateDefault();
            save.lastSceneName = "00_Boot";
            Assert.AreEqual("02_TownHub", SceneLoader.ResolveContinueScene(save));

            save.lastSceneName = "01_MainMenu";
            Assert.AreEqual("02_TownHub", SceneLoader.ResolveContinueScene(save));

            save.lastSceneName = "03_Exploration";
            Assert.AreEqual("03_Exploration", SceneLoader.ResolveContinueScene(save));
        }

        [Test]
        public void SceneLoader_LoadScene_UpdatesLastRequestedAndFiresEvent()
        {
            var go = TrackGo("SceneLoaderTest");
            var loader = go.AddComponent<SceneLoader>();
            loader.InitializeForTests();

            string startedScene = null;
            loader.OnSceneTransitionStarted += s => startedScene = s;

            loader.LoadScene("01_MainMenu", useFade: true);

            Assert.AreEqual("01_MainMenu", loader.LastRequestedScene);
            Assert.AreEqual("01_MainMenu", startedScene);
        }
    }
}
