using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum DamageTargetType
    {
        Player,
        Enemy,
        ResourceNode
    }

    public readonly struct DamageInfo
    {
        public int RawAttackerAtk { get; }
        public float SkillMultiplier { get; }
        public float HitDirection { get; }
        public float KnockbackForce { get; }
        public GameObject Attacker { get; }

        public DamageInfo(int rawAttackerAtk, float skillMultiplier, float hitDirection, float knockbackForce, GameObject attacker)
        {
            RawAttackerAtk = rawAttackerAtk;
            SkillMultiplier = skillMultiplier;
            HitDirection = hitDirection;
            KnockbackForce = knockbackForce;
            Attacker = attacker;
        }
    }

    public readonly struct DamageResult
    {
        public int FinalDamage { get; }
        public bool IsCritical { get; }
        public bool TargetKilled { get; }

        public DamageResult(int finalDamage, bool isCritical, bool targetKilled)
        {
            FinalDamage = finalDamage;
            IsCritical = isCritical;
            TargetKilled = targetKilled;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        int Defense { get; }
        float KnockbackResist { get; }
        DamageTargetType TargetType { get; }
        Vector3 HitPopupPosition { get; }
        DamageResult TakeDamage(in DamageInfo damageInfo);
    }
}
