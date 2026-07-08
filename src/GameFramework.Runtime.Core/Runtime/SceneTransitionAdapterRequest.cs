namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Adapter-layer scene transition input created after stable resource-backed scene loading.
/// </summary>
public sealed record SceneTransitionAdapterRequest
{
    /// <summary>Creates a transition adapter request from the legacy scene-key resolver boundary.</summary>
    public SceneTransitionAdapterRequest(SceneRequest request, SceneKeyResolutionResult resolution)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(resolution);

        if (!resolution.Succeeded || string.IsNullOrWhiteSpace(resolution.Path))
        {
            throw new ArgumentException("Scene transition adapter requests require a successful scene key resolution.", nameof(resolution));
        }

        SceneKey = resolution.SceneKey.Trim();
        ResourceKey = SceneKey;
        ResourcePath = resolution.Path.Trim();
        Category = ResourceCatalogCategory.Scene;
        ExpectedType = string.IsNullOrWhiteSpace(resolution.ExpectedType)
            ? SceneCatalogEntry.PackedSceneExpectedType
            : resolution.ExpectedType.Trim();
        LoadMode = ResourceLoadMode.DeferredSynchronous;
        CachePolicy = ResourceCachePolicy.SceneTransition;
        Source = ResourceCatalogSource.BuiltIn;
        LoadedResource = null;
        RequesterProcedureId = request.RequesterProcedureId;
        Reason = request.Reason;
    }

    /// <summary>Creates a transition adapter request after GF-RESOURCE has loaded the scene resource.</summary>
    public SceneTransitionAdapterRequest(
        SceneRequest request,
        ResourceResolveResult resourceResolution,
        object loadedResource)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(resourceResolution);
        ArgumentNullException.ThrowIfNull(loadedResource);

        if (!resourceResolution.Succeeded)
        {
            throw new ArgumentException("Scene transition adapter requests require a successful resource key resolution.", nameof(resourceResolution));
        }

        SceneKey = resourceResolution.ResourceKey.Trim();
        ResourceKey = resourceResolution.ResourceKey.Trim();
        ResourcePath = string.Empty;
        Category = resourceResolution.Category ?? ResourceCatalogCategory.Scene;
        ExpectedType = string.IsNullOrWhiteSpace(resourceResolution.ExpectedType)
            ? ResourceCatalogEntry.PackedSceneExpectedType
            : resourceResolution.ExpectedType.Trim();
        LoadMode = resourceResolution.LoadMode ?? ResourceLoadMode.DeferredSynchronous;
        CachePolicy = resourceResolution.CachePolicy ?? ResourceCachePolicy.None;
        Source = resourceResolution.Source ?? ResourceCatalogSource.BuiltIn;
        LoadedResource = loadedResource;
        RequesterProcedureId = request.RequesterProcedureId;
        Reason = request.Reason;
    }

    /// <summary>Gets the stable scene key requested by the caller.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the stable GF-RESOURCE key used to load the scene resource.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the legacy catalog-owned Godot resource path visible only to older adapter tests.</summary>
    public string ResourcePath { get; }

    /// <summary>Gets the GF-RESOURCE catalog category.</summary>
    public ResourceCatalogCategory Category { get; }

    /// <summary>Gets the catalog expected type label.</summary>
    public string ExpectedType { get; }

    /// <summary>Gets the catalog load mode used by the loaded scene resource.</summary>
    public ResourceLoadMode LoadMode { get; }

    /// <summary>Gets the catalog cache policy used by the loaded scene resource.</summary>
    public ResourceCachePolicy CachePolicy { get; }

    /// <summary>Gets the catalog source that declared the loaded scene resource.</summary>
    public ResourceCatalogSource Source { get; }

    /// <summary>Gets the adapter-owned loaded resource object. Diagnostics and public scene results must not echo this value.</summary>
    public object? LoadedResource { get; }

    /// <summary>Gets the requesting Procedure id, when available.</summary>
    public string? RequesterProcedureId { get; }

    /// <summary>Gets optional plain diagnostic context for why the request was made.</summary>
    public string? Reason { get; }
}
