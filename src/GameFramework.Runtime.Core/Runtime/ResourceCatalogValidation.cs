using System.Text.RegularExpressions;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# validation rules for resource keys, local resource catalog paths, and resource metadata.
/// </summary>
public static partial class ResourceCatalogValidation
{
    /// <summary>Stable code for null resource catalog definitions.</summary>
    public const string NullDefinitionCode = "gf.resource.catalog.definition_null";

    /// <summary>Stable code for empty resource-key input.</summary>
    public const string EmptyResourceKeyCode = "gf.resource.key.empty";

    /// <summary>Stable code for malformed resource-key input.</summary>
    public const string MalformedResourceKeyCode = "gf.resource.key.malformed";

    /// <summary>Stable code for duplicate resource-key definitions.</summary>
    public const string DuplicateResourceKeyCode = "gf.resource.catalog.duplicate_key";

    /// <summary>Stable code for missing resource category metadata.</summary>
    public const string MissingCategoryCode = "gf.resource.catalog.category_missing";

    /// <summary>Stable code for invalid resource category metadata.</summary>
    public const string InvalidCategoryCode = "gf.resource.catalog.category_invalid";

    /// <summary>Stable code for invalid resource load-mode metadata.</summary>
    public const string InvalidLoadModeCode = "gf.resource.catalog.load_mode_invalid";

    /// <summary>Stable code for invalid resource cache-policy metadata.</summary>
    public const string InvalidCachePolicyCode = "gf.resource.catalog.cache_policy_invalid";

    /// <summary>Stable code for invalid resource catalog source metadata.</summary>
    public const string InvalidSourceCode = "gf.resource.catalog.source_invalid";

    /// <summary>Stable code for invalid resource boot-impact metadata.</summary>
    public const string InvalidBootImpactCode = "gf.resource.catalog.boot_impact_invalid";

    /// <summary>Stable code for empty resource-path input.</summary>
    public const string EmptyResourcePathCode = "gf.resource.path.empty";

    /// <summary>Stable code for remote or backend URL-like resource paths.</summary>
    public const string RemoteResourcePathCode = "gf.resource.path.remote_or_backend";

    /// <summary>Stable code for absolute filesystem resource paths.</summary>
    public const string AbsoluteResourcePathCode = "gf.resource.path.absolute";

    /// <summary>Stable code for parent-directory escape resource paths.</summary>
    public const string ParentEscapeResourcePathCode = "gf.resource.path.parent_escape";

    /// <summary>Stable code for user-patch resource paths.</summary>
    public const string UserPatchResourcePathCode = "gf.resource.path.user_patch";

    /// <summary>Stable code for non-res local resource paths.</summary>
    public const string NonResResourcePathCode = "gf.resource.path.non_res";

    /// <summary>Stable code for missing local files when existence checks are enabled.</summary>
    public const string MissingLocalFileCode = "gf.resource.catalog.local_file_missing";

    /// <summary>Stable code for empty expected type labels.</summary>
    public const string EmptyExpectedTypeCode = "gf.resource.catalog.expected_type_empty";

    /// <summary>Stable code for expected type labels that do not match the catalog category.</summary>
    public const string ExpectedTypeMismatchCode = "gf.resource.catalog.expected_type_mismatch";

    private const string ResourcePathPrefix = "res://";

