namespace PixelFrontier.Core
{
    /// <summary>
    /// Marker interface for strongly-typed events published through <see cref="EventBus"/>.
    /// </summary>
    public interface IGameEvent
    {
    }

    /// <summary>
    /// High-level game states matching the scene flow in the GDD.
    /// </summary>
    public enum GameState
    {
        Boot,
        MainMenu,
        TownHub,
        Exploring,
        Arena,
        Survival,
        Paused
    }

    /// <summary>
    /// Published whenever <see cref="GameManager"/> transitions between <see cref="GameState"/> values.
    /// </summary>
    public readonly struct GameStateChangedEvent : IGameEvent
    {
        public GameState PreviousState { get; }
        public GameState CurrentState { get; }

        public GameStateChangedEvent(GameState previousState, GameState currentState)
        {
            PreviousState = previousState;
            CurrentState = currentState;
        }
    }

    /// <summary>
    /// Published after <see cref="GameManager.SaveGame"/> finishes.
    /// </summary>
    public readonly struct SaveCompletedEvent : IGameEvent
    {
        public bool Success { get; }
        public string SlotName { get; }
        public long TimestampUtcUnixMs { get; }
        public string Message { get; }

        public SaveCompletedEvent(bool success, string slotName, long timestampUtcUnixMs, string message)
        {
            Success = success;
            SlotName = slotName;
            TimestampUtcUnixMs = timestampUtcUnixMs;
            Message = message;
        }
    }

    /// <summary>
    /// Published after <see cref="GameManager.LoadGame"/> finishes.
    /// </summary>
    public readonly struct SaveLoadedEvent : IGameEvent
    {
        public bool Success { get; }
        public bool LoadedFromBackup { get; }
        public bool CreatedNew { get; }
        public string SlotName { get; }
        public string Message { get; }

        public SaveLoadedEvent(bool success, bool loadedFromBackup, bool createdNew, string slotName, string message)
        {
            Success = success;
            LoadedFromBackup = loadedFromBackup;
            CreatedNew = createdNew;
            SlotName = slotName;
            Message = message;
        }
    }
}
