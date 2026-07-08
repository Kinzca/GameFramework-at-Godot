namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for releasing a framework-owned resource cache entry.
/// </summary>
public enum ResourceReleaseStatus
{
    /// <summary>A framework-owned cached reference was released.</summary>
    Released,

    /// <summary>No framework-owned cached reference existed for the key.</summary>
    NotCached,

    /// <summary>The resource key was not known to the active catalog.</summary>
    UnknownKey,

    /// <summary>The resource key was empty or malformed.</summary>
    InvalidKey,

    /// <summary>The resource is permanent and remains retained by policy.</summary>
    PermanentRetained
}
