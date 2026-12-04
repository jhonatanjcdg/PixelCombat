using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public readonly struct PlayerVitalsChangedEvent : IGameEvent
    {
        public int CurrentHP { get; }
        public int MaxHP { get; }
        public int CurrentMP { get; }
        public int MaxMP { get; }
        public float CurrentSP { get; }
        public float MaxSP { get; }

        public PlayerVitalsChangedEvent(int currentHp, int maxHp, int currentMp, int maxMp, float currentSp, float maxSp)
        {
            CurrentHP = currentHp;
            MaxHP = maxHp;
            CurrentMP = currentMp;
            MaxMP = maxMp;
            CurrentSP = currentSp;
            MaxSP = maxSp;
        }
    }

    public readonly struct PlayerDiedEvent : IGameEvent
    {
        public Vector3 DeathPosition { get; }

        public PlayerDiedEvent(Vector3 deathPosition)
        {
            DeathPosition = deathPosition;
        }
    }

    public readonly struct AutoAttackToggledEvent : IGameEvent
    {
        public bool IsEnabled { get; }

        public AutoAttackToggledEvent(bool isEnabled)
        {
            IsEnabled = isEnabled;
        }
    }

    public readonly struct DamageDealtEvent : IGameEvent
    {
        public Vector3 WorldPosition { get; }
        public int Amount { get; }
        public bool IsCritical { get; }
        public bool TargetIsPlayer { get; }

        public DamageDealtEvent(Vector3 worldPosition, int amount, bool isCritical, bool targetIsPlayer)
        {
            WorldPosition = worldPosition;
            Amount = amount;
            IsCritical = isCritical;
            TargetIsPlayer = targetIsPlayer;
        }
    }

    public readonly struct PickupCollectedEvent : IGameEvent
    {
        public string ItemId { get; }
        public string DisplayName { get; }
        public int Amount { get; }
        public int NewTotal { get; }

        public PickupCollectedEvent(string itemId, string displayName, int amount, int newTotal)
        {
            ItemId = itemId;
            DisplayName = displayName;
            Amount = amount;
            NewTotal = newTotal;
        }
    }
}
