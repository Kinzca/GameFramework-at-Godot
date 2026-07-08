namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable local catalog for bundled framework resources.
/// </summary>
public sealed class ResourceCatalog
{
    private readonly Dictionary<string, ResourceCatalogEntry> _entriesByKey;

    /// <summary>Creates a resource catalog from static or editor-authored entries.</summary>
    public ResourceCatalog(IEnumerable<ResourceCatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var copy = entries.ToArray();
        if (copy.Any(entry => entry is null))
        {
            throw new ArgumentException("Resource catalog entries cannot contain null values.", nameof(entries));
        }

        var duplicateKey = copy
            .GroupBy(entry => entry.ResourceKey, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();

        if (duplicateKey is not null)
        {
            throw new InvalidOperationException($"Duplicate resource key is not allowed: {duplicateKey}");
        }

        Entries = Array.AsReadOnly(copy);
        _entriesByKey = copy.ToDictionary(entry => entry.ResourceKey, StringComparer.Ordinal);
    }

    /// <summary>Gets immutable catalog entries in construction order.</summary>
    public IReadOnlyList<ResourceCatalogEntry> Entries { get; }

    /// <summary>Validates candidate catalog entry data before immutable entries are constructed.</summary>
    public static ResourceCatalogValidationResult ValidateDefinitions(
        IEnumerable<ResourceCatalogEntryDefinition> definitions,
        ResourceCatalogValidationOptions? options = null)
    {
        return ResourceCatalogValidation.ValidateDefinitions(definitions, options);
    }

    /// <summary>Creates the framework's built-in baseline resource catalog.</summary>
    public static ResourceCatalog CreateDefault()
    {
        return new ResourceCatalog(
        [
            ResourceCatalogEntry.Scene(
                "scene.default.loading",
                "res://scenes/default/Loading.tscn",
                diagnosticName: "default-loading",
                displayName: "Default Loading"),
            ResourceCatalogEntry.Scene(
                "scene.default.main_menu",
                "res://scenes/default/MainMenu.tscn",
                diagnosticName: "default-main-menu",
                displayName: "Default Main Menu"),
            ResourceCatalogEntry.Ui(
                "ui.default.loading",
                "res://scenes/default/Loading.tscn",
                diagnosticName: "default-loading-ui",
                displayName: "Default Loading UI")
        ]);
    }

    /// <summary>Attempts to get a catalog entry by stable resource key.</summary>
    public bool TryGet(string resourceKey, out ResourceCatalogEntry? entry)
    {
        if (!ResourceKey.TryNormalize(resourceKey, out var normalizedKey))
        {
            entry = null;
            return false;
        }

        return _entriesByKey.TryGetValue(normalizedKey, out entry);
    }

    /// <summary>Resolves a resource key to public catalog metadata without exposing the local path.</summary>
    public ResourceResolveResult Resolve(string resourceKey)
    {
        if (!ResourceKey.TryNormalize(resourceKey, out var normalizedKey))
        {
            return ResourceResolveResult.Invalid(resourceKey);
        }

        return _entriesByKey.TryGetValue(normalizedKey, out var entry)
            ? ResourceResolveResult.Resolved(entry)
            : ResourceResolveResult.Unknown(normalizedKey);
    }
}
