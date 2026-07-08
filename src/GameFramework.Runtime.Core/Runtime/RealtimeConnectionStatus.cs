namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status taxonomy for realtime connection lifecycle operations.
/// </summary>
public enum RealtimeConnectionStatus
{
    /// <summary>A concrete adapter established the connection.</summary>
    Connected,

    /// <summary>A concrete adapter accepted the outbound message.</summary>
    MessageSent,

    /// <summary>A concrete adapter closed an active connection.</summary>
    Disconnected,

    /// <summary>The operation was not attempted because the realtime profile id is invalid.</summary>
    InvalidProfileId,

    /// <summary>The operation was not attempted because the endpoint id is invalid.</summary>
    InvalidEndpointId,

    /// <summary>The operation was not attempted because the transport kind is invalid.</summary>
    InvalidTransportKind,

    /// <summary>The operation was not attempted because the message envelope is invalid.</summary>
    InvalidMessage,

    /// <summary>The operation was cancelled before a concrete adapter could run.</summary>
    Cancelled,

    /// <summary>The operation timed out.</summary>
    TimedOut,

    /// <summary>No concrete adapter is registered and the offline fallback handled the operation.</summary>
    OfflineUnavailable,

    /// <summary>The caller attempted to send before the profile was connected.</summary>
    SendBeforeConnect,

    /// <summary>The caller attempted to disconnect a profile that is not connected.</summary>
    DisconnectWhenOffline,

    /// <summary>The operation was blocked by a deterministic policy before transport execution.</summary>
    PolicyBlocked,

    /// <summary>A concrete adapter reported a connection failure.</summary>
    ConnectionFailed,

    /// <summary>A concrete adapter reported a send failure.</summary>
    SendFailed
}
