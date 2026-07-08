namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Reconnect policy categories carried by realtime profiles without starting transport behavior.
/// </summary>
public enum RealtimeReconnectPolicyKind
{
    /// <summary>Automatic reconnect is disabled.</summary>
    Disabled,

    /// <summary>Reconnect is owned by project or adapter code and triggered manually.</summary>
    Manual,

    /// <summary>Reconnect may be scheduled with a fixed delay by a future concrete adapter.</summary>
    FixedDelay
}
