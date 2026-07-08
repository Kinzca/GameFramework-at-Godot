namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain snapshot of framework timer pause and time-scale state.
/// </summary>
public sealed record FrameworkTimeState
{
    /// <summary>Creates a time state snapshot.</summary>
    public FrameworkTimeState(
        bool gameplayPaused,
        double gameplayTimeScale,
        IReadOnlyList<string>? pausedOwnerIds,
        TimerFallbackStatus fallbackStatus)
    {
        if (double.IsNaN(gameplayTimeScale) ||
            double.IsInfinity(gameplayTimeScale) ||
            gameplayTimeScale < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(gameplayTimeScale), "Gameplay time scale must be finite and non-negative.");
        }

        if (!Enum.IsDefined(fallbackStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackStatus), "Timer fallback status must be defined.");
        }

        GameplayPaused = gameplayPaused;
        GameplayTimeScale = gameplayTimeScale;
        PausedOwnerIds = CopyOwnerIds(pausedOwnerIds);
        FallbackStatus = fallbackStatus;
    }

    /// <summary>Gets whether framework gameplay time is paused.</summary>
    public bool GameplayPaused { get; }

    /// <summary>Gets the framework gameplay time-scale value.</summary>
    public double GameplayTimeScale { get; }

    /// <summary>Gets normalized owner ids that are currently paused.</summary>
    public IReadOnlyList<string> PausedOwnerIds { get; }

    /// <summary>Gets whether the active service is fallback or concrete.</summary>
    public TimerFallbackStatus FallbackStatus { get; }

    /// <summary>Creates the default fallback time state.</summary>
    public static FrameworkTimeState Fallback()
    {
        return new FrameworkTimeState(
            gameplayPaused: false,
            gameplayTimeScale: 1d,
            pausedOwnerIds: [],
            TimerFallbackStatus.FallbackActive);
    }

    private static IReadOnlyList<string> CopyOwnerIds(IReadOnlyList<string>? pausedOwnerIds)
    {
        if (pausedOwnerIds is null || pausedOwnerIds.Count == 0)
        {
            return Array.Empty<string>();
        }

        var copy = pausedOwnerIds
            .Select(TimerScheduleOptions.NormalizeOwnerOrThrow)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        return Array.AsReadOnly(copy);
    }
}
