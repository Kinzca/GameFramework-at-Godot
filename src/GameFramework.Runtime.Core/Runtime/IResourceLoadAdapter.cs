namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the replaceable adapter boundary that may call engine-specific resource APIs internally.
/// </summary>
public interface IResourceLoadAdapter
{
    /// <summary>Gets a stable adapter name for diagnostics and evidence.</summary>
    string AdapterName { get; }

    /// <summary>Loads a resource through adapter-owned implementation details.</summary>
    Task<ResourceLoadAdapterResult> LoadAsync(
        ResourceLoadAdapterRequest request,
        CancellationToken cancellationToken);
}
