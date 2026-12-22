using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Formats prompts, mode labels, and difficulty tiers in consistent Spanish,
    /// stripping keyboard-only hints on touch/Android devices.
    /// </summary>
    public static class UIPlatformHints
    {
        private static bool? _touchOverrideForTests;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _touchOverrideForTests = null;
        }

        public static bool IsTouchDevice =>
            _touchOverrideForTests ?? (Application.isMobilePlatform || Input.touchSupported);

        public static void SetTouchOverrideForTests(bool? isTouch)
        {
            _touchOverrideForTests = isTouch;
        }

        public static string FormatInteractPrompt(string rawPrompt)
        {
            if (string.IsNullOrEmpty(rawPrompt)) return string.Empty;
            if (!IsTouchDevice) return rawPrompt;

            string s = rawPrompt
                .Replace("[E] ", string.Empty)
                .Replace("[E]", string.Empty)
                .Replace("[F] ", string.Empty)
                .Replace("[F]", string.Empty)
                .Replace("[ESC] ", string.Empty)
                .Replace("[ESC]", string.Empty)
                .Replace("[Tab] ", string.Empty)
                .Replace("[Tab]", string.Empty)
                .Replace("[I] ", string.Empty)
                .Replace("[I]", string.Empty)
                .Replace("pulsar  ", "tocar ")
                .Replace("pulsar ", "tocar ")
                .Replace("pulsa  ", "toca ")
                .Replace("pulsa ", "toca ")
                .Replace("Pulsa  ", "Toca ")
                .Replace("Pulsa ", "Toca ");

            return s.Trim();
        }

        public static string FormatModeNameEs(GameModeType mode)
        {
            return mode switch
            {
                GameModeType.Exploration => "Exploración",
                GameModeType.Arena => "Arena",
                GameModeType.Survival => "Supervivencia",
                _ => "Aventura"
            };
        }

        public static string FormatArchetypeNameEs(string archetype)
        {
            return string.Equals(archetype, "Mystic", System.StringComparison.OrdinalIgnoreCase)
                ? "Místico"
                : "Vanguardia";
        }

        internal static int DifficultyRank(int recommendedLevel, GameModeType mode)
        {
            int score = recommendedLevel + (mode == GameModeType.Arena ? 3 : mode == GameModeType.Survival ? 2 : 0);
            return score <= 4 ? 1 : score <= 9 ? 2 : score <= 15 ? 3 : score <= 20 ? 4 : 5;
        }

        public static string FormatDifficulty(int recommendedLevel, GameModeType mode) =>
            DifficultyRank(recommendedLevel, mode) switch
            {
                1 => "Fácil",
                2 => "Normal",
                3 => "Difícil",
                4 => "Muy difícil",
                _ => "Extremo"
            };
    }
}
