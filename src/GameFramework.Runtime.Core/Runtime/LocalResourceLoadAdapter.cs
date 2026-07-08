namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Minimal local adapter used by Core tests before an engine-backed adapter is installed.
/// </summary>
public sealed class LocalResourceLoadAdapter : IResourceLoadAdapter
{
    /// <inheritdoc />
    public string AdapterName => "gf.resource.local_placeholder";

    /// <inheritdoc />
    public Task<ResourceLoadAdapterResult> LoadAsync(
        ResourceLoadAdapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(ResourceLoadAdapterResult.Loaded(
            new LocalResourceReference(
                request.ResourceKey,
                request.Category,
                request.ExpectedType,
                request.Source),
            "Local placeholder resource reference created for the catalog key."));
    }

    private sealed record LocalResourceReference(
        string ResourceKey,
        ResourceCatalogCategory Category,
        string ExpectedType,
        ResourceCatalogSource Source);
}
