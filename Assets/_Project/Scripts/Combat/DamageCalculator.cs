using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Implements both classic deterministic combat formulas (GDD 4.2) and
    /// v0.7.0 Pixel Survival Game 2 Defense Mitigation (35%-100% variable DEF absorption,
    /// Defense Boost milestones at 100 DEF and 150 DEF, and damage tending to 1 when DEF > ATK).
    /// </summary>
    public static class DamageCalculator
    {
        public const float DefenseFactor = 0.75f;
        public const float VariancePercent = 0.08f;
        public const float BaseCritChance = 0.05f;
        public const float CritMultiplier = 1.5f;
        public const float KnockbackVerticalVelocity = 1.5f;

        // PSG2 Defense Formula Constants (v0.7.0)
        public const float Psg2BaseMinDefFactor = 0.35f;
        public const float Psg2MaxDefFactor = 1.00f;
        public const int Psg2Boost1Threshold = 100;
        public const int Psg2Boost2Threshold = 150;

        public readonly struct CalculationResult
        {
            public int Damage { get; }
            public bool IsCritical { get; }

            public CalculationResult(int damage, bool isCritical)
            {
                Damage = damage;
                IsCritical = isCritical;
            }
        }

        public static CalculationResult Calculate(
            int attackerAtk,
            int defenderDef,
            float skillMultiplier = 1f,
            float critChance = BaseCritChance,
            float critMultiplier = CritMultiplier)
        {
            float varianceNormalized = Random.Range(-1f, 1f);
            float critRoll = Random.value;
            return CalculateDeterministic(attackerAtk, defenderDef, skillMultiplier, varianceNormalized, critRoll, critChance, critMultiplier);
        }

        public static CalculationResult CalculateDeterministic(
            int attackerAtk,
            int defenderDef,
            float skillMultiplier,
            float varianceNormalized,
            float critRoll,
            float critChance = BaseCritChance,
            float critMultiplier = CritMultiplier)
        {
            float clampedAtk = Mathf.Max(0, attackerAtk);
            float clampedDef = Mathf.Max(0, defenderDef);
            float clampedSkill = Mathf.Max(0f, skillMultiplier);

            float baseDamage = (clampedAtk * clampedSkill) - (clampedDef * DefenseFactor);
            float varianceFactor = 1f + (Mathf.Clamp(varianceNormalized, -1f, 1f) * VariancePercent);
            bool isCritical = critChance > 0f && (critChance >= 1f || critRoll < critChance);

            float effective = baseDamage > 0f
                ? baseDamage * varianceFactor * (isCritical ? critMultiplier : 1f)
                : 0f;

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(effective));
            return new CalculationResult(finalDamage, isCritical);
        }

        /// <summary>
        /// Pixel Survival Game 2 style incoming-damage formula:
        /// - Defense mitigates between 35% and 100% of DEF (randomized per hit).
        /// - Defense Boost milestones:
        ///     * DEF >= 100: minimum mitigation floor jumps to 50% + 10 flat boost.
        ///     * DEF >= 150: minimum mitigation floor jumps to 68% + 20 flat boost.
        /// - Whenever DEF > effective attacker ATK, incoming damage clamps to 1.
        /// </summary>
        public static CalculationResult CalculatePsg2(
            int attackerAtk,
            int defenderDef,
            float skillMultiplier = 1f,
            float critChance = BaseCritChance)
        {
            float defRoll0To1 = Random.value;
            float critRoll = Random.value;
            return CalculatePsg2Deterministic(attackerAtk, defenderDef, skillMultiplier, defRoll0To1, critRoll, critChance);
        }

        public static CalculationResult CalculatePsg2Deterministic(
            int attackerAtk,
            int defenderDef,
            float skillMultiplier,
            float defRoll0To1,
            float critRoll,
            float critChance = BaseCritChance)
        {
            float effectiveAtk = Mathf.Max(0, attackerAtk) * Mathf.Max(0f, skillMultiplier);
            int clampedDef = Mathf.Max(0, defenderDef);
            bool isCritical = critChance > 0f && critRoll < critChance;

            // PSG2 signature rule: if your DEF exceeds enemy ATK, incoming damage collapses to 1!
            if (clampedDef > effectiveAtk)
            {
                return new CalculationResult(1, false);
            }

            float minFactor = Psg2BaseMinDefFactor;
            float flatBoost = 0f;
            if (clampedDef >= Psg2Boost2Threshold)
            {
                minFactor = 0.68f;
                flatBoost = 20f;
            }
            else if (clampedDef >= Psg2Boost1Threshold)
            {
                minFactor = 0.50f;
                flatBoost = 10f;
            }

            float roll = Mathf.Clamp01(defRoll0To1);
            float effectiveDefFactor = Mathf.Lerp(minFactor, Psg2MaxDefFactor, roll);
            float absorbed = (clampedDef * effectiveDefFactor) + flatBoost;

            float netDamage = Mathf.Max(0f, effectiveAtk - absorbed);
            if (isCritical && netDamage > 0f)
            {
                netDamage *= CritMultiplier;
            }

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(netDamage));
            return new CalculationResult(finalDamage, isCritical);
        }

        public static int GetDefenseBoostTier(int defenderDef)
        {
            if (defenderDef >= Psg2Boost2Threshold) return 2;
            if (defenderDef >= Psg2Boost1Threshold) return 1;
            return 0;
        }

        public static int ApplyElementalDamage(
            int baseDamage,
            ElementType attackElement,
            ElementType defenderElement,
            float reactionMultiplier = 1f)
        {
            float eff = ElementalSystem.GetEffectivenessMultiplier(attackElement, defenderElement);
            return Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(1, baseDamage) * eff * Mathf.Max(1f, reactionMultiplier)));
        }

        public static Vector2 CalculateKnockback(float horizontalDirection, float knockbackForce, float targetKnockbackResist)
        {
            float dir = Mathf.Abs(horizontalDirection) > 0.001f ? Mathf.Sign(horizontalDirection) : 1f;
            float force = Mathf.Max(0f, knockbackForce);
            float resist = Mathf.Clamp01(targetKnockbackResist);
            return new Vector2(dir * force * (1f - resist), KnockbackVerticalVelocity);
        }
    }
}
