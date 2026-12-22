using PixelFrontier.Combat;
using UnityEngine;

namespace PixelFrontier.World
{
    public readonly struct BiomePaletteProfile
    {
        public Color AmbientDayColor { get; }
        public float AmbientDayIntensity { get; }
        public Color AmbientNightColor { get; }
        public float AmbientNightIntensity { get; }
        public Color SkyTint { get; }
        public Color MountainTint { get; }
        public Color AccentLightColor { get; }
        public BiomeAmbienceKind AmbienceKind { get; }
        public FootstepSurfaceType SurfaceType { get; }

        public BiomePaletteProfile(
            Color ambientDayColor,
            float ambientDayIntensity,
            Color ambientNightColor,
            float ambientNightIntensity,
            Color skyTint,
            Color mountainTint,
            Color accentLightColor,
            BiomeAmbienceKind ambienceKind,
            FootstepSurfaceType surfaceType)
        {
            AmbientDayColor = ambientDayColor;
            AmbientDayIntensity = ambientDayIntensity;
            AmbientNightColor = ambientNightColor;
            AmbientNightIntensity = Mathf.Max(0.42f, ambientNightIntensity);
            SkyTint = skyTint;
            MountainTint = mountainTint;
            AccentLightColor = accentLightColor;
            AmbienceKind = ambienceKind;
            SurfaceType = surfaceType;
        }
    }

    /// <summary>
    /// Phase 5 cohesive Pixel Art direction palettes, canonical PPU/resolution standards,
    /// and night visibility floor (>= 0.42f) across all 6 biomes and TownHub.
    /// </summary>
    public static class ArtDirectionPalette
    {
        public const int CanonicalGameplayPPU = 24;
        public const int CanonicalRefWidth = 320;
        public const int CanonicalRefHeight = 180;
        public const float MinNightVisibilityIntensity = 0.42f;

        public static BiomePaletteProfile GetTownPalette()
        {
            return new BiomePaletteProfile(
                new Color(1.00f, 0.96f, 0.88f, 1f), 1.00f,
                new Color(0.56f, 0.64f, 0.86f, 1f), 0.54f,
                new Color(0.55f, 0.78f, 0.98f, 1f),
                new Color(0.38f, 0.52f, 0.64f, 1f),
                new Color(1.00f, 0.76f, 0.36f, 1f),
                BiomeAmbienceKind.GrasslandsFireflies,
                FootstepSurfaceType.Wood);
        }

        public static BiomePaletteProfile GetPalette(BiomeIdentityType biome)
        {
            return biome switch
            {
                BiomeIdentityType.Darklands => new BiomePaletteProfile(
                    new Color(0.76f, 0.72f, 0.88f, 1f), 0.82f,
                    new Color(0.44f, 0.42f, 0.68f, 1f), 0.44f,
                    new Color(0.24f, 0.22f, 0.36f, 1f),
                    new Color(0.18f, 0.16f, 0.28f, 1f),
                    new Color(0.66f, 0.44f, 1.00f, 1f),
                    BiomeAmbienceKind.DarklandsWisps,
                    FootstepSurfaceType.Stone),

                BiomeIdentityType.MushroomValley => new BiomePaletteProfile(
                    new Color(0.88f, 0.96f, 0.92f, 1f), 0.94f,
                    new Color(0.48f, 0.68f, 0.78f, 1f), 0.48f,
                    new Color(0.36f, 0.62f, 0.64f, 1f),
                    new Color(0.28f, 0.44f, 0.52f, 1f),
                    new Color(0.40f, 0.96f, 0.64f, 1f),
                    BiomeAmbienceKind.MushroomSpores,
                    FootstepSurfaceType.Grass),

                BiomeIdentityType.SnowValley => new BiomePaletteProfile(
                    new Color(0.92f, 0.96f, 1.00f, 1f), 1.02f,
                    new Color(0.56f, 0.68f, 0.90f, 1f), 0.52f,
                    new Color(0.68f, 0.86f, 0.98f, 1f),
                    new Color(0.48f, 0.62f, 0.78f, 1f),
                    new Color(0.52f, 0.88f, 1.00f, 1f),
                    BiomeAmbienceKind.SnowFlakes,
                    FootstepSurfaceType.Snow),

                BiomeIdentityType.AncientRuins => new BiomePaletteProfile(
                    new Color(0.96f, 0.90f, 0.78f, 1f), 0.92f,
                    new Color(0.54f, 0.56f, 0.72f, 1f), 0.46f,
                    new Color(0.58f, 0.54f, 0.46f, 1f),
                    new Color(0.38f, 0.36f, 0.32f, 1f),
                    new Color(1.00f, 0.80f, 0.34f, 1f),
                    BiomeAmbienceKind.RuinsDust,
                    FootstepSurfaceType.Stone),

                BiomeIdentityType.InfernoDepths => new BiomePaletteProfile(
                    new Color(1.00f, 0.78f, 0.64f, 1f), 0.90f,
                    new Color(0.74f, 0.44f, 0.42f, 1f), 0.50f,
                    new Color(0.42f, 0.16f, 0.12f, 1f),
                    new Color(0.28f, 0.12f, 0.10f, 1f),
                    new Color(1.00f, 0.42f, 0.14f, 1f),
                    BiomeAmbienceKind.InfernoAshes,
                    FootstepSurfaceType.Ash),

                _ => new BiomePaletteProfile(
                    new Color(1.00f, 0.98f, 0.92f, 1f), 1.00f,
                    new Color(0.54f, 0.64f, 0.86f, 1f), 0.50f,
                    new Color(0.52f, 0.80f, 0.98f, 1f),
                    new Color(0.36f, 0.54f, 0.66f, 1f),
                    new Color(0.98f, 0.86f, 0.42f, 1f),
                    BiomeAmbienceKind.GrasslandsFireflies,
                    FootstepSurfaceType.Grass)
            };
        }
    }
}
