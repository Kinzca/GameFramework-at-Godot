namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Validation status for GF-NETWORK policies.
/// </summary>
public enum NetworkPolicyValidationStatus
{
    /// <summary>The policy has not been evaluated.</summary>
    Unknown = 0,

    /// <summary>The policy is valid.</summary>
    Valid = 1,

    /// <summary>The policy contains blocking issues.</summary>
    Invalid = 2
}
