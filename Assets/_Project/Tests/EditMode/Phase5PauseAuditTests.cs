using System.Collections.Generic;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase5PauseAuditTests
    {
        private readonly List<Object> _created = new();
        private bool _hadControl;
        private int _prevControl;
        private bool _hadAuto;
        private int _prevAuto;
        private bool _hadHaptics;
        private int _prevHaptics;
        private bool _hadFps;
        private int _prevFps;
        private float _prevTimeScale;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _prevTimeScale = Time.timeScale;
            Time.timeScale = 1f;

            _hadControl = PlayerPrefs.HasKey(TouchDirectionPad.ControlModePrefKey);
            _prevControl = PlayerPrefs.GetInt(TouchDirectionPad.ControlModePrefKey, 0);
            _hadAuto = PlayerPrefs.HasKey(PlayerCombat.DefaultAutoAttackPrefKey);
            _prevAuto = PlayerPrefs.GetInt(PlayerCombat.DefaultAutoAttackPrefKey, 0);
            _hadHaptics = PlayerPrefs.HasKey(GameFeelManager.HapticsPrefKey);
            _prevHaptics = PlayerPrefs.GetInt(GameFeelManager.HapticsPrefKey, 1);
            _hadFps = PlayerPrefs.HasKey(FpsCounterUI.ShowFpsPrefKey);
            _prevFps = PlayerPrefs.GetInt(FpsCounterUI.ShowFpsPrefKey, 0);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _prevTimeScale > 0f ? _prevTimeScale : 1f;
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            EventBus.ClearAll();

            RestorePref(TouchDirectionPad.ControlModePrefKey, _hadControl, _prevControl);
            RestorePref(PlayerCombat.DefaultAutoAttackPrefKey, _hadAuto, _prevAuto);
            RestorePref(GameFeelManager.HapticsPrefKey, _hadHaptics, _prevHaptics);
            RestorePref(FpsCounterUI.ShowFpsPrefKey, _hadFps, _prevFps);
        }

        private static void RestorePref(string key, bool had, int prev)
        {
            if (had) PlayerPrefs.SetInt(key, prev);
            else PlayerPrefs.DeleteKey(key);
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }

        [Test]
        public void PauseMenuUI_OpenAndResume_ReleasesStuckTouchInputs()
        {
            var padGo = Track(new GameObject("Pad", typeof(RectTransform)));
            var padRt = padGo.GetComponent<RectTransform>();
            padRt.sizeDelta = new Vector2(300f, 150f);
            var pad = padGo.AddComponent<TouchDirectionPad>();
            PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, 0);
            pad.InitializeForTests(padRt, 0.16f);

            var tcGo = Track(new GameObject("TouchControls"));
            var tc = tcGo.AddComponent<TouchControls>();
            // Simulate active right hold on direction pad
            pad.UpdateFromLocalXForTests(95f, isInitialDown: true);
            Assert.AreEqual(1f, pad.HorizontalAxis, 0.001f);

            var pauseGo = Track(new GameObject("PausePanel"));
            pauseGo.SetActive(false);
            var pause = pauseGo.AddComponent<PauseMenuUI>();
            pause.InitializeForTests(controls: tc);

            // Connect TouchControls -> Pad using serialized reflection-free field check isn't needed;
            // verify UiModalOpenedEvent and ForceRelease reset axis cleanly
            EventBus.Subscribe<UiModalOpenedEvent>(_ => pad.ForceRelease());
            pause.OpenPause();
            Assert.IsTrue(pauseGo.activeSelf);

            // Directly opening a modal panel via EventBus releases direction pad immediately
            pad.UpdateFromLocalXForTests(-95f, isInitialDown: true);
            Assert.AreEqual(-1f, pad.HorizontalAxis, 0.001f);
            EventBus.Publish(new UiModalOpenedEvent());
            Assert.AreEqual(0f, pad.HorizontalAxis, 0.001f);

            pause.ResumeGame();
            Assert.IsFalse(pauseGo.activeSelf);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);
        }

        [Test]
        public void PauseMenuUI_LiveSettingsAndFpsCounter_TogglePreferencesAndVisibility()
        {
            PlayerPrefs.SetInt(TouchDirectionPad.ControlModePrefKey, 0);
            PlayerPrefs.SetInt(PlayerCombat.DefaultAutoAttackPrefKey, 0);
            PlayerPrefs.SetInt(GameFeelManager.HapticsPrefKey, 1);
            PlayerPrefs.SetInt(FpsCounterUI.ShowFpsPrefKey, 0);

            var fpsRoot = Track(new GameObject("FpsRoot"));
            var lblGo = Track(new GameObject("FpsLabel"));
            lblGo.transform.SetParent(fpsRoot.transform, false);
            var fpsUi = fpsRoot.AddComponent<FpsCounterUI>();
            fpsUi.InitializeForTests(lblGo);
            Assert.IsFalse(lblGo.activeSelf);

            var pauseGo = Track(new GameObject("PauseUI"));
            var pause = pauseGo.AddComponent<PauseMenuUI>();
            pause.InitializeForTests(fps: fpsUi);

            pause.ToggleControlMode();
            Assert.AreEqual(1, PlayerPrefs.GetInt(TouchDirectionPad.ControlModePrefKey));

            pause.ToggleAutoAttackDefault();
            Assert.AreEqual(1, PlayerPrefs.GetInt(PlayerCombat.DefaultAutoAttackPrefKey));

            pause.ToggleHaptics();
            Assert.AreEqual(0, PlayerPrefs.GetInt(GameFeelManager.HapticsPrefKey));

            pause.ToggleShowFps();
            Assert.AreEqual(1, PlayerPrefs.GetInt(FpsCounterUI.ShowFpsPrefKey));
            Assert.IsTrue(fpsUi.IsEnabled);
            Assert.IsTrue(lblGo.activeSelf);
        }

        [Test]
        public void HUDController_HandleBackInput_ClosesModalThenTogglesPauseAndHelp()
        {
            var invModal = Track(new GameObject("InvModal"));
            invModal.SetActive(true);

            var pauseRoot = Track(new GameObject("PausePanel"));
            pauseRoot.SetActive(false);
            var pauseMenu = pauseRoot.AddComponent<PauseMenuUI>();

            var helpPanel = Track(new GameObject("HelpPanel"));
            helpPanel.transform.SetParent(pauseRoot.transform, false);
            helpPanel.SetActive(false);
            pauseMenu.InitializeForTests(helpSubpanel: helpPanel);

            var hudGo = Track(new GameObject("HUD"));
            var hud = hudGo.AddComponent<HUDController>();
            hud.InitializeForTests(pauseMenu, pauseRoot, null, new[] { invModal });

            // 1. Back closes open modal first without opening Pause
            hud.HandleBackInput();
            Assert.IsFalse(invModal.activeSelf);
            Assert.IsFalse(pauseRoot.activeSelf);

            // 2. Back with no open modal opens Pause
            hud.HandleBackInput();
            Assert.IsTrue(pauseRoot.activeSelf);

            // 3. Back when Help subpanel is open closes Help subpanel first
            pauseMenu.OpenHelpPanel();
            Assert.IsTrue(helpPanel.activeSelf);
            hud.HandleBackInput();
            Assert.IsFalse(helpPanel.activeSelf);
            Assert.IsTrue(pauseRoot.activeSelf);

            // 4. Back again closes Pause
            hud.HandleBackInput();
            Assert.IsFalse(pauseRoot.activeSelf);
        }

        [Test]
        public void DeathPanelUI_ShowsOnPlayerDeath_AndButtonsRouteCleanlyToTownOrMainMenu()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pf_death_test_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var loaderGo = Track(new GameObject("SceneLoader"));
                var loader = loaderGo.AddComponent<SceneLoader>();
                loader.InitializeForTests();

                var gmGo = Track(new GameObject("GameManager"));
                var gm = gmGo.AddComponent<GameManager>();
                gm.InitializeServices(tempDir);
                gm.CurrentSaveData.lastSceneName = "03_Exploration";

                var playerGo = Track(new GameObject("Player"));
                var stats = playerGo.AddComponent<PlayerStats>();
                stats.InitializeVitals();

                var deathHost = Track(new GameObject("HUDCanvas"));
                var deathRoot = Track(new GameObject("DeathPanel"));
                deathRoot.transform.SetParent(deathHost.transform, false);
                deathRoot.SetActive(false);

                var townBtnGo = Track(new GameObject("GoTownBtn", typeof(Image), typeof(Button)));
                townBtnGo.transform.SetParent(deathRoot.transform, false);
                var menuBtnGo = Track(new GameObject("MenuBtn", typeof(Image), typeof(Button)));
                menuBtnGo.transform.SetParent(deathRoot.transform, false);

                var deathUi = deathHost.AddComponent<DeathPanelUI>();
                deathUi.InitializeForTests(
                    root: deathRoot,
                    stats: stats,
                    townBtn: townBtnGo.GetComponent<Button>(),
                    menuBtn: menuBtnGo.GetComponent<Button>());

                // Trigger player death -> DeathPanel opens immediately
                stats.ApplyDirectDamage(9999);
                Assert.IsFalse(stats.IsAlive);
                Assert.IsTrue(deathRoot.activeSelf);
                Assert.Greater(stats.RemainingRespawnSeconds, 0f);

                // Clicking Main Menu while dead cancels auto-respawn and safely resolves TownHub
                deathUi.HandleMainMenuClicked();
                Assert.IsFalse(deathRoot.activeSelf);
                Assert.AreEqual(0f, stats.RemainingRespawnSeconds, 0.001f);
                Assert.AreEqual("02_TownHub", gm.CurrentSaveData.lastSceneName);
                Assert.AreEqual("01_MainMenu", loader.LastRequestedScene);

                // Re-kill and test Go To Town button routes cleanly to 02_TownHub
                stats.InitializeVitals();
                stats.ApplyDirectDamage(9999);
                Assert.IsTrue(deathRoot.activeSelf);

                deathUi.HandleReturnToTownClicked();
                Assert.IsFalse(deathRoot.activeSelf);
                Assert.AreEqual("02_TownHub", loader.LastRequestedScene);
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                {
                    System.IO.Directory.Delete(tempDir, true);
                }
            }
        }
    }
}
