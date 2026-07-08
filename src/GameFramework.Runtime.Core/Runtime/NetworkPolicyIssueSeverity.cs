namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Severity for GF-NETWORK policy issues.
/// </summary>
public enum NetworkPolicyIssueSeverity
{
    /// <summary>The issue severity has not been declared.</summary>
    Unknown = 0,

    /// <summary>The issue is informational.</summary>
    Info = 1,

    /// <summary>The issue is a warning.</summary>
    Warning = 2,

    /// <summary>The issue blocks the network boundary.</summary>
    Error = 3,

    /// <summary>The issue is release-critical.</summary>
    Critical = 4
}
