namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for inspecting a framework-owned resource cache entry.
/// </summary>
public sealed record ResourceCacheLookupResult
{
    /// <summary>Creates a cache lookup result.</summary>
    public ResourceCacheLookupResult(
        ResourceCacheLookupStatus status,
        string resourceKey,
        string message,
        ResourceCachePolicy? cachePolicy = null,
        ResourceLoadMode? loadMode = null,
        string? errorCode = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported resource cache lookup status.");
        }

        ValidateNullableEnum(cachePolicy, nameof(cachePolicy));
        ValidateNullableEnum(loadMode, nameof(loadMode));
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : resourceKey.Trim();
        Message = message.Trim();
        CachePolicy = cachePolicy;
        LoadMode = loadMode;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
    }

    /// <summary>Gets whether a compatible framework-owned cached reference exists.</summary>
    public bool Succeeded => Status == ResourceCacheLookupStatus.Hit;

    /// <summary>Gets the cache lookup status.</summary>
    public ResourceCacheLookupStatus Status { get; }

    /// <summary>Gets the stable resource key associated with the lookup.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the framework cache policy when the key is known.</summary>
    public ResourceCachePolicy? CachePolicy { get; }

    /// <summary>Gets the catalog load mode when the key is known.</summary>
    public ResourceLoadMode? LoadMode { get; }

    /// <summary>Gets a stable error code when the lookup failed diagnostically.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable cache lookup summary.</summary>
    public string Message { get; }

    /// <summary>Creates a cache-hit result.</summary>
    public static ResourceCacheLookupResult Hit(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.Hit,
            entry.ResourceKey,
            "Framework-owned cached resource reference exists.",
            entry.CachePolicy,
            entry.LoadMode);
    }

    /// <summary>Creates a cache-miss result.</summary>
    public static ResourceCacheLookupResult Miss(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.Miss,
            entry.ResourceKey,
            "No framework-owned cached resource reference exists for this key.",
            entry.CachePolicy,
            entry.LoadMode);
    }

    /// <summary>Creates a released-cache result.</summary>
    public static ResourceCacheLookupResult Released(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.Released,
            entry.ResourceKey,
            "A framework-owned cached resource reference was released for this key.",
            entry.CachePolicy,
            entry.LoadMode);
    }

    /// <summary>Creates a not-owned result.</summary>
    public static ResourceCacheLookupResult NotOwned(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.NotOwned,
            entry.ResourceKey,
            "GF-RESOURCE loaded this key without retaining a framework-owned cached reference.",
            entry.CachePolicy,
            entry.LoadMode);
    }

    /// <summary>Creates a type-mismatch result.</summary>
    public static ResourceCacheLookupResult TypeMismatch(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.TypeMismatch,
            entry.ResourceKey,
            "A cached resource exists but does not match the requested type.",
            entry.CachePolicy,
            entry.LoadMode,
            "gf.resource.cache.type_mismatch");
    }

    /// <summary>Creates an invalid-key result.</summary>
    public static ResourceCacheLookupResult Invalid(string? resourceKey)
    {
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.InvalidKey,
            string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : "[redacted]",
            "Resource key is empty or malformed.",
            errorCode: "gf.resource.key.invalid");
    }

    /// <summary>Creates an unknown-key result.</summary>
    public static ResourceCacheLookupResult Unknown(string resourceKey)
    {
        return new ResourceCacheLookupResult(
            ResourceCacheLookupStatus.UnknownKey,
            GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey),
            "Resource key is not present in the active catalog.",
            errorCode: "gf.resource.key.unknown");
    }

    private static void ValidateNullableEnum<TEnum>(TEnum? value, string parameterName)
        where TEnum : struct, Enum
    {
        if (value.HasValue && !Enum.IsDefined(value.Value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value.Value, "Unsupported resource cache lookup enum value.");
        }
    }
}
