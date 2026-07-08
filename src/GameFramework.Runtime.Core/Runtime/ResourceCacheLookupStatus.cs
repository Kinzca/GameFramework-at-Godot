namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain cache lookup status for framework-owned resource references.
/// </summary>
public enum ResourceCacheLookupStatus
{
    /// <summary>A framework-owned cached reference exists and matches the requested type.</summary>
    Hit,

    /// <summary>No framework-owned cached reference exists for the key.</summary>
    Miss,

    /// <summary>The key had a framework-owned cached reference, but it has been released.</summary>
    Released,

    /// <summary>The resource was loaded with a policy that does not let GF-RESOURCE retain ownership.</summary>
    NotOwned,

    /// <summary>The resource key is not known to the active catalog.</summary>
    UnknownKey,

    /// <summary>The resource key is empty or malformed.</summary>
    InvalidKey,

    /// <summary>A cached reference exists but does not match the requested type.</summary>
    TypeMismatch
}
