namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status taxonomy for HTTP-style network request attempts.
/// </summary>
public enum NetworkRequestStatus
{
    /// <summary>The request completed through a concrete adapter.</summary>
    Succeeded,

    /// <summary>The request was not sent because the endpoint id is invalid.</summary>
    InvalidEndpointId,

    /// <summary>The request was not sent because the method is invalid.</summary>
    InvalidMethod,

    /// <summary>The request was not sent because the relative path is invalid or unsafe.</summary>
    InvalidRelativePath,

    /// <summary>The request was cancelled before a concrete adapter could run it.</summary>
    Cancelled,

    /// <summary>The request timed out.</summary>
    TimedOut,

    /// <summary>No concrete adapter is registered and the offline fallback handled the request.</summary>
    OfflineUnavailable,

    /// <summary>The adapter rejected the request before transport execution.</summary>
    PolicyBlocked,

    /// <summary>A concrete adapter reported a transport failure.</summary>
    TransportFailed
}
