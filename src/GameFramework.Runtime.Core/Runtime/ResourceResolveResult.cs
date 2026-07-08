namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain resource key resolution result returned before any Godot resource is loaded.
/// </summary>
public sealed record ResourceResolveResult
{
    private ResourceResolveResult(
        ResourceResolveStatus status,
        string resourceKey,
        string? resourcePath,
        ResourceCatalogCategory? category,
        string? expectedType,
        ResourceLoadMode? loadMode,
        ResourceCachePolicy? cachePolicy,
        ResourceCatalogSource? source,
        string? diagnosticName,
        string? displayName,
        string? errorCode,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateEnum(status, nameof(status));
        ValidateNullableEnum(category, nameof(category));
        ValidateNullableEnum(loadMode, nameof(loadMode));
        ValidateNullableEnum(cachePolicy, nameof(cachePolicy));
        ValidateNullableEnum(source, nameof(source));

        Status = status;
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : resourceKey.Trim();
        ResourcePath = string.IsNullOrWhiteSpace(resourcePath) ? null : resourcePath.Trim();
        Category = category;
        ExpectedType = string.IsNullOrWhiteSpace(expectedType) ? null : expectedType.Trim();
        LoadMode = loadMode;
        CachePolicy = cachePolicy;
        Source = source;
        DiagnosticName = string.IsNullOrWhiteSpace(diagnosticName) ? null : diagnosticName.Trim();
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the resource key resolved to a catalog entry.</summary>
    public bool Succeeded => Status == ResourceResolveStatus.Resolved;

    /// <summary>Gets the resolution status.</summary>
    public ResourceResolveStatus Status { get; }

    /// <summary>Gets the requested stable resource key.</summary>
    public string ResourceKey { get; }

    internal string? ResourcePath { get; }

    /// <summary>Gets the catalog category when resolution succeeds.</summary>
    public ResourceCatalogCategory? Category { get; }

    /// <summary>Gets the expected type label when resolution succeeds.</summary>
    public string? ExpectedType { get; }

    /// <summary>Gets the allowed load mode when resolution succeeds.</summary>
    public ResourceLoadMode? LoadMode { get; }

    /// <summary>Gets the cache policy when resolution succeeds.</summary>
    public ResourceCachePolicy? CachePolicy { get; }

    /// <summary>Gets the catalog source marker when resolution succeeds.</summary>
    public ResourceCatalogSource? Source { get; }

    /// <summary>Gets optional diagnostic metadata when resolution succeeds.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets optional display metadata when resolution succeeds.</summary>
    public string? DisplayName { get; }

    /// <summary>Gets a stable error code when resolution fails.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable resolution message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful resource key resolution result.</summary>
    public static ResourceResolveResult Resolved(ResourceCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new ResourceResolveResult(
            ResourceResolveStatus.Resolved,
            entry.ResourceKey,
            entry.Path,
            entry.Category,
            entry.ExpectedType,
            entry.LoadMode,
            entry.CachePolicy,
            entry.Source,
            entry.DiagnosticName,
            entry.DisplayName,
            errorCode: null,
            message: "Resource key resolved.");
    }

    /// <summary>Creates a failure result for an invalid resource key.</summary>
    public static ResourceResolveResult Invalid(string? resourceKey)
    {
        return new ResourceResolveResult(
            ResourceResolveStatus.InvalidKey,
            string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : "[redacted]",
            resourcePath: null,
            category: null,
            expectedType: null,
            loadMode: null,
            cachePolicy: null,
            source: null,
            diagnosticName: null,
            displayName: null,
            errorCode: "gf.resource.key.invalid",
            message: "Resource key is empty or malformed.");
    }

    /// <summary>Creates a failure result for an unknown resource key.</summary>
    public static ResourceResolveResult Unknown(string resourceKey)
    {
        var normalizedKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        return new ResourceResolveResult(
            ResourceResolveStatus.UnknownKey,
            normalizedKey,
            resourcePath: null,
            category: null,
            expectedType: null,
            loadMode: null,
            cachePolicy: null,
            source: null,
            diagnosticName: null,
            displayName: null,
            errorCode: "gf.resource.key.unknown",
            message: "Resource key is not present in the active catalog.");
    }

    private static void ValidateEnum<TEnum>(TEnum value, string parameterName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unsupported resource resolve enum value.");
        }
    }

    private static void ValidateNullableEnum<TEnum>(TEnum? value, string parameterName)
        where TEnum : struct, Enum
    {
        if (value.HasValue)
        {
            ValidateEnum(value.Value, parameterName);
        }
    }
}
