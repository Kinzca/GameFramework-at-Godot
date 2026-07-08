namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Release safety status for GF-NETWORK.
/// </summary>
public enum NetworkReleaseSafetyStatus
{
    /// <summary>The release safety state has not been evaluated.</summary>
    Unknown = 0,

    /// <summary>The policy and diagnostic context are safe for this build mode.</summary>
    Allowed = 1,

    /// <summary>The policy or diagnostic context is blocked by release safety rules.</summary>
    Blocked = 2
}
