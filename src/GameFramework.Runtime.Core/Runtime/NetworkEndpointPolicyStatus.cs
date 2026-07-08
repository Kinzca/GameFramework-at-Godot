namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Outcome of the GF-NETWORK endpoint activation policy gate.
/// </summary>
public enum NetworkEndpointPolicyStatus
{
    /// <summary>The endpoint policy result is not known.</summary>
    Unknown = 0,

    /// <summary>The endpoint may proceed to a concrete transport adapter.</summary>
    Allowed = 1,

    /// <summary>GF-VERSION is absent, so endpoint activation cannot be authorized.</summary>
    VersionServiceUnavailable = 2,

    /// <summary>GF-SETTINGS or metadata environment policy rejected the active environment.</summary>
    EnvironmentPolicyRejected = 3,

    /// <summary>GF-VERSION endpoint compatibility rejected the endpoint profile.</summary>
    EndpointCompatibilityRejected = 4
}
