using System;
using UnityEngine;

namespace PixelFrontier.Player
{
    public enum StatusEffectType
    {
        Poison = 0,
        Fatigue = 1,
        Cold = 2,
        Burn = 3
    }

    [Flags]
    public enum StatusEffectMask
    {
        None = 0,
        Poison = 1 << 0,
        Fatigue = 1 << 1,
        Cold = 1 << 2,
        Burn = 1 << 3,
        All = Poison | Fatigue | Cold | Burn
    }

    public static class StatusEffectMaskUtility
    {
        public static StatusEffectMask ToMask(StatusEffectType type)
        {
            return type switch
            {
                StatusEffectType.Poison => StatusEffectMask.Poison,
                StatusEffectType.Fatigue => StatusEffectMask.Fatigue,
                StatusEffectType.Cold => StatusEffectMask.Cold,
                StatusEffectType.Burn => StatusEffectMask.Burn,
                _ => StatusEffectMask.None
            };
        }

        public static bool Contains(StatusEffectMask mask, StatusEffectType type)
        {
            return (mask & ToMask(type)) != 0;
        }
    }
}
