using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum ElementType
    {
        Physical = 0,
        Fire = 1,
        Ice = 2,
        Poison = 3,
        Lightning = 4,
        Dark = 5
    }

    public enum ElementalReactionType
    {
        None = 0,
        ThermalShock = 1,
        ToxicCombustion = 2,
        Superconduct = 3
    }

    public static class ElementalSystem
    {
        public static float GetEffectivenessMultiplier(ElementType attackElement, ElementType defenderElement)
        {
            if (attackElement == ElementType.Physical || defenderElement == ElementType.Physical)
            {
                return 1.0f;
            }

            if (attackElement == defenderElement)
            {
                return 0.75f;
            }

            return (attackElement, defenderElement) switch
            {
                (ElementType.Fire, ElementType.Ice) => 1.35f,
                (ElementType.Ice, ElementType.Fire) => 1.35f,
                (ElementType.Lightning, ElementType.Poison) => 1.25f,
                (ElementType.Poison, ElementType.Lightning) => 1.15f,
                (ElementType.Dark, ElementType.Fire) => 1.15f,
                (ElementType.Fire, ElementType.Dark) => 1.15f,
                _ => 1.0f
            };
        }

        public static ElementalReactionType EvaluateReaction(
            ElementType incoming,
            bool targetBurning,
            bool targetFrozen,
            bool targetPoisoned,
            out float reactionMultiplier,
            out string spanishLabel)
        {
            if ((incoming == ElementType.Fire && targetFrozen) || (incoming == ElementType.Ice && targetBurning))
            {
                reactionMultiplier = 1.35f;
                spanishLabel = "¡Choque Térmico!";
                return ElementalReactionType.ThermalShock;
            }

            if ((incoming == ElementType.Fire && targetPoisoned) || (incoming == ElementType.Poison && targetBurning))
            {
                reactionMultiplier = 1.30f;
                spanishLabel = "¡Combustión Tóxica!";
                return ElementalReactionType.ToxicCombustion;
            }

            if (incoming == ElementType.Lightning && targetFrozen)
            {
                reactionMultiplier = 1.25f;
                spanishLabel = "¡Superconducción!";
                return ElementalReactionType.Superconduct;
            }

            reactionMultiplier = 1.0f;
            spanishLabel = string.Empty;
            return ElementalReactionType.None;
        }
    }
}
