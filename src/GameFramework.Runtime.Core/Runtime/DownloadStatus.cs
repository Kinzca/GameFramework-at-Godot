namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status taxonomy for staged download attempts.
/// </summary>
public enum DownloadStatus
{
    /// <summary>The candidate was staged by a concrete adapter.</summary>
    Succeeded,

    /// <summary>The download was not attempted because the endpoint id is invalid.</summary>
    InvalidEndpointId,

    /// <summary>The download was not attempted because the candidate id is invalid.</summary>
    InvalidCandidateId,

    /// <summary>The download was not attempted because the endpoint-local remote path is invalid.</summary>
    InvalidRemotePath,

    /// <summary>The download was not attempted because the requested staging path is unsafe.</summary>
    InvalidStagingPath,

    /// <summary>The operation was cancelled before a concrete adapter could run.</summary>
    Cancelled,

    /// <summary>The operation timed out.</summary>
    TimedOut,

    /// <summary>No concrete adapter is registered and the offline fallback handled the request.</summary>
    OfflineUnavailable,

    /// <summary>The operation was blocked by a deterministic policy before transport execution.</summary>
    PolicyBlocked,

    /// <summary>The staged candidate failed expected hash metadata validation.</summary>
    HashMismatch,

    /// <summary>The staged candidate failed expected size metadata validation.</summary>
    SizeMismatch,

    /// <summary>A concrete adapter reported a transport failure.</summary>
    TransportFailed
}
