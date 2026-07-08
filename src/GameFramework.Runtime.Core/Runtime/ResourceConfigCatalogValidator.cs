namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Validates generated config resource keys after GF-CONFIG has loaded without making GF-RESOURCE depend on GF-CONFIG during boot.
/// </summary>
public static class ResourceConfigCatalogValidator
{
    private const string CategoryMismatchCode = "gf.resource.config_catalog.category_mismatch";
    private const string ExpectedTypeMismatchCode = "gf.resource.config_catalog.expected_type_mismatch";
    private const string LocalFileMissingCode = "gf.resource.config_catalog.local_file_missing";
    private const string PathUnavailableCode = "gf.resource.config_catalog.path_unavailable";

    /// <summary>
    /// Checks generated config scene keys against the active resource service and optional repository-local files.
    /// </summary>
    public static ResourceConfigCatalogValidationResult ValidateSceneKeys(
        IResourceService resourceService,
        ResourceCatalog localCatalog,
        IEnumerable<ResourceConfigCatalogKey> sceneKeys,
        string? projectRootPath = null)
    {
        ArgumentNullException.ThrowIfNull(resourceService);
        ArgumentNullException.ThrowIfNull(localCatalog);
        ArgumentNullException.ThrowIfNull(sceneKeys);

        var normalizedProjectRoot = string.IsNullOrWhiteSpace(projectRootPath)
            ? null
            : projectRootPath.Trim();
        var checks = sceneKeys.Select(key => ValidateSceneKey(resourceService, localCatalog, key, normalizedProjectRoot));
        return new ResourceConfigCatalogValidationResult(checks);
    }

    private static ResourceConfigCatalogKeyCheck ValidateSceneKey(
        IResourceService resourceService,
        ResourceCatalog localCatalog,
        ResourceConfigCatalogKey key,
        string? projectRootPath)
    {
        ArgumentNullException.ThrowIfNull(key);

        var resolution = resourceService.Resolve(key.ResourceKey);
        if (!resolution.Succeeded)
        {
            var status = resolution.Status == ResourceResolveStatus.InvalidKey
                ? ResourceConfigCatalogValidationStatus.InvalidKey
                : ResourceConfigCatalogValidationStatus.MissingCatalogEntry;
            return new ResourceConfigCatalogKeyCheck(
                key.FieldName,
                resolution.ResourceKey,
                status,
                resolution.Message,
                resolution.ErrorCode,
                resolution.Status);
        }

        if (resolution.Category != ResourceCatalogCategory.Scene)
        {
            return new ResourceConfigCatalogKeyCheck(
                key.FieldName,
                resolution.ResourceKey,
                ResourceConfigCatalogValidationStatus.CategoryMismatch,
                "Generated config key resolved to a non-scene resource category.",
                CategoryMismatchCode,
                resolution.Status,
                resolution.Category,
                resolution.ExpectedType,
                resolution.LoadMode,
                resolution.CachePolicy,
                resolution.Source);
        }

        if (!string.Equals(resolution.ExpectedType, ResourceCatalogEntry.PackedSceneExpectedType, StringComparison.Ordinal))
        {
            return new ResourceConfigCatalogKeyCheck(
                key.FieldName,
                resolution.ResourceKey,
                ResourceConfigCatalogValidationStatus.ExpectedTypeMismatch,
                "Generated config scene key resolved to an unexpected resource type label.",
                ExpectedTypeMismatchCode,
                resolution.Status,
                resolution.Category,
                resolution.ExpectedType,
                resolution.LoadMode,
                resolution.CachePolicy,
                resolution.Source);
        }

        if (!localCatalog.TryGet(resolution.ResourceKey, out var entry))
        {
            return new ResourceConfigCatalogKeyCheck(
                key.FieldName,
                resolution.ResourceKey,
                ResourceConfigCatalogValidationStatus.CatalogPathUnavailable,
                "Active GF-RESOURCE resolution succeeded, but the local catalog used for file evidence did not expose the resource path.",
                PathUnavailableCode,
                resolution.Status,
                resolution.Category,
                resolution.ExpectedType,
                resolution.LoadMode,
                resolution.CachePolicy,
                resolution.Source);
        }

        if (!string.IsNullOrWhiteSpace(projectRootPath))
        {
            var localFileExists = LocalProjectFileExists(projectRootPath, entry!.Path);
            if (!localFileExists)
            {
                return new ResourceConfigCatalogKeyCheck(
                    key.FieldName,
                    resolution.ResourceKey,
                    ResourceConfigCatalogValidationStatus.MissingLocalFile,
                    "Generated config scene key resolved, but the catalog-owned local scene file is missing.",
                    LocalFileMissingCode,
                    resolution.Status,
                    resolution.Category,
                    resolution.ExpectedType,
                    resolution.LoadMode,
                    resolution.CachePolicy,
                    resolution.Source,
                    localFileChecked: true,
                    localFileExists: false);
            }

            return ValidCheck(key, resolution, localFileChecked: true, localFileExists: true);
        }

        return ValidCheck(key, resolution, localFileChecked: false, localFileExists: false);
    }

    private static ResourceConfigCatalogKeyCheck ValidCheck(
        ResourceConfigCatalogKey key,
        ResourceResolveResult resolution,
        bool localFileChecked,
        bool localFileExists)
    {
        return new ResourceConfigCatalogKeyCheck(
            key.FieldName,
            resolution.ResourceKey,
            ResourceConfigCatalogValidationStatus.Valid,
            "Generated config scene key resolved through GF-RESOURCE and matched the approved scene catalog metadata.",
            errorCode: null,
            resolution.Status,
            resolution.Category,
            resolution.ExpectedType,
            resolution.LoadMode,
            resolution.CachePolicy,
            resolution.Source,
            localFileChecked,
            localFileExists);
    }

    private static bool LocalProjectFileExists(string projectRootPath, string resourcePath)
    {
        const string prefix = "res://";
        if (!resourcePath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var repositoryRoot = Path.GetFullPath(projectRootPath);
        var relativePath = resourcePath[prefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(repositoryRoot, relativePath));
        var rootWithSeparator = repositoryRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal) &&
            !string.Equals(fullPath, repositoryRoot, StringComparison.Ordinal))
        {
            return false;
        }

        return File.Exists(fullPath);
    }
}
