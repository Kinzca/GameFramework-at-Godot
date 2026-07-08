using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned resource loading boundary used by framework systems and replaceable adapters.
/// </summary>
public interface IResourceService : IFrameworkService
{
    /// <summary>Resolves a resource key to public catalog metadata without loading the resource.</summary>
    ResourceResolveResult Resolve(string resourceKey);

    /// <summary>Loads a resource through the catalog-controlled synchronous boundary.</summary>
    T Load<T>(
        string resourceKey,
        ResourceLoadOptions? options = null)
        where T : class;

    /// <summary>Loads a resource through the catalog-controlled asynchronous boundary.</summary>
    Task<T> LoadAsync<T>(
        string resourceKey,
        ResourceLoadOptions? options,
        CancellationToken cancellationToken)
        where T : class;

    /// <summary>Attempts to get a framework-owned cached resource reference.</summary>
    bool TryGetCached<T>(
        string resourceKey,
        [MaybeNullWhen(false)] out T resource)
        where T : class;

    /// <summary>Inspects framework-owned cache state without exposing the cached resource object.</summary>
    ResourceCacheLookupResult InspectCache(string resourceKey);

    /// <summary>Inspects framework-owned cache state for a requested resource type without exposing the cached object.</summary>
    ResourceCacheLookupResult InspectCache<T>(string resourceKey)
        where T : class;

    /// <summary>Releases a framework-owned cached resource reference when policy allows it.</summary>
    ResourceReleaseResult Release(string resourceKey);
}
