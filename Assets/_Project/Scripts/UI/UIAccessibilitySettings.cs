using System;
using System.Runtime.CompilerServices;
using TMPro;
using PixelFrontier.World;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Centralized Phase 6 mobile accessibility & comfort preferences persisted in PlayerPrefs.
    /// Applies live to CanvasScalers, TouchControls, CameraFollow2D shake, and UIStyleToolkit.
    /// </summary>
    public static class UIAccessibilitySettings
    {
        public const string UiScalePrefKey = "PF_UiScale";
        public const string TextScalePrefKey = "PF_TextScale";
        public const string HapticsEnabledPrefKey = "PF_HapticsEnabled";
        public const string ScreenShakeEnabledPrefKey = "PF_ScreenShakeEnabled";
        public const string ColorblindSymbolsPrefKey = "PF_ColorblindSymbols";
        public const string MinimapVisiblePrefKey = "PF_MinimapVisible";

        public const float MinUiScale = 0.80f;
        public const float MaxUiScale = 1.25f;
        public const float MinTextScale = 0.85f;
        public const float MaxTextScale = 1.35f;
        public const float MinControlsScale = 0.70f;
        public const float MaxControlsScale = 1.45f;
        public const float MinControlsOpacity = 0.25f;
        public const float MaxControlsOpacity = 1.00f;

        public static event Action OnSettingsChanged;

        // Weak keys let scene objects and dynamically rebuilt labels be collected.
        private sealed class Resolution
        {
            public Vector2 Original;
        }

        private sealed class TextMetrics
        {
            public float Size;
            public float Minimum;
            public float Maximum;
            public float AppliedSize;
            public float AppliedMin;
            public float AppliedMax;
        }

        private static readonly ConditionalWeakTable<CanvasScaler, Resolution> Resolutions = new();
        private static readonly ConditionalWeakTable<TMP_Text, TextMetrics> Metrics = new();

        internal static void RestoreTextMetrics(TMP_Text text)
        {
            if (!Metrics.TryGetValue(text, out var m)) return;
            if (!text.enableAutoSizing && Mathf.Approximately(text.fontSize, m.AppliedSize))
                text.fontSize = m.Size;
            if (Mathf.Approximately(text.fontSizeMin, m.AppliedMin)) text.fontSizeMin = m.Minimum;
            if (Mathf.Approximately(text.fontSizeMax, m.AppliedMax)) text.fontSizeMax = m.Maximum;
        }

        internal static void ApplyTextScale(TMP_Text text, float scale)
        {
            if (text == null) return;
            var m = Metrics.GetOrCreateValue(text);
            // Rebase if a controller has deliberately restyled this label.
            if (text.enableAutoSizing)
            {
                if (!Mathf.Approximately(text.fontSizeMin, m.AppliedMin)) m.Minimum = text.fontSizeMin;
                if (!Mathf.Approximately(text.fontSizeMax, m.AppliedMax)) m.Maximum = text.fontSizeMax;
                text.fontSizeMax = m.AppliedMax = m.Maximum * scale;
                // Keep room to shrink long translations within fixed-size controls.
                text.fontSizeMin = m.AppliedMin = m.Minimum * Mathf.Min(1f, scale);
            }
            else
            {
                if (!Mathf.Approximately(text.fontSize, m.AppliedSize)) m.Size = text.fontSize;
                text.fontSize = m.AppliedSize = m.Size * scale;
            }
        }

        public static void CycleControlsOffset()
        {
            ControlsOffsetY = ControlsOffsetY >= 120f ? -60f : ControlsOffsetY + 30f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnSettingsChanged = null;
        }

        public static float UiScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(UiScalePrefKey, 1.0f), MinUiScale, MaxUiScale);
            set
            {
                PlayerPrefs.SetFloat(UiScalePrefKey, Mathf.Clamp(value, MinUiScale, MaxUiScale));
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static float TextScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(TextScalePrefKey, 1.0f), MinTextScale, MaxTextScale);
            set
            {
                PlayerPrefs.SetFloat(TextScalePrefKey, Mathf.Clamp(value, MinTextScale, MaxTextScale));
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static float ControlsScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(TouchControls.TouchScalePrefKey, 1.0f), MinControlsScale, MaxControlsScale);
            set
            {
                PlayerPrefs.SetFloat(TouchControls.TouchScalePrefKey, Mathf.Clamp(value, MinControlsScale, MaxControlsScale));
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static float ControlsOpacity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(TouchControls.TouchOpacityPrefKey, 0.90f), MinControlsOpacity, MaxControlsOpacity);
            set
            {
                PlayerPrefs.SetFloat(TouchControls.TouchOpacityPrefKey, Mathf.Clamp(value, MinControlsOpacity, MaxControlsOpacity));
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static bool LeftHandedMode
        {
            get => PlayerPrefs.GetInt(TouchControls.TouchLeftHandedPrefKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(TouchControls.TouchLeftHandedPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static float ControlsOffsetY
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(TouchControls.TouchOffsetYPrefKey, 0f), -60f, 120f);
            set
            {
                PlayerPrefs.SetFloat(TouchControls.TouchOffsetYPrefKey, Mathf.Clamp(value, -60f, 120f));
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static bool HapticsEnabled
        {
            get => PlayerPrefs.GetInt(HapticsEnabledPrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(HapticsEnabledPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static bool ScreenShakeEnabled
        {
            get => PlayerPrefs.GetInt(ScreenShakeEnabledPrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(ScreenShakeEnabledPrefKey, value ? 1 : 0);
                CameraFollow2D.SetShakeIntensityMultiplier(value ? 1f : 0f);
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static bool ColorblindSymbolsEnabled
        {
            get => PlayerPrefs.GetInt(ColorblindSymbolsPrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(ColorblindSymbolsPrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static bool MinimapVisible
        {
            get => PlayerPrefs.GetInt(MinimapVisiblePrefKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(MinimapVisiblePrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
                NotifyChanged();
            }
        }

        public static void TriggerHaptic()
        {
            if (!HapticsEnabled) return;
#if UNITY_ANDROID || UNITY_IOS
            if (Application.isPlaying)
            {
                Handheld.Vibrate();
            }
#endif
        }

        public static void ApplyAllToScene()
        {
            CameraFollow2D.SetShakeIntensityMultiplier(ScreenShakeEnabled ? 1f : 0f);

            var controls = UnityEngine.Object.FindObjectsByType<TouchControls>();
            for (int i = 0; i < controls.Length; i++)
            {
                if (controls[i] != null) controls[i].ApplyLayoutPreferences();
            }

            var minimaps = UnityEngine.Object.FindObjectsByType<MinimapHUD>();
            for (int i = 0; i < minimaps.Length; i++)
            {
                if (minimaps[i] != null) minimaps[i].SetVisible(MinimapVisible);
            }

            var scalers = UnityEngine.Object.FindObjectsByType<CanvasScaler>();
            float scale = UiScale;
            for (int i = 0; i < scalers.Length; i++)
            {
                var scaler = scalers[i];
                if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    var baseline = Resolutions.GetValue(scaler, key => new Resolution { Original = key.referenceResolution });
                    scaler.referenceResolution = baseline.Original / scale;
                }
            }

            float textScale = TextScale;
            foreach (var text in UnityEngine.Object.FindObjectsByType<TMP_Text>())
                ApplyTextScale(text, textScale);
        }

        public static void ResetToDefaults()
        {
            PlayerPrefs.SetFloat(UiScalePrefKey, 1.0f);
            PlayerPrefs.SetFloat(TextScalePrefKey, 1.0f);
            PlayerPrefs.SetFloat(TouchControls.TouchScalePrefKey, 1.0f);
            PlayerPrefs.SetFloat(TouchControls.TouchOpacityPrefKey, 0.90f);
            PlayerPrefs.SetInt(TouchControls.TouchLeftHandedPrefKey, 0);
            PlayerPrefs.SetFloat(TouchControls.TouchOffsetYPrefKey, 0f);
            PlayerPrefs.SetInt(HapticsEnabledPrefKey, 1);
            PlayerPrefs.SetInt(ScreenShakeEnabledPrefKey, 1);
            PlayerPrefs.SetInt(ColorblindSymbolsPrefKey, 1);
            PlayerPrefs.SetInt(MinimapVisiblePrefKey, 1);
            PlayerPrefs.Save();
            NotifyChanged();
        }

        private static void NotifyChanged()
        {
            ApplyAllToScene();
            OnSettingsChanged?.Invoke();
        }
    }
}
