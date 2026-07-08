namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Summarizes the endpoint policy state visible to the GF-NETWORK health reporter.
/// </summary>
public enum NetworkHealthEndpointPolicyStatus
{
    /// <summary>The endpoint policy state cannot be determined.</summary>
    Unknown = 0,

    /// <summary>No endpoint activation has been evaluated during this runtime session.</summary>
    NotEvaluated = 1,

    /// <summary>GF-VERSION is unavailable, so endpoint activation cannot be evaluated.</summary>
    VersionUnavailable = 2,

    /// <summary>The last visible endpoint policy decision allowed activation.</summary>
    Allowed = 3,

    /// <summary>The last visible endpoint policy decision blocked activation.</summary>
    PolicyBlocked = 4
}
