namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Backend-neutral realtime transport categories supported by the Core contract boundary.
/// </summary>
public enum RealtimeTransportKind
{
    /// <summary>A replaceable WebSocket-style adapter category.</summary>
    WebSocket,

    /// <summary>A replaceable TCP-style adapter category.</summary>
    Tcp,

    /// <summary>A replaceable local loopback or deterministic test adapter category.</summary>
    LocalTest
}
