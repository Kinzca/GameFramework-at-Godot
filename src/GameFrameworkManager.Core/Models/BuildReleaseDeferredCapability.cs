namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deferred build/release capability explicitly listed by final GF-BUILD handoff evidence.
/// </summary>
public sealed class BuildReleaseDeferredCapability
{
    /// <summary>Stable capability id.</summary>
    public string CapabilityId { get; init; } = string.Empty;

    /// <summary>Human-readable title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Why this capability is deferred.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>Future owner or ADR boundary.</summary>
    public string OwnerBoundary { get; init; } = string.Empty;
}
