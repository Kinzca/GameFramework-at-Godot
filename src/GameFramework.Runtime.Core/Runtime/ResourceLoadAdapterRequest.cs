namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Adapter-layer resource load input created after stable key resolution.
/// </summary>
public sealed record ResourceLoadAdapterRequest
{
    /// <summary>Creates a resource loading adapter request.</summary>
    public ResourceLoadAdapterRequest(ResourceCatalogEntry entry, ResourceLoadOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(entry);

        options ??= new ResourceLoadOptions();

        ResourceKey = entry.ResourceKey;
        ResourcePath = entry.Path;
        Category = entry.Category;
        ExpectedType = entry.ExpectedType;
        LoadMode = options.LoadMode ?? entry.LoadMode;
        CachePolicy = options.CachePolicy ?? entry.CachePolicy;
        Source = entry.Source;
        ReportProgress = options.ReportProgress;
    }

    /// <summary>Gets the stable framework resource key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the catalog-owned Godot project path visible only to adapter code.</summary>
    public string ResourcePath { get; }

    /// <summary>Gets the catalog category.</summary>
    public ResourceCatalogCategory Category { get; }

    /// <summary>Gets the expected type label declared by the catalog.</summary>
    public string ExpectedType { get; }

    /// <summary>Gets the effective load mode for this adapter request.</summary>
    public ResourceLoadMode LoadMode { get; }

    /// <summary>Gets the effective cache policy for this adapter request.</summary>
    public ResourceCachePolicy CachePolicy { get; }

    /// <summary>Gets where this catalog entry was declared.</summary>
    public ResourceCatalogSource Source { get; }

    /// <summary>Gets whether progress reporting was requested.</summary>
    public bool ReportProgress { get; }
}
