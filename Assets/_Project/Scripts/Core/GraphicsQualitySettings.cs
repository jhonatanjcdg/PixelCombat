using System;
using UnityEngine;

namespace PixelFrontier.Core
{
    public enum GraphicsQualityPreset
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Auto = 3
    }

    /// <summary>
    /// Android & Desktop Graphics Quality Profiles (Low, Medium, High, Auto) with
    /// 30/60 FPS selection, particle budgets, lighting/shadow toggles, and live runtime application (Phase 9).
    /// </summary>
    public static class GraphicsQualitySettings
    {
        public const string PresetPrefKey = "PF_GraphicsPreset";
        public const string TargetFpsPrefKey = "PF_TargetFps";
        public const string ShadowsEnabledPrefKey = "PF_ShadowsEnabled";
        public const string AmbientEffectsPrefKey = "PF_AmbientEffects";
        public const string LightingQualityPrefKey = "PF_LightingQuality";

        public static event Action OnQualityChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnQualityChanged = null;
        }

        public static GraphicsQualityPreset Preset
        {
            get => (GraphicsQualityPreset)Mathf.Clamp(PlayerPrefs.GetInt(PresetPrefKey, (int)GraphicsQualityPreset.Auto), 0, 3);
            set
            {
                PlayerPrefs.SetInt(PresetPrefKey, Mathf.Clamp((int)value, 0, 3));
                PlayerPrefs.Save();
                ApplyToRuntime();
            }
        }

        public static int TargetFps
        {
            get => PlayerPrefs.GetInt(TargetFpsPrefKey, 60) == 30 ? 30 : 60;
            set
            {
                int clamped = value <= 45 ? 30 : 60;
                PlayerPrefs.SetInt(TargetFpsPrefKey, clamped);
                PlayerPrefs.Save();
                ApplyToRuntime();
            }
        }

        public static bool ShadowsEnabled
        {
            get => PlayerPrefs.GetInt(ShadowsEnabledPrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(ShadowsEnabledPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplyToRuntime();
            }
        }

        public static bool AmbientEffectsEnabled
        {
            get => PlayerPrefs.GetInt(AmbientEffectsPrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(AmbientEffectsPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplyToRuntime();
            }
        }

        public static int LightingQuality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(LightingQualityPrefKey, 1), 0, 2);
            set
            {
                PlayerPrefs.SetInt(LightingQualityPrefKey, Mathf.Clamp(value, 0, 2));
                PlayerPrefs.Save();
                ApplyToRuntime();
            }
        }

        public static GraphicsQualityPreset ResolveEffectivePreset(GraphicsQualityPreset preset, int systemMemoryMb, int processorCount)
        {
            if (preset != GraphicsQualityPreset.Auto) return preset;
            if (systemMemoryMb < 3072 || processorCount <= 4) return GraphicsQualityPreset.Low;
            if (systemMemoryMb < 6144) return GraphicsQualityPreset.Medium;
            return GraphicsQualityPreset.High;
        }

        public static GraphicsQualityPreset GetEffectivePreset()
        {
            return ResolveEffectivePreset(Preset, SystemInfo.systemMemorySize, SystemInfo.processorCount);
        }

        public static int GetParticleBudget(GraphicsQualityPreset effective)
        {
            return effective switch
            {
                GraphicsQualityPreset.Low => 20,
                GraphicsQualityPreset.Medium => 48,
                GraphicsQualityPreset.High => 96,
                _ => 48
            };
        }

        public static float GetActivationRadiusMultiplier(GraphicsQualityPreset effective)
        {
            return effective switch
            {
                GraphicsQualityPreset.Low => 0.78f,
                GraphicsQualityPreset.Medium => 1.0f,
                GraphicsQualityPreset.High => 1.25f,
                _ => 1.0f
            };
        }

        public static void ApplyToRuntime()
        {
            Application.targetFrameRate = TargetFps;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = ShadowsEnabled ? ShadowQuality.All : ShadowQuality.Disable;
            OnQualityChanged?.Invoke();
        }

        public static void ResetToDefaults()
        {
            PlayerPrefs.SetInt(PresetPrefKey, (int)GraphicsQualityPreset.Auto);
            PlayerPrefs.SetInt(TargetFpsPrefKey, 60);
            PlayerPrefs.SetInt(ShadowsEnabledPrefKey, 1);
            PlayerPrefs.SetInt(AmbientEffectsPrefKey, 1);
            PlayerPrefs.SetInt(LightingQualityPrefKey, 1);
            PlayerPrefs.Save();
            ApplyToRuntime();
        }
    }
}
