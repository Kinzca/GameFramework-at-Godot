namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain reconnect policy metadata carried by realtime connection profiles.
/// </summary>
public sealed record RealtimeReconnectPolicy
{
    /// <summary>Gets a disabled reconnect policy.</summary>
    public static RealtimeReconnectPolicy Disabled { get; } = new(
        RealtimeReconnectPolicyKind.Disabled,
        maxAttempts: 0,
        initialDelay: TimeSpan.Zero);

    /// <summary>Creates reconnect policy metadata.</summary>
    public RealtimeReconnectPolicy(
        RealtimeReconnectPolicyKind kind,
        int maxAttempts,
        TimeSpan? initialDelay = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Realtime reconnect policy kind must be defined.");
        }

        if (maxAttempts < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts), "Reconnect max attempts cannot be negative.");
        }

        var delay = initialDelay ?? TimeSpan.Zero;
        if (delay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(initialDelay), "Reconnect delay cannot be negative.");
        }

        Kind = kind;
        MaxAttempts = kind == RealtimeReconnectPolicyKind.Disabled ? 0 : maxAttempts;
        InitialDelay = kind == RealtimeReconnectPolicyKind.Disabled ? TimeSpan.Zero : delay;
    }

    /// <summary>Gets the reconnect policy category.</summary>
    public RealtimeReconnectPolicyKind Kind { get; }

    /// <summary>Gets the maximum reconnect attempts a concrete adapter may schedule.</summary>
    public int MaxAttempts { get; }

    /// <summary>Gets the initial reconnect delay a concrete adapter may use.</summary>
    public TimeSpan InitialDelay { get; }
}