    /// <summary>Validates candidate catalog entry data before immutable entries are constructed.</summary>
    public static ResourceCatalogValidationResult ValidateDefinitions(
        IEnumerable<ResourceCatalogEntryDefinition> definitions,
        ResourceCatalogValidationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        options ??= new ResourceCatalogValidationOptions();

        var validEntries = new List<ResourceCatalogEntry>();
        var diagnostics = new List<ResourceCatalogValidationDiagnostic>();
        var candidates = new List<ValidatedCandidate>();
        var keyCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var duplicateKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var definition in definitions)
        {
            if (definition is null)
            {
                diagnostics.Add(CreateDiagnostic(
                    NullDefinitionCode,
                    "Resource catalog definitions cannot contain null values.",
                    ResourceCatalogBootImpact.CoreRequired,
                    "Remove the null definition before constructing the local resource catalog."));
                continue;
            }

            var candidateDiagnostics = new List<ResourceCatalogValidationDiagnostic>();
            var bootImpact = ValidateBootImpact(definition, candidateDiagnostics);
            var keyValidation = ValidateResourceKey(definition.ResourceKey, bootImpact);
            candidateDiagnostics.AddRange(keyValidation.Diagnostics);
            if (keyValidation.NormalizedValue is not null)
            {
                keyCounts[keyValidation.NormalizedValue] = keyCounts.GetValueOrDefault(keyValidation.NormalizedValue) + 1;
            }

            var category = ValidateEnumField(
                definition.Category,
                MissingCategoryCode,
                InvalidCategoryCode,
                "category",
                definition.ResourceKey,
                bootImpact,
                candidateDiagnostics,
                "Select a supported resource catalog category.");
            var loadMode = ValidateEnumField(
                definition.LoadMode,
                InvalidLoadModeCode,
                InvalidLoadModeCode,
                "load_mode",
                definition.ResourceKey,
                bootImpact,
                candidateDiagnostics,
                "Select Synchronous, Threaded, or DeferredSynchronous.");
            var cachePolicy = ValidateEnumField(
                definition.CachePolicy,
                InvalidCachePolicyCode,
                InvalidCachePolicyCode,
                "cache_policy",
                definition.ResourceKey,
                bootImpact,
                candidateDiagnostics,
                "Select None, SceneTransition, Session, or Permanent.");
            var source = ValidateEnumField(
                definition.Source,
                InvalidSourceCode,
                InvalidSourceCode,
                "source",
                definition.ResourceKey,
                bootImpact,
                candidateDiagnostics,
                "Select BuiltIn, EditorAuthored, or GeneratedConfig.");
            var pathValidation = ValidateLocalResourcePath(definition.Path, keyValidation.NormalizedValue ?? definition.ResourceKey, bootImpact);
            candidateDiagnostics.AddRange(pathValidation.Diagnostics);
            var expectedType = ValidateExpectedType(definition.ExpectedType, category, keyValidation.NormalizedValue ?? definition.ResourceKey, bootImpact, candidateDiagnostics);

            if (pathValidation.NormalizedValue is not null)
            {
                CheckLocalFileIfRequested(pathValidation.NormalizedValue, keyValidation.NormalizedValue ?? definition.ResourceKey, bootImpact, options, candidateDiagnostics);
            }

            diagnostics.AddRange(candidateDiagnostics);
            candidates.Add(new ValidatedCandidate(
                definition,
                bootImpact,
                keyValidation.NormalizedValue,
                category,
                pathValidation.NormalizedValue,
                expectedType,
                loadMode,
                cachePolicy,
                source,
                candidateDiagnostics));
        }

        foreach (var candidate in candidates)
        {
            if (candidate.ResourceKey is not null && keyCounts[candidate.ResourceKey] > 1 && duplicateKeys.Add(candidate.ResourceKey))
            {
                var duplicateDiagnostics = candidates
                    .Where(item => string.Equals(item.ResourceKey, candidate.ResourceKey, StringComparison.Ordinal))
                    .ToArray();
                var bootImpact = duplicateDiagnostics.Any(item => item.BootImpact == ResourceCatalogBootImpact.CoreRequired)
                    ? ResourceCatalogBootImpact.CoreRequired
                    : duplicateDiagnostics.Any(item => item.BootImpact == ResourceCatalogBootImpact.ProjectDefault)
                        ? ResourceCatalogBootImpact.ProjectDefault
                        : ResourceCatalogBootImpact.Optional;

                diagnostics.Add(CreateDiagnostic(
                    DuplicateResourceKeyCode,
                    "Duplicate resource key is not allowed.",
                    bootImpact,
                    "Remove the duplicate entry or assign a unique stable resource key.",
                    Context(candidate.ResourceKey, bootImpact)));
            }
        }

        foreach (var candidate in candidates)
        {
            if (candidate.IsValid && !duplicateKeys.Contains(candidate.ResourceKey!))
            {
                validEntries.Add(new ResourceCatalogEntry(
                    candidate.ResourceKey!,
                    candidate.Category!.Value,
                    candidate.Path!,
                    candidate.ExpectedType!,
                    candidate.LoadMode!.Value,
                    candidate.CachePolicy!.Value,
                    candidate.Source!.Value,
                    candidate.Definition.DiagnosticName,
                    candidate.Definition.DisplayName));
            }
        }

