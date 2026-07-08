namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain immutable options supplied when scheduling framework timer work.
/// </summary>
public sealed record TimerScheduleOptions
{
    /// <summary>Default owner token used when no explicit owner is supplied.</summary>
    public const string DefaultOwnerId = "core.timer";

    /// <summary>Default maximum repeating dispatches allowed for one timer in one scheduler tick.</summary>
    public const int DefaultMaxCatchUpDispatchesPerTick = 1;

    /// <summary>Creates timer schedule options.</summary>
    public TimerScheduleOptions(
        string? ownerId = null,
        FrameworkClock clock = FrameworkClock.GameplayScaled,
        TimerPausePolicy? pausePolicy = null,
        string? label = null,
        int priority = 0,
        int maxCatchUpDispatchesPerTick = DefaultMaxCatchUpDispatchesPerTick)
    {
        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "Framework clock must be defined.");
        }

        if (pausePolicy.HasValue && !Enum.IsDefined(pausePolicy.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(pausePolicy), "Timer pause policy must be defined.");
        }

        if (maxCatchUpDispatchesPerTick <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCatchUpDispatchesPerTick), "Timer catch-up dispatch limit must be positive.");
        }

        OwnerId = NormalizeOwnerOrThrow(ownerId ?? DefaultOwnerId);
        Clock = clock;
        PausePolicy = pausePolicy ?? DefaultPausePolicyFor(clock);
        Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
        Priority = priority;
        MaxCatchUpDispatchesPerTick = maxCatchUpDispatchesPerTick;
    }

    /// <summary>Gets the normalized owner token.</summary>
    public string OwnerId { get; }

    /// <summary>Gets the clock domain used by this timer.</summary>
    public FrameworkClock Clock { get; }

    /// <summary>Gets the pause policy used by this timer.</summary>
    public TimerPausePolicy PausePolicy { get; }

    /// <summary>Gets an optional diagnostic label.</summary>
    public string? Label { get; }

    /// <summary>Gets the dispatch priority; lower values dispatch first when timers share a due time.</summary>
    public int Priority { get; }

    /// <summary>Gets the maximum catch-up callbacks this timer may dispatch in one scheduler tick.</summary>
    public int MaxCatchUpDispatchesPerTick { get; }

    /// <summary>Attempts to normalize an owner token.</summary>
    public static bool TryNormalizeOwner(string? ownerId, out string normalizedOwnerId)
    {
        normalizedOwnerId = string.Empty;
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return false;
        }

        var trimmed = ownerId.Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith(".", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            !string.Equals(trimmed, trimmed.ToLowerInvariant(), StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in trimmed)
        {
            if (!IsAllowedOwnerCharacter(character))
            {
                return false;
            }
        }

        normalizedOwnerId = trimmed;
        return true;
    }

    internal static string NormalizeOwnerOrThrow(string ownerId)
    {
        if (TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            return normalizedOwnerId;
        }

        throw new ArgumentException(
            "Timer owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(ownerId));
    }

    private static bool IsAllowedOwnerCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }

    private static TimerPausePolicy DefaultPausePolicyFor(FrameworkClock clock)
    {
        return clock == FrameworkClock.RealtimeUnscaled
            ? TimerPausePolicy.RunDuringGameplayPause
            : TimerPausePolicy.PauseWithGameplay;
    }
}
