namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for resolving a resource key through GF-RESOURCE.
/// </summary>
public enum ResourceResolveStatus
{
    /// <summary>The resource key resolved to a catalog entry.</summary>
    Resolved,

    /// <summary>The resource key is malformed or empty.</summary>
    InvalidKey,

    /// <summary>The resource key is well-formed but absent from the catalog.</summary>
    UnknownKey
}
