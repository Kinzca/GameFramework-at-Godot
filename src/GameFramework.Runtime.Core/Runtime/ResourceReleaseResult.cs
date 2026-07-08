namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain release result for a framework-owned resource cache entry.
/// </summary>
public sealed record ResourceReleaseResult
{
    /// <summary>Creates a resource release result.</summary>
    public ResourceReleaseResult(
        ResourceReleaseStatus status,
        string resourceKey,
        string message,
        string? errorCode = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported resource release status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : resourceKey.Trim();
        Message = message.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
    }

    /// <summary>Gets whether the release operation completed without an error.</summary>
    public bool Succeeded => Status is ResourceReleaseStatus.Released
        or ResourceReleaseStatus.NotCached
        or ResourceReleaseStatus.PermanentRetained;

    /// <summary>Gets the release status.</summary>
    public ResourceReleaseStatus Status { get; }

    /// <summary>Gets the resource key associated with the release request.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets a human-readable release summary.</summary>
    public string Message { get; }

    /// <summary>Gets a stable error code when the release failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Creates a successful release result.</summary>
    public static ResourceReleaseResult Released(string resourceKey)
    {
        return new ResourceReleaseResult(
            ResourceReleaseStatus.Released,
            GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey),
            "Framework-owned cached resource reference was released.");
    }

    /// <summary>Creates a result for an already uncached resource key.</summary>
    public static ResourceReleaseResult NotCached(string resourceKey)
    {
        return new ResourceReleaseResult(
            ResourceReleaseStatus.NotCached,
            GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey),
            "No framework-owned cached resource reference existed for this key.");
    }

    /// <summary>Creates a result for an unknown resource key.</summary>
    public static ResourceReleaseResult Unknown(string resourceKey)
    {
        return new ResourceReleaseResult(
            ResourceReleaseStatus.UnknownKey,
            GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey),
            "Resource key is not present in the active catalog.",
            "gf.resource.key.unknown");
    }

    /// <summary>Creates a result for an invalid resource key.</summary>
    public static ResourceReleaseResult Invalid(string? resourceKey)
    {
        return new ResourceReleaseResult(
            ResourceReleaseStatus.InvalidKey,
            string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : "[redacted]",
            "Resource key is empty or malformed.",
            "gf.resource.key.invalid");
    }

    /// <summary>Creates a result for a permanent cache entry that remains retained by policy.</summary>
    public static ResourceReleaseResult PermanentRetained(string resourceKey)
    {
        return new ResourceReleaseResult(
            ResourceReleaseStatus.PermanentRetained,
            GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey),
            "Resource is retained by the Permanent cache policy.");
    }
}
