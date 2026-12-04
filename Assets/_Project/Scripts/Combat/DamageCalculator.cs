using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Implements GDD 4.2 combat formulas:
    /// Damage = Max(1, Round((AttackerATK * SkillMultiplier) - (DefenderDEF * 0.75)))
    /// with +-8% random variance and 5% critical hit chance (1.5x multiplier).
    /// </summary>
    public static class DamageCalculator
    {
        public const float DefenseFactor = 0.75f;
        public const float VariancePercent = 0.08f;
        public const float BaseCritChance = 0.05f;
        public const float CritMultiplier = 1.5f;
        public const float KnockbackVerticalVelocity = 1.5f;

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
            float critChance = BaseCritChance)
        {
            float varianceNormalized = Random.Range(-1f, 1f);
            float critRoll = Random.value;
            return CalculateDeterministic(attackerAtk, defenderDef, skillMultiplier, varianceNormalized, critRoll, critChance);
        }

        public static CalculationResult CalculateDeterministic(
            int attackerAtk,
            int defenderDef,
            float skillMultiplier,
            float varianceNormalized,
            float critRoll,
            float critChance = BaseCritChance)
        {
            float clampedAtk = Mathf.Max(0, attackerAtk);
            float clampedDef = Mathf.Max(0, defenderDef);
            float clampedSkill = Mathf.Max(0f, skillMultiplier);

            float baseDamage = (clampedAtk * clampedSkill) - (clampedDef * DefenseFactor);
            float varianceFactor = 1f + (Mathf.Clamp(varianceNormalized, -1f, 1f) * VariancePercent);
            bool isCritical = critChance > 0f && critRoll < critChance;

            float effective = baseDamage > 0f
                ? baseDamage * varianceFactor * (isCritical ? CritMultiplier : 1f)
                : 0f;

            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(effective));
            return new CalculationResult(finalDamage, isCritical);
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
