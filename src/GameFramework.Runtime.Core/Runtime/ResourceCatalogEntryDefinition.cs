namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain candidate data used to validate resource catalog entries before constructing immutable entries.
/// </summary>
public sealed record ResourceCatalogEntryDefinition
{
    /// <summary>Creates a resource catalog entry definition.</summary>
    public ResourceCatalogEntryDefinition(
        string? resourceKey,
        ResourceCatalogCategory? category,
        string? path,
        string? expectedType = ResourceCatalogEntry.ResourceExpectedType,
        ResourceLoadMode? loadMode = ResourceLoadMode.Synchronous,
        ResourceCachePolicy? cachePolicy = ResourceCachePolicy.None,
        ResourceCatalogSource? source = ResourceCatalogSource.BuiltIn,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.CoreRequired,
        string? diagnosticName = null,
        string? displayName = null)
    {
        ResourceKey = resourceKey;
        Category = category;
        Path = path;
        ExpectedType = expectedType;
        LoadMode = loadMode;
        CachePolicy = cachePolicy;
        Source = source;
        BootImpact = bootImpact;
        DiagnosticName = diagnosticName;
        DisplayName = displayName;
    }

    /// <summary>Gets the candidate stable framework resource key.</summary>
    public string? ResourceKey { get; }

    /// <summary>Gets the candidate resource category.</summary>
    public ResourceCatalogCategory? Category { get; }

    /// <summary>Gets the candidate local Godot project path.</summary>
    public string? Path { get; }

    /// <summary>Gets the candidate expected type label.</summary>
    public string? ExpectedType { get; }

    /// <summary>Gets the candidate allowed load mode.</summary>
    public ResourceLoadMode? LoadMode { get; }

    /// <summary>Gets the candidate cache policy.</summary>
    public ResourceCachePolicy? CachePolicy { get; }

    /// <summary>Gets the candidate declaration source.</summary>
    public ResourceCatalogSource? Source { get; }

    /// <summary>Gets whether candidate failures block Core boot or only degrade a narrower proof path.</summary>
    public ResourceCatalogBootImpact BootImpact { get; }

    /// <summary>Gets optional candidate diagnostic metadata.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets optional candidate display metadata.</summary>
    public string? DisplayName { get; }

    /// <summary>Creates a scene resource candidate with the approved expected type label.</summary>
    public static ResourceCatalogEntryDefinition Scene(
        string? resourceKey,
        string? path,
        ResourceLoadMode? loadMode = ResourceLoadMode.DeferredSynchronous,
        ResourceCachePolicy? cachePolicy = ResourceCachePolicy.SceneTransition,
        ResourceCatalogSource? source = ResourceCatalogSource.BuiltIn,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.CoreRequired,
        string? diagnosticName = null,
        string? displayName = null)
    {
        return new ResourceCatalogEntryDefinition(
            resourceKey,
            ResourceCatalogCategory.Scene,
            path,
            ResourceCatalogEntry.PackedSceneExpectedType,
            loadMode,
            cachePolicy,
            source,
            bootImpact,
            diagnosticName,
            displayName);
    }

    /// <summary>Creates a UI resource candidate with the approved expected type label.</summary>
    public static ResourceCatalogEntryDefinition Ui(
        string? resourceKey,
        string? path,
        ResourceLoadMode? loadMode = ResourceLoadMode.DeferredSynchronous,
        ResourceCachePolicy? cachePolicy = ResourceCachePolicy.Session,
        ResourceCatalogSource? source = ResourceCatalogSource.EditorAuthored,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.ProjectDefault,
        string? diagnosticName = null,
        string? displayName = null)
    {
        return new ResourceCatalogEntryDefinition(
            resourceKey,
            ResourceCatalogCategory.Ui,
            path,
            ResourceCatalogEntry.ControlExpectedType,
            loadMode,
            cachePolicy,
            source,
            bootImpact,
            diagnosticName,
            displayName);
    }

    /// <summary>Creates a generated config resource candidate with the approved expected type label.</summary>
    public static ResourceCatalogEntryDefinition Config(
        string? resourceKey,
        string? path,
        ResourceLoadMode? loadMode = ResourceLoadMode.Synchronous,
        ResourceCachePolicy? cachePolicy = ResourceCachePolicy.Permanent,
        ResourceCatalogSource? source = ResourceCatalogSource.GeneratedConfig,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.CoreRequired,
        string? diagnosticName = null,
        string? displayName = null)
    {
        return new ResourceCatalogEntryDefinition(
            resourceKey,
            ResourceCatalogCategory.Config,
            path,
            ResourceCatalogEntry.BytesExpectedType,
            loadMode,
            cachePolicy,
            source,
            bootImpact,
            diagnosticName,
            displayName);
    }
}
