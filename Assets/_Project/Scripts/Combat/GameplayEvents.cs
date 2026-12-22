using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public readonly struct PlayerVitalsChangedEvent : IGameEvent
    {
        public int CurrentHP { get; }
        public int MaxHP { get; }
        public int CurrentMP { get; }
        public int MaxMP { get; }

        public PlayerVitalsChangedEvent(int currentHp, int maxHp, int currentMp, int maxMp)
        {
            CurrentHP = currentHp;
            MaxHP = maxHp;
            CurrentMP = currentMp;
            MaxMP = maxMp;
        }
    }

    public readonly struct PlayerXpChangedEvent : IGameEvent
    {
        public int Level { get; }
        public int CurrentXp { get; }
        public int XpToNext { get; }
        public int SkillPoints { get; }

        public PlayerXpChangedEvent(int level, int currentXp, int xpToNext, int skillPoints)
        {
            Level = level;
            CurrentXp = currentXp;
            XpToNext = xpToNext;
            SkillPoints = skillPoints;
        }
    }

    public readonly struct PlayerLevelUpEvent : IGameEvent
    {
        public int NewLevel { get; }
        public int SkillPoints { get; }

        public PlayerLevelUpEvent(int newLevel, int skillPoints)
        {
            NewLevel = newLevel;
            SkillPoints = skillPoints;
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
        public string ResultItemId { get; }
        public string UsedBookId { get; }

        public CombinationResultEvent(
            bool success,
            string resultName,
            int quantity,
            string message,
            string resultItemId = null,
            string usedBookId = null)
        {
            Success = success;
            ResultName = resultName;
            Quantity = quantity;
            Message = message;
            ResultItemId = resultItemId;
            UsedBookId = usedBookId;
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
        public string WorldId { get; }
        public GameModeType? Mode { get; }

        public ArenaTimerChangedEvent(
            float remainingSeconds,
            bool bossSpawned,
            bool victory,
            string worldId = null,
            GameModeType? mode = null)
        {
            RemainingSeconds = remainingSeconds;
            BossSpawned = bossSpawned;
            Victory = victory;
            WorldId = worldId;
            Mode = mode;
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

    // --- Phase 4 Events ---

    public readonly struct StatusEffectSnapshot
    {
        public StatusEffectType Type { get; }
        public float RemainingSeconds { get; }

        public StatusEffectSnapshot(StatusEffectType type, float remainingSeconds)
        {
            Type = type;
            RemainingSeconds = remainingSeconds;
        }
    }

    public readonly struct StatusEffectsChangedEvent : IGameEvent
    {
        public IReadOnlyList<StatusEffectSnapshot> ActiveEffects { get; }

        public StatusEffectsChangedEvent(IReadOnlyList<StatusEffectSnapshot> activeEffects)
        {
            ActiveEffects = activeEffects;
        }
    }

    public readonly struct HatcheryUpdatedEvent : IGameEvent
    {
    }

    public readonly struct ActivePetChangedEvent : IGameEvent
    {
        public string PetId { get; }
        public string PetName { get; }
        public int Level { get; }
        public bool IsEvolved { get; }

        public ActivePetChangedEvent(string petId, string petName, int level, bool isEvolved)
        {
            PetId = petId;
            PetName = petName;
            Level = level;
            IsEvolved = isEvolved;
        }
    }

    public readonly struct ResourceHarvestedEvent : IGameEvent
    {
        public string NodeName { get; }
        public string DropItemId { get; }

        public ResourceHarvestedEvent(string nodeName, string dropItemId)
        {
            NodeName = nodeName;
            DropItemId = dropItemId;
        }
    }

    public readonly struct EnemyKilledEvent : IGameEvent
    {
        public string EnemyId { get; }
        public bool IsBoss { get; }
        public string WorldId { get; }
        public GameModeType? Mode { get; }

        public EnemyKilledEvent(string enemyId, bool isBoss = false, string worldId = null, GameModeType? mode = null)
        {
            EnemyId = enemyId;
            IsBoss = isBoss;
            WorldId = worldId;
            Mode = mode;
        }
    }

    public readonly struct TrapPlacedEvent : IGameEvent
    {
        public string TrapItemId { get; }
        public GameModeType? Mode { get; }

        public TrapPlacedEvent(string trapItemId, GameModeType? mode = null)
        {
            TrapItemId = trapItemId ?? string.Empty;
            Mode = mode;
        }
    }

    public readonly struct SurvivalNightCompletedEvent : IGameEvent
    {
        public int SurvivedDay { get; }

        public SurvivalNightCompletedEvent(int survivedDay)
        {
            SurvivedDay = survivedDay;
        }
    }

    public readonly struct QuestsUpdatedEvent : IGameEvent
    {
        public string NotificationMessage { get; }

        public QuestsUpdatedEvent(string notificationMessage = null)
        {
            NotificationMessage = notificationMessage;
        }
    }

    public readonly struct EconomyChangedEvent : IGameEvent
    {
        public int Gold { get; }
        public int SurvivalTokens { get; }
        public int Gems { get; }

        public EconomyChangedEvent(int gold, int survivalTokens, int gems)
        {
            Gold = gold;
            SurvivalTokens = survivalTokens;
            Gems = gems;
        }
    }

    public readonly struct UiModalOpenedEvent : IGameEvent
    {
    }

    public readonly struct FloatingWorldNoticeEvent : IGameEvent
    {
        public Vector3 WorldPosition { get; }
        public string Message { get; }
        public Color Color { get; }

        public FloatingWorldNoticeEvent(Vector3 worldPosition, string message, Color color)
        {
            WorldPosition = worldPosition;
            Message = message ?? string.Empty;
            Color = color;
        }
    }

    public readonly struct ItemSmeltedEvent : IGameEvent
    {
        public string ResultItemId { get; }
        public int Quantity { get; }

        public ItemSmeltedEvent(string resultItemId, int quantity)
        {
            ResultItemId = resultItemId ?? string.Empty;
            Quantity = quantity;
        }
    }

    public readonly struct SurvivalDuskWarningEvent : IGameEvent
    {
        public int DayNumber { get; }
        public float SecondsRemaining { get; }

        public SurvivalDuskWarningEvent(int dayNumber, float secondsRemaining)
        {
            DayNumber = dayNumber;
            SecondsRemaining = secondsRemaining;
        }
    }

    public readonly struct SurvivalNightEventStartedEvent : IGameEvent
    {
        public int DayNumber { get; }
        public int EventTypeInt { get; }
        public string Title { get; }
        public string Description { get; }

        public SurvivalNightEventStartedEvent(int dayNumber, int eventTypeInt, string title, string description)
        {
            DayNumber = dayNumber;
            EventTypeInt = eventTypeInt;
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
        }
    }

    public readonly struct SurvivalPerkChoicesReadyEvent : IGameEvent
    {
        public int SurvivedDay { get; }

        public SurvivalPerkChoicesReadyEvent(int survivedDay)
        {
            SurvivedDay = survivedDay;
        }
    }

    public readonly struct SurvivalRunEndedEvent : IGameEvent
    {
        public int NightsSurvived { get; }
        public bool IsNewRecord { get; }

        public SurvivalRunEndedEvent(int nightsSurvived, bool isNewRecord)
        {
            NightsSurvived = nightsSurvived;
            IsNewRecord = isNewRecord;
        }
    }
}
