using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned resource service for stable key resolution, adapter-backed loading, and framework-owned cache references.
/// </summary>
public sealed class ResourceService : IResourceService
{
    private readonly object _sync = new();
    private readonly IReadOnlyList<ResourceCatalogEntryDefinition>? _catalogDefinitions;
    private readonly ResourceCatalogValidationOptions? _validationOptions;
    private readonly bool _adapterExplicitlyConfigured;
    private readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _releasedKeys = new(StringComparer.Ordinal);
    private readonly HashSet<string> _notOwnedKeys = new(StringComparer.Ordinal);
    private ResourceCatalog _catalog;
    private IResourceLoadAdapter _adapter;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private bool _initialized;

    /// <summary>Creates a resource service with the default local baseline catalog.</summary>
    public ResourceService()
        : this(ResourceCatalog.CreateDefault())
    {
    }

    /// <summary>Creates a resource service from an immutable catalog.</summary>
    public ResourceService(ResourceCatalog catalog, IResourceLoadAdapter? adapter = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _adapter = adapter ?? new LocalResourceLoadAdapter();
        _adapterExplicitlyConfigured = adapter is not null;
    }

    /// <summary>Creates a resource service from validated catalog candidate definitions.</summary>
    public ResourceService(
        IEnumerable<ResourceCatalogEntryDefinition> catalogDefinitions,
        ResourceCatalogValidationOptions? validationOptions = null,
        IResourceLoadAdapter? adapter = null)
    {
        ArgumentNullException.ThrowIfNull(catalogDefinitions);
        var definitions = catalogDefinitions.ToArray();
        if (definitions.Any(definition => definition is null))
        {
            throw new ArgumentException("Resource catalog definitions cannot contain null values.", nameof(catalogDefinitions));
        }

        _catalogDefinitions = Array.AsReadOnly(definitions);
        _validationOptions = validationOptions;
        _catalog = new ResourceCatalog([]);
        _adapter = adapter ?? new LocalResourceLoadAdapter();
        _adapterExplicitlyConfigured = adapter is not null;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-RESOURCE";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IResourceLoadAdapter)];

    /// <summary>Gets whether the service completed lifecycle initialization.</summary>
    public bool IsInitialized
    {
        get
        {
            lock (_sync)
            {
                return _initialized;
            }
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        if (!_adapterExplicitlyConfigured && context.Services.TryGet<IResourceLoadAdapter>(out var registeredAdapter))
        {
            _adapter = registeredAdapter;
        }

        ValidateCatalogForBoot(context.Diagnostics);

        lock (_sync)
        {
            _initialized = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            _cache.Clear();
            _releasedKeys.Clear();
            _notOwnedKeys.Clear();
            _initialized = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public ResourceResolveResult Resolve(string resourceKey)
    {
        return _catalog.Resolve(resourceKey);
    }

    /// <inheritdoc />
    public T Load<T>(string resourceKey, ResourceLoadOptions? options = null)
        where T : class
    {
        var entry = ResolveRequiredEntry(resourceKey);
        if (entry.LoadMode != ResourceLoadMode.Synchronous)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.resource.load.sync_disallowed",
                "Synchronous resource load is not allowed",
                "The requested resource key is not cataloged for synchronous loading.",
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["requested_api"] = "Load",
                    ["allowed_load_mode"] = entry.LoadMode.ToString()
                });
            throw new InvalidOperationException("Synchronous resource load is not allowed for key: " + entry.ResourceKey);
        }

        var effectiveOptions = options ?? new ResourceLoadOptions();
        if (effectiveOptions.LoadMode.HasValue && effectiveOptions.LoadMode.Value != ResourceLoadMode.Synchronous)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.resource.load.sync_disallowed",
                "Synchronous resource load is not allowed",
                "The caller requested a non-synchronous load mode through the synchronous load API.",
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["requested_api"] = "Load",
                    ["requested_load_mode"] = effectiveOptions.LoadMode.Value.ToString()
                });
            throw new InvalidOperationException("Synchronous load API requires a synchronous effective load mode for key: " + entry.ResourceKey);
        }

        return LoadResolvedAsync<T>(entry, effectiveOptions, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public Task<T> LoadAsync<T>(
        string resourceKey,
        ResourceLoadOptions? options,
        CancellationToken cancellationToken)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entry = ResolveRequiredEntry(resourceKey);
        return LoadResolvedAsync<T>(entry, options ?? new ResourceLoadOptions(), cancellationToken);
    }

    /// <inheritdoc />
    public bool TryGetCached<T>(string resourceKey, [MaybeNullWhen(false)] out T resource)
        where T : class
    {
        var lookup = InspectCache<T>(resourceKey);
        if (lookup.Status == ResourceCacheLookupStatus.Hit &&
            ResourceKey.TryNormalize(resourceKey, out var normalizedKey))
        {
            lock (_sync)
            {
                if (_cache.TryGetValue(normalizedKey, out var cacheEntry) && cacheEntry.Resource is T typed)
                {
                    resource = typed;
                    return true;
                }
            }
        }

        if (lookup.Status == ResourceCacheLookupStatus.TypeMismatch && _catalog.TryGet(resourceKey, out var entry))
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                lookup.ErrorCode!,
                "Cached resource type mismatch",
                lookup.Message,
                entry!,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["requested_type"] = FormatType(typeof(T))
                });
        }

        resource = null;
        return false;
    }

    /// <inheritdoc />
    public ResourceCacheLookupResult InspectCache(string resourceKey)
    {
        return InspectCacheCore(resourceKey, requestedType: null);
    }

    /// <inheritdoc />
    public ResourceCacheLookupResult InspectCache<T>(string resourceKey)
        where T : class
    {
        return InspectCacheCore(resourceKey, typeof(T));
    }

    /// <inheritdoc />
    public ResourceReleaseResult Release(string resourceKey)
    {
        if (!ResourceKey.TryNormalize(resourceKey, out var normalizedKey))
        {
            var invalid = ResourceReleaseResult.Invalid(resourceKey);
            EmitKeyDiagnostic(invalid.ErrorCode!, "Resource release rejected", invalid.Message, normalizedKey: invalid.ResourceKey);
            return invalid;
        }

        if (!_catalog.TryGet(normalizedKey, out var entry))
        {
            var unknown = ResourceReleaseResult.Unknown(normalizedKey);
            EmitKeyDiagnostic(unknown.ErrorCode!, "Resource release rejected", unknown.Message, normalizedKey: unknown.ResourceKey);
            return unknown;
        }

        ResourceReleaseResult? notCached = null;
        lock (_sync)
        {
            if (!_cache.TryGetValue(normalizedKey, out var cacheEntry))
            {
                notCached = ResourceReleaseResult.NotCached(normalizedKey);
            }
            else if (cacheEntry.CachePolicy == ResourceCachePolicy.Permanent)
            {
                return ResourceReleaseResult.PermanentRetained(normalizedKey);
            }
            else
            {
                _cache.Remove(normalizedKey);
                _releasedKeys.Add(normalizedKey);
                _notOwnedKeys.Remove(normalizedKey);
            }
        }

        if (notCached is not null)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.resource.release.not_cached",
                "Resource release found no framework-owned cache entry",
                notCached.Message,
                entry!,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["cache_state"] = ResourceReleaseStatus.NotCached.ToString()
                });
            return notCached;
        }

        return ResourceReleaseResult.Released(normalizedKey);
    }

    private async Task<T> LoadResolvedAsync<T>(
        ResourceCatalogEntry entry,
        ResourceLoadOptions options,
        CancellationToken cancellationToken)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cached = InspectCacheCore(entry.ResourceKey, typeof(T));
        if (cached.Status == ResourceCacheLookupStatus.Hit)
        {
            lock (_sync)
            {
                return (T)_cache[entry.ResourceKey].Resource;
            }
        }

        if (cached.Status == ResourceCacheLookupStatus.TypeMismatch)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                cached.ErrorCode!,
                "Cached resource type mismatch",
                cached.Message,
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["requested_type"] = FormatType(typeof(T))
                });
            throw new InvalidOperationException("Cached resource type mismatch for key: " + entry.ResourceKey);
        }

        var request = new ResourceLoadAdapterRequest(entry, options);
        ResourceLoadAdapterResult adapterResult;
        try
        {
            adapterResult = await _adapter.LoadAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.resource.load.adapter_exception",
                "Resource load adapter threw",
                "The resource load adapter threw before returning a plain load result.",
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            throw new InvalidOperationException("Resource load adapter threw for key: " + entry.ResourceKey, ex);
        }

        if (!adapterResult.Succeeded)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                adapterResult.ErrorCode ?? "gf.resource.load.failed",
                "Resource load adapter failed",
                adapterResult.Message,
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["adapter_status"] = adapterResult.Status.ToString()
                });
            throw new InvalidOperationException("Resource load failed for key: " + entry.ResourceKey);
        }

        if (adapterResult.Resource is not T typed)
        {
            EmitResourceDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.resource.load.type_mismatch",
                "Loaded resource type mismatch",
                "The adapter produced a resource object that does not match the requested type.",
                entry,
                blocksBoot: false,
                extraContext: new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["requested_type"] = FormatType(typeof(T)),
                    ["actual_type"] = adapterResult.Resource?.GetType().FullName ?? "null"
                });
            throw new InvalidOperationException("Loaded resource type mismatch for key: " + entry.ResourceKey);
        }

        RetainIfOwned(entry, request.CachePolicy, request.LoadMode, typed);
        return typed;
    }

    private void RetainIfOwned(
        ResourceCatalogEntry entry,
        ResourceCachePolicy cachePolicy,
        ResourceLoadMode loadMode,
        object resource)
    {
        lock (_sync)
        {
            if (cachePolicy == ResourceCachePolicy.None)
            {
                _notOwnedKeys.Add(entry.ResourceKey);
                _releasedKeys.Remove(entry.ResourceKey);
                _cache.Remove(entry.ResourceKey);
                return;
            }

            _cache[entry.ResourceKey] = new CacheEntry(resource, cachePolicy, loadMode);
            _releasedKeys.Remove(entry.ResourceKey);
            _notOwnedKeys.Remove(entry.ResourceKey);
        }
    }

    private ResourceCatalogEntry ResolveRequiredEntry(string resourceKey)
    {
        var resolution = _catalog.Resolve(resourceKey);
        if (resolution.Succeeded && _catalog.TryGet(resolution.ResourceKey, out var entry))
        {
            return entry!;
        }

        EmitKeyDiagnostic(
            resolution.ErrorCode ?? "gf.resource.key.invalid",
            "Resource key resolution failed",
            resolution.Message,
            resolution.ResourceKey);
        throw new InvalidOperationException("Resource key resolution failed: " + (resolution.ErrorCode ?? "gf.resource.key.invalid"));
    }

    private ResourceCacheLookupResult InspectCacheCore(string resourceKey, Type? requestedType)
    {
        if (!ResourceKey.TryNormalize(resourceKey, out var normalizedKey))
        {
            return ResourceCacheLookupResult.Invalid(resourceKey);
        }

        if (!_catalog.TryGet(normalizedKey, out var entry))
        {
            return ResourceCacheLookupResult.Unknown(normalizedKey);
        }

        lock (_sync)
        {
            if (_cache.TryGetValue(normalizedKey, out var cacheEntry))
            {
                return requestedType is not null && !requestedType.IsInstanceOfType(cacheEntry.Resource)
                    ? ResourceCacheLookupResult.TypeMismatch(entry!)
                    : ResourceCacheLookupResult.Hit(entry!);
            }

            if (_releasedKeys.Contains(normalizedKey))
            {
                return ResourceCacheLookupResult.Released(entry!);
            }

            if (_notOwnedKeys.Contains(normalizedKey))
            {
                return ResourceCacheLookupResult.NotOwned(entry!);
            }
        }

        return ResourceCacheLookupResult.Miss(entry!);
    }

    private void ValidateCatalogForBoot(IFrameworkDiagnostics diagnostics)
    {
        var definitions = _catalogDefinitions ?? _catalog.Entries.Select(ToDefinition).ToArray();
        var result = ResourceCatalog.ValidateDefinitions(definitions, _validationOptions);
        foreach (var diagnostic in result.Diagnostics)
        {
            EmitCatalogDiagnostic(diagnostics, diagnostic);
        }

        if (result.BlocksCoreBoot)
        {
            throw new InvalidOperationException(
                "Required GF-RESOURCE catalog validation failed: " +
                string.Join(", ", result.Diagnostics.Where(diagnostic => diagnostic.BlocksBoot).Select(diagnostic => diagnostic.Code)));
        }

        if (_catalogDefinitions is not null || result.Diagnostics.Count > 0)
        {
            _catalog = new ResourceCatalog(result.ValidEntries);
        }
    }

    private static ResourceCatalogEntryDefinition ToDefinition(ResourceCatalogEntry entry)
    {
        return new ResourceCatalogEntryDefinition(
            entry.ResourceKey,
            entry.Category,
            entry.Path,
            entry.ExpectedType,
            entry.LoadMode,
            entry.CachePolicy,
            entry.Source,
            ResourceCatalogBootImpact.CoreRequired,
            entry.DiagnosticName,
            entry.DisplayName);
    }

    private static void EmitCatalogDiagnostic(
        IFrameworkDiagnostics diagnostics,
        ResourceCatalogValidationDiagnostic diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            "Resource catalog validation failed",
            diagnostic.Message,
            diagnostic.BlocksBoot,
            diagnostic.Context,
            [diagnostic.SuggestedAction],
            diagnostic.RelatedAdrIds,
            diagnostic.RelatedTraceabilityIds,
            diagnostic.Audience);
    }

    private void EmitKeyDiagnostic(
        string code,
        string title,
        string message,
        string normalizedKey)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["resource_key"] = normalizedKey
            },
            actions: ResourceDiagnosticActions(),
            relatedAdrIds: ["ADR-0007", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-007", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitResourceDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        ResourceCatalogEntry entry,
        bool blocksBoot,
        IReadOnlyDictionary<string, string>? extraContext = null)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["resource_key"] = entry.ResourceKey,
            ["category"] = entry.Category.ToString(),
            ["expected_type"] = entry.ExpectedType,
            ["load_mode"] = entry.LoadMode.ToString(),
            ["cache_policy"] = entry.CachePolicy.ToString(),
            ["source"] = entry.Source.ToString()
        };

        if (extraContext is not null)
        {
            foreach (var pair in extraContext)
            {
                context[pair.Key] = pair.Value;
            }
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot,
            context,
            ResourceDiagnosticActions(),
            ["ADR-0007", "ADR-0016"],
            ["TR-systems-index-007", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> ResourceDiagnosticActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect resource catalog",
                "Verify the resource key, catalog load mode, cache policy, and adapter registration before retrying the load or release operation.",
                command: null,
                documentPath: "ccgs-data/project-docs/architecture/adr-0007-resource-and-scene-loading-strategy.md")
        ];
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }

    private sealed record CacheEntry(object Resource, ResourceCachePolicy CachePolicy, ResourceLoadMode LoadMode);
}
