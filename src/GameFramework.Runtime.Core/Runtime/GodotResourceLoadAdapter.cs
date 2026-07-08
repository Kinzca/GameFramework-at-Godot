using Godot;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Godot-facing resource load adapter that keeps ResourceLoader calls behind GF-RESOURCE.
/// </summary>
public sealed class GodotResourceLoadAdapter : IResourceLoadAdapter
{
    /// <inheritdoc />
    public string AdapterName => "godot.resource_loader";

    /// <inheritdoc />
    public Task<ResourceLoadAdapterResult> LoadAsync(
        ResourceLoadAdapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var resource = LoadResource(request);
        return Task.FromResult(resource is null
            ? ResourceLoadAdapterResult.Failed(
                "gf.resource.load.godot_failed",
                "Godot ResourceLoader did not return a resource for the requested catalog key.")
            : ResourceLoadAdapterResult.Loaded(
                resource,
                "Godot ResourceLoader loaded the requested catalog resource."));
    }

    private static object? LoadResource(ResourceLoadAdapterRequest request)
    {
        if (request.ExpectedType.Equals(ResourceCatalogEntry.BytesExpectedType, StringComparison.Ordinal))
        {
            var bytes = Godot.FileAccess.GetFileAsBytes(request.ResourcePath);
            return bytes.Length == 0 ? null : bytes;
        }

        return request.ExpectedType.Equals(ResourceCatalogEntry.PackedSceneExpectedType, StringComparison.Ordinal)
            ? ResourceLoader.Load<PackedScene>(request.ResourcePath)
            : ResourceLoader.Load<Resource>(request.ResourcePath);
    }
}