        return new ResourceCatalogValidationResult(validEntries, diagnostics);
    }

    /// <summary>Validates and normalizes a stable resource key.</summary>
    public static ResourceCatalogValueValidationResult ValidateResourceKey(
        string? resourceKey,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.CoreRequired)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return ResourceCatalogValueValidationResult.Failure(CreateDiagnostic(
                EmptyResourceKeyCode,
                "Resource key is required.",
                bootImpact,
                "Provide a non-empty stable resource key such as scene.default.loading."));
        }

        if (!ResourceKey.TryNormalize(resourceKey, out var normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreateDiagnostic(
                MalformedResourceKeyCode,
                "Resource key is malformed.",
                bootImpact,
                "Use lowercase stable ids containing letters, numbers, '.', '_' or '-'.",
                Context(resourceKey.Trim(), bootImpact)));
        }

        return ResourceCatalogValueValidationResult.Success(normalized);
    }

    /// <summary>Validates and normalizes a local catalog-owned resource path.</summary>
    public static ResourceCatalogValueValidationResult ValidateLocalResourcePath(
        string? path,
        string? resourceKey = null,
        ResourceCatalogBootImpact bootImpact = ResourceCatalogBootImpact.CoreRequired)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                EmptyResourcePathCode,
                "Resource path is required.",
                resourceKey,
                path,
                bootImpact,
                "Provide a local res:// resource path owned by the catalog."));
        }

        var normalized = path.Trim().Replace('\\', '/');
        if (IsRemoteUrlLike(normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                RemoteResourcePathCode,
                "Remote or backend URL-like resource paths are not valid local catalog entries.",
                resourceKey,
                normalized,
                bootImpact,
                "Keep remote resource resolution in future resource-version stories, not in this local catalog."));
        }

        if (IsUserPatchPath(normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                UserPatchResourcePathCode,
                "user:// patch paths are not valid local catalog entries.",
                resourceKey,
                normalized,
                bootImpact,
                "Validate and activate patch paths through a future patch catalog boundary."));
        }

        if (IsAbsolutePath(normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                AbsoluteResourcePathCode,
                "Absolute filesystem paths are not valid local resource catalog entries.",
                resourceKey,
                normalized,
                bootImpact,
                "Use a project-local res:// resource path."));
        }

        if (ContainsParentDirectoryEscape(normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                ParentEscapeResourcePathCode,
                "Resource paths cannot contain parent-directory escape segments.",
                resourceKey,
                normalized,
                bootImpact,
                "Use a normalized res:// path that stays inside the project resource tree."));
        }

        if (ContainsUnsupportedScheme(normalized))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                RemoteResourcePathCode,
                "Remote or backend URL-like resource paths are not valid local catalog entries.",
                resourceKey,
                normalized,
                bootImpact,
                "Keep remote resource resolution in future resource-version stories, not in this local catalog."));
        }

        if (!normalized.StartsWith(ResourcePathPrefix, StringComparison.Ordinal))
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                NonResResourcePathCode,
                "Resource catalog paths must use local res:// resources.",
                resourceKey,
                normalized,
                bootImpact,
                "Move this entry to a local res:// resource path or defer it to the correct adapter boundary."));
        }

        if (normalized.Length == ResourcePathPrefix.Length)
        {
            return ResourceCatalogValueValidationResult.Failure(CreatePathDiagnostic(
                EmptyResourcePathCode,
                "Resource path must include a project-local file after res://.",
                resourceKey,
                normalized,
                bootImpact,
                "Provide a local res:// resource file path."));
        }

        return ResourceCatalogValueValidationResult.Success(normalized);
    }

    /// <summary>Returns whether a value is unsafe to echo in diagnostic context.</summary>
    public static bool IsUnsafeDiagnosticContext(string value)
    {
        return IsRemoteUrlLike(value) ||
            ContainsUnsupportedScheme(value) ||
            IsUserPatchPath(value) ||
            IsAbsolutePath(value) ||
            ContainsParentDirectoryEscape(value);
    }

    internal static ResourceCatalogValidationDiagnostic CreateDiagnostic(
        string code,
        string message,
        ResourceCatalogBootImpact bootImpact,
        string actionDescription,
        IReadOnlyDictionary<string, string>? context = null)
    {
        var blocksBoot = bootImpact == ResourceCatalogBootImpact.CoreRequired;
        return new ResourceCatalogValidationDiagnostic(
            code,
            message,
            blocksBoot ? FrameworkDiagnosticSeverity.Error : FrameworkDiagnosticSeverity.Warning,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction("Fix resource catalog entry", actionDescription),
            bootImpact,
            blocksBoot,
            context);
    }

    private static ResourceCatalogBootImpact ValidateBootImpact(
        ResourceCatalogEntryDefinition definition,
        List<ResourceCatalogValidationDiagnostic> diagnostics)
    {
        if (Enum.IsDefined(definition.BootImpact))
        {
            return definition.BootImpact;
        }

        diagnostics.Add(CreateDiagnostic(
            InvalidBootImpactCode,
            "Resource catalog boot-impact metadata is invalid.",
            ResourceCatalogBootImpact.CoreRequired,
            "Select CoreRequired, ProjectDefault, or Optional.",
            Context(definition.ResourceKey, ResourceCatalogBootImpact.CoreRequired, ("boot_impact", definition.BootImpact.ToString()))));
        return ResourceCatalogBootImpact.CoreRequired;
    }

    private static TEnum? ValidateEnumField<TEnum>(
        TEnum? value,
        string missingCode,
        string invalidCode,
        string fieldName,
        string? resourceKey,
        ResourceCatalogBootImpact bootImpact,
        List<ResourceCatalogValidationDiagnostic> diagnostics,
        string actionDescription)
        where TEnum : struct, Enum
    {
        if (value is null)
        {
            diagnostics.Add(CreateDiagnostic(
                missingCode,
                $"Resource catalog {fieldName} metadata is required.",
                bootImpact,
                actionDescription,
                Context(resourceKey, bootImpact)));
            return null;
        }

        if (!Enum.IsDefined(value.Value))
        {
            diagnostics.Add(CreateDiagnostic(
                invalidCode,
                $"Resource catalog {fieldName} metadata is invalid.",
                bootImpact,
                actionDescription,
                Context(resourceKey, bootImpact, (fieldName, value.Value.ToString()))));
            return null;
        }

        return value.Value;
    }

    private static string? ValidateExpectedType(
        string? expectedType,
        ResourceCatalogCategory? category,
        string? resourceKey,
        ResourceCatalogBootImpact bootImpact,
        List<ResourceCatalogValidationDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(expectedType))
        {
            diagnostics.Add(CreateDiagnostic(
                EmptyExpectedTypeCode,
                "Resource catalog expected type label is required.",
                bootImpact,
                "Provide the expected type label declared by the resource boundary.",
                Context(resourceKey, bootImpact)));
            return null;
        }

        var normalized = expectedType.Trim();
        if (category is not null && ExpectedTypesForCategory(category.Value) is { Count: > 0 } requiredTypes &&
            !requiredTypes.Contains(normalized, StringComparer.Ordinal))
        {
            diagnostics.Add(CreateDiagnostic(
                ExpectedTypeMismatchCode,
                "Resource catalog expected type label does not match its category.",
                bootImpact,
                "Align the expected type label with the catalog category.",
                Context(
                    resourceKey,
                    bootImpact,
                    ("category", category.Value.ToString()),
                    ("expected_type", normalized),
                    ("required_expected_type", string.Join("|", requiredTypes)))));
        }

        return normalized;
    }

    private static IReadOnlyList<string> ExpectedTypesForCategory(ResourceCatalogCategory category)
    {
        return category switch
        {
            ResourceCatalogCategory.Scene => [ResourceCatalogEntry.PackedSceneExpectedType],
            ResourceCatalogCategory.Ui => [ResourceCatalogEntry.ControlExpectedType, ResourceCatalogEntry.BytesExpectedType],
            ResourceCatalogCategory.Config => [ResourceCatalogEntry.BytesExpectedType],
            ResourceCatalogCategory.Prefab => [ResourceCatalogEntry.PackedSceneExpectedType],
            _ => []
        };
    }

    private static void CheckLocalFileIfRequested(
        string resourcePath,
        string? resourceKey,
        ResourceCatalogBootImpact bootImpact,
        ResourceCatalogValidationOptions options,
        List<ResourceCatalogValidationDiagnostic> diagnostics)
    {
        if (!options.CheckLocalFiles || string.IsNullOrWhiteSpace(options.ProjectRoot))
        {
            return;
        }

        var projectRoot = Path.GetFullPath(options.ProjectRoot);
        var relativePath = resourcePath[ResourcePathPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        var absolutePath = Path.GetFullPath(Path.Combine(projectRoot, relativePath));
        var rootWithSeparator = projectRoot.EndsWith(Path.DirectorySeparatorChar)
            ? projectRoot
            : projectRoot + Path.DirectorySeparatorChar;

        if (!absolutePath.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            diagnostics.Add(CreatePathDiagnostic(
                ParentEscapeResourcePathCode,
                "Resource paths cannot escape the project root during file existence checks.",
                resourceKey,
                resourcePath,
                bootImpact,
                "Use a normalized res:// path that stays inside the project resource tree."));
            return;
        }

        if (!File.Exists(absolutePath))
        {
            diagnostics.Add(CreatePathDiagnostic(
                MissingLocalFileCode,
                "Resource catalog path does not point to a committed local file.",
                resourceKey,
                resourcePath,
                bootImpact,
                "Create the local file or update the resource catalog path."));
        }
    }

    private static ResourceCatalogValidationDiagnostic CreatePathDiagnostic(
        string code,
        string message,
        string? resourceKey,
        string? path,
        ResourceCatalogBootImpact bootImpact,
        string actionDescription)
    {
        return CreateDiagnostic(
            code,
            message,
            bootImpact,
            actionDescription,
            Context(resourceKey, bootImpact, ("path", path)));
    }

    private static IReadOnlyDictionary<string, string> Context(
        string? resourceKey,
        ResourceCatalogBootImpact bootImpact,
        params (string Key, string? Value)[] values)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["boot_impact"] = bootImpact.ToString()
        };

        if (!string.IsNullOrWhiteSpace(resourceKey))
        {
            context["resource_key"] = resourceKey.Trim();
        }

        foreach (var (key, value) in values)
        {
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
            {
                context[key.Trim()] = value.Trim();
            }
        }

        return context;
    }

    private static bool IsRemoteUrlLike(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsUnsupportedScheme(string value)
    {
        if (value.StartsWith(ResourcePathPrefix, StringComparison.Ordinal))
        {
            return value[ResourcePathPrefix.Length..].Contains("://", StringComparison.Ordinal);
        }

        return value.Contains("://", StringComparison.Ordinal);
    }

    private static bool IsUserPatchPath(string value)
    {
        return value.StartsWith("user://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAbsolutePath(string value)
    {
        return value.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/", StringComparison.Ordinal) ||
            WindowsAbsolutePathPattern().IsMatch(value);
    }

    internal static bool ContainsParentDirectoryEscape(string value)
    {
        return value.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment == "..");
    }

    [GeneratedRegex(@"^[A-Za-z]:[\\/]", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsAbsolutePathPattern();

    private sealed record ValidatedCandidate(
        ResourceCatalogEntryDefinition Definition,
        ResourceCatalogBootImpact BootImpact,
        string? ResourceKey,
        ResourceCatalogCategory? Category,
        string? Path,
        string? ExpectedType,
        ResourceLoadMode? LoadMode,
        ResourceCachePolicy? CachePolicy,
        ResourceCatalogSource? Source,
        IReadOnlyList<ResourceCatalogValidationDiagnostic> Diagnostics)
    {
        public bool IsValid =>
            Diagnostics.Count == 0 &&
            ResourceKey is not null &&
            Category is not null &&
            Path is not null &&
            ExpectedType is not null &&
            LoadMode is not null &&
            CachePolicy is not null &&
            Source is not null;
    }
}
