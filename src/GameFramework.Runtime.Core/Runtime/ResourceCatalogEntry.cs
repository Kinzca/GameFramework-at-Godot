namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain local catalog metadata for one framework resource key.
/// </summary>
public sealed record ResourceCatalogEntry
{
    /// <summary>Expected type label for Godot scene resources.</summary>
    public const string PackedSceneExpectedType = "PackedScene";

    /// <summary>Expected type label for generic Godot resources.</summary>
    public const string ResourceExpectedType = "Resource";

    /// <summary>Expected type label for Godot Control resources.</summary>
    public const string ControlExpectedType = "Control";

    /// <summary>Expected type label for generated binary config payloads.</summary>
    public const string BytesExpectedType = "Bytes";

    /// <summary>Creates a resource catalog entry.</summary>
    public ResourceCatalogEntry(
        string resourceKey,
        ResourceCatalogCategory category,
        string path,
        string expectedType = ResourceExpectedType,
        ResourceLoadMode loadMode = ResourceLoadMode.Synchronous,
        ResourceCachePolicy cachePolicy = ResourceCachePolicy.None,
        ResourceCatalogSource source = ResourceCatalogSource.BuiltIn,
        string? diagnosticName = null,
        string? displayName = null)
    {
        ValidateEnum(category, nameof(category));
        ValidateEnum(loadMode, nameof(loadMode));
        ValidateEnum(cachePolicy, nameof(cachePolicy));
        ValidateEnum(source, nameof(source));

        ResourceKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        Category = category;
        Path = RequireLocalProjectPath(path);
        ExpectedType = RequireExpectedType(expectedType);
        LoadMode = loadMode;
        CachePolicy = cachePolicy;
        Source = source;
        DiagnosticName = NormalizeOptional(diagnosticName);
        DisplayName = NormalizeOptional(displayName);
    }

    /// <summary>Gets the stable framework resource key used by runtime callers.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the catalog category for this resource.</summary>
    public ResourceCatalogCategory Category { get; }

    /// <summary>Gets the catalog-owned local Godot project path.</summary>
    public string Path { get; }

    /// <summary>Gets the expected resource type label.</summary>
    public string ExpectedType { get; }

    /// <summary>Gets the allowed load mode for this resource.</summary>
    public ResourceLoadMode LoadMode { get; }

    /// <summary>Gets the framework cache policy for this resource.</summary>
    public ResourceCachePolicy CachePolicy { get; }

    /// <summary>Gets where this catalog entry was declared.</summary>
    public ResourceCatalogSource Source { get; }

    /// <summary>Gets an optional stable diagnostic label for this entry.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets an optional display label for tools and evidence.</summary>
    public string? DisplayName { get; }

    /// <summary>Creates a scene resource catalog entry.</summary>
    public static ResourceCatalogEntry Scene(
        string resourceKey,
        string path,
        ResourceLoadMode loadMode = ResourceLoadMode.DeferredSynchronous,
        ResourceCachePolicy cachePolicy = ResourceCachePolicy.SceneTransition,
        ResourceCatalogSource source = ResourceCatalogSource.BuiltIn,
        string? diagnosticName = null,
        string? displayName = null)
    {
        return new ResourceCatalogEntry(
            resourceKey,
            ResourceCatalogCategory.Scene,
            path,
            PackedSceneExpectedType,
            loadMode,
            cachePolicy,
            source,
            diagnosticName,
            displayName);
    }

    /// <summary>Creates a UI resource catalog entry.</summary>
    public static ResourceCatalogEntry Ui(
        string resourceKey,
        string path,
        ResourceLoadMode loadMode = ResourceLoadMode.DeferredSynchronous,
        ResourceCachePolicy cachePolicy = ResourceCachePolicy.Session,
        ResourceCatalogSource source = ResourceCatalogSource.EditorAuthored,
        string? diagnosticName = null,
        string? displayName = null)
    {
        return new ResourceCatalogEntry(
            resourceKey,
            ResourceCatalogCategory.Ui,
            path,
            ControlExpectedType,
            loadMode,
            cachePolicy,
            source,
            diagnosticName,
            displayName);
    }

    internal static string RequireLocalProjectPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var trimmed = path.Trim().Replace('\\', '/');
        var hasNestedScheme = trimmed.StartsWith("res://", StringComparison.Ordinal) &&
            trimmed["res://".Length..].Contains("://", StringComparison.Ordinal);
        if (!trimmed.StartsWith("res://", StringComparison.Ordinal) ||
            ResourceCatalogValidation.ContainsParentDirectoryEscape(trimmed) ||
            hasNestedScheme)
        {
            throw new ArgumentException("Resource catalog entries must use local res:// project paths.", nameof(path));
        }

        return trimmed;
    }

    private static string RequireExpectedType(string expectedType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedType);
        return expectedType.Trim();
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static void ValidateEnum<TEnum>(TEnum value, string parameterName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unsupported resource catalog enum value.");
        }
    }
}
