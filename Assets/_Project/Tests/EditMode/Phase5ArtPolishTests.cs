using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.Tests.EditMode
{
    public sealed class Phase5ArtPolishTests
    {
        private readonly List<UnityEngine.Object> _toDestroy = new();
        private float _savedShakeMult;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _savedShakeMult = CameraFollow2D.ShakeIntensityMultiplier;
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
            CameraFollow2D.SetShakeIntensityMultiplier(_savedShakeMult);
        }

        private GameObject Track(GameObject go)
        {
            _toDestroy.Add(go);
            return go;
        }

        [Test]
        public void ArtDirectionPalette_AllBiomesAndTown_GuaranteeNightVisibilityFloor()
        {
            Assert.AreEqual(24, ArtDirectionPalette.CanonicalGameplayPPU);
            Assert.AreEqual(320, ArtDirectionPalette.CanonicalRefWidth);
            Assert.AreEqual(180, ArtDirectionPalette.CanonicalRefHeight);

            BiomePaletteProfile town = ArtDirectionPalette.GetTownPalette();
            Assert.GreaterOrEqual(town.AmbientNightIntensity, ArtDirectionPalette.MinNightVisibilityIntensity);

            foreach (BiomeIdentityType biome in Enum.GetValues(typeof(BiomeIdentityType)))
            {
                BiomePaletteProfile profile = ArtDirectionPalette.GetPalette(biome);
                Assert.GreaterOrEqual(profile.AmbientNightIntensity, ArtDirectionPalette.MinNightVisibilityIntensity);
                Assert.Greater(profile.AmbientDayIntensity, 0.7f);
            }
        }

        [Test]
        public void BiomeAtmosphere_And_Parallax_ApplyLightingPointLightsAndHorizonLock()
        {
            var lightGo = Track(new GameObject("GlobalLightTest", typeof(Light2D)));
            var globalLight = lightGo.GetComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;

            var atmGo = Track(new GameObject("AtmTest", typeof(BiomeAtmosphereController)));
            var atm = atmGo.GetComponent<BiomeAtmosphereController>();
            atm.ApplyBiome(BiomeIdentityType.InfernoDepths);
            atm.ApplyDayNightBlend(1f);
            Assert.GreaterOrEqual(globalLight.intensity, ArtDirectionPalette.MinNightVisibilityIntensity);

            var torchGo = Track(new GameObject("TorchTest"));
            Light2D pt = BiomeAtmosphereController.AttachDynamicPointLight(torchGo, Color.yellow, 0.9f, 3.5f, flicker: true);
            Assert.IsNotNull(pt);
            Assert.AreEqual(Light2D.LightType.Point, pt.lightType);
            Assert.IsNotNull(torchGo.GetComponentInChildren<Light2DFlicker>());

            var parGo = Track(new GameObject("ParallaxTest", typeof(ParallaxBackground2D)));
            var par = parGo.GetComponent<ParallaxBackground2D>();
            par.SetAutoDriftSpeed(0.45f);
            Assert.AreEqual(0.45f, par.AutoDriftSpeedX, 0.001f);
            Vector3 p = par.ComputeParallaxPosition(new Vector3(0f, 2f, 5f), Vector3.zero, new Vector3(10f, 8f, 0f));
            Assert.AreEqual(2f, p.y, 0.001f);
        }

        [Test]
        public void PlayerVisualAnimator_HasFullStateSet_AndVfxManagerProvidesPooledEmitters()
        {
            Assert.AreEqual(13, Enum.GetValues(typeof(PlayerAnimState)).Length);

            var vfxGo = Track(new GameObject("VfxTest", typeof(VFXManager)));
            var vfx = vfxGo.GetComponent<VFXManager>();
            Assert.DoesNotThrow(() =>
            {
                vfx.SpawnWalkDust(Vector3.zero, 1f);
                vfx.SpawnLandingDust(Vector3.zero);
                vfx.SpawnMaterialFragments(Vector3.zero, true);
                vfx.SpawnMagicExplosion(Vector3.zero, Color.cyan);
                vfx.SpawnRareLootBeam(Vector3.zero, Color.yellow);
                vfx.SpawnChestOpenBurst(Vector3.zero);
                vfx.SpawnBossDefeatCelebration(Vector3.zero, Color.red);
            });
        }

        [Test]
        public void CameraFollow_MobileAspects_ShakePrefs_AndScenePixelPerfectAudit()
        {
            Assert.IsTrue(CameraFollow2D.IsSupportedMobileAspect(1920f, 1080f)); // 16:9
            Assert.IsTrue(CameraFollow2D.IsSupportedMobileAspect(2160f, 1080f)); // 18:9
            Assert.IsTrue(CameraFollow2D.IsSupportedMobileAspect(2340f, 1080f)); // 19.5:9
            Assert.IsTrue(CameraFollow2D.IsSupportedMobileAspect(2400f, 1080f)); // 20:9

            CameraFollow2D.SetShakeIntensityMultiplier(0.5f);
            Assert.AreEqual(0.5f, CameraFollow2D.ShakeIntensityMultiplier, 0.001f);

            string bootYaml = File.ReadAllText("Assets/_Project/Scenes/00_Boot.unity");
            Assert.IsTrue(bootYaml.Contains("m_CropFrame: 0"), "00_Boot should use m_CropFrame: 0");

            string[] gameplayScenes =
            {
                "Assets/_Project/Scenes/02_TownHub.unity",
                "Assets/_Project/Scenes/03_Exploration.unity",
                "Assets/_Project/Scenes/04_Arena.unity",
                "Assets/_Project/Scenes/05_Survival.unity"
            };
            for (int i = 0; i < gameplayScenes.Length; i++)
            {
                string yaml = File.ReadAllText(gameplayScenes[i]);
                Assert.IsTrue(yaml.Contains("m_AssetsPPU: 24"), gameplayScenes[i]);
                Assert.IsTrue(yaml.Contains("m_RefResolutionX: 320"), gameplayScenes[i]);
                Assert.IsTrue(yaml.Contains("m_RefResolutionY: 180"), gameplayScenes[i]);
                Assert.IsTrue(yaml.Contains("m_PixelSnapping: 1"), gameplayScenes[i]);
            }
        }

        [Test]
        public void AudioManager_BiomeTracks_AndSurfaceFootsteps()
        {
            Assert.AreEqual(MusicTrack.ArenaBoss, AudioManager.ResolveTrackForBiome(BiomeIdentityType.Grasslands, isBossEncounter: true, isNight: false));
            Assert.AreEqual(MusicTrack.SurvivalNight, AudioManager.ResolveTrackForBiome(BiomeIdentityType.Grasslands, isBossEncounter: false, isNight: true));
            Assert.AreEqual(MusicTrack.Exploration, AudioManager.ResolveTrackForBiome(BiomeIdentityType.SnowValley, isBossEncounter: false, isNight: false));

            var audioGo = Track(new GameObject("AudioPhase5Test", typeof(AudioManager)));
            var audio = audioGo.GetComponent<AudioManager>();
            audio.InitializeForTests(0.5f, 0.5f);
            foreach (FootstepSurfaceType surf in Enum.GetValues(typeof(FootstepSurfaceType)))
            {
                Assert.DoesNotThrow(() => audio.PlayFootstep(surf));
            }
        }
    }
}
