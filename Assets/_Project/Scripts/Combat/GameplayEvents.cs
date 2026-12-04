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

    public readonly struct InventoryChangedEvent : IGameEvent
    {
    }

    public readonly struct EquipmentChangedEvent : IGameEvent
    {
    }

    public readonly struct ActiveBookChangedEvent : IGameEvent
    {
        public string ActiveBookId { get; }

        public ActiveBookChangedEvent(string activeBookId)
        {
            ActiveBookId = activeBookId;
        }
    }

    public readonly struct CombinationResultEvent : IGameEvent
    {
        public bool Success { get; }
        public string ResultName { get; }
        public int Quantity { get; }
        public string Message { get; }

        public CombinationResultEvent(bool success, string resultName, int quantity, string message)
        {
            Success = success;
            ResultName = resultName;
            Quantity = quantity;
            Message = message;
        }
    }

    public readonly struct SmeltingUpdatedEvent : IGameEvent
    {
        public string CompletedItemName { get; }

        public SmeltingUpdatedEvent(string completedItemName = null)
        {
            CompletedItemName = completedItemName;
        }
    }

    public readonly struct InteractPromptChangedEvent : IGameEvent
    {
        public bool IsVisible { get; }
        public string PromptText { get; }

        public InteractPromptChangedEvent(bool isVisible, string promptText)
        {
            IsVisible = isVisible;
            PromptText = promptText;
        }
    }

    public readonly struct ArenaTimerChangedEvent : IGameEvent
    {
        public float RemainingSeconds { get; }
        public bool BossSpawned { get; }
        public bool Victory { get; }

        public ArenaTimerChangedEvent(float remainingSeconds, bool bossSpawned, bool victory)
        {
            RemainingSeconds = remainingSeconds;
            BossSpawned = bossSpawned;
            Victory = victory;
        }
    }

    public readonly struct BossHealthChangedEvent : IGameEvent
    {
        public bool IsActive { get; }
        public string BossName { get; }
        public int CurrentHP { get; }
        public int MaxHP { get; }

        public BossHealthChangedEvent(bool isActive, string bossName, int currentHp, int maxHp)
        {
            IsActive = isActive;
            BossName = bossName;
            CurrentHP = currentHp;
            MaxHP = maxHp;
        }
    }

    public readonly struct DayNightChangedEvent : IGameEvent
    {
        public int DayNumber { get; }
        public bool IsNight { get; }
        public float RemainingSeconds { get; }
        public int SurvivalTokens { get; }

        public DayNightChangedEvent(int dayNumber, bool isNight, float remainingSeconds, int survivalTokens)
        {
            DayNumber = dayNumber;
            IsNight = isNight;
            RemainingSeconds = remainingSeconds;
            SurvivalTokens = survivalTokens;
        }
    }
}
