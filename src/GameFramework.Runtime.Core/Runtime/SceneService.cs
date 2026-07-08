namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# Core scene service that resolves requests without loading or changing Godot scenes.
/// </summary>
public sealed class SceneService : ISceneService
{
    private ISceneKeyResolver? _resolver;
    private IResourceService? _resourceService;
    private ISceneTransitionAdapter? _transitionAdapter;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private int _transitionInProgress;

    /// <summary>Creates a scene service that will resolve ISceneKeyResolver from the framework context.</summary>
    public SceneService()
    {
    }

    /// <summary>Creates a scene service with an explicit resolver.</summary>
    public SceneService(ISceneKeyResolver resolver)
    {
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    /// <summary>Creates a scene service with an explicit resource service.</summary>
    public SceneService(IResourceService resourceService)
    {
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
    }

    /// <summary>Creates a scene service with an explicit resolver and transition adapter.</summary>
    public SceneService(ISceneKeyResolver resolver, ISceneTransitionAdapter transitionAdapter)
        : this(resolver)
    {
        _transitionAdapter = transitionAdapter ?? throw new ArgumentNullException(nameof(transitionAdapter));
    }

    /// <summary>Creates a scene service with an explicit resource service and transition adapter.</summary>
    public SceneService(IResourceService resourceService, ISceneTransitionAdapter transitionAdapter)
        : this(resourceService)
    {
        _transitionAdapter = transitionAdapter ?? throw new ArgumentNullException(nameof(transitionAdapter));
    }

    /// <inheritdoc />
    public string ServiceName => "GF-SCENE";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IResourceService), typeof(ISceneKeyResolver), typeof(ISceneTransitionAdapter), typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public string? ActiveSceneKey { get; private set; }

    /// <inheritdoc />
    public SceneTransitionState State { get; private set; } = SceneTransitionState.Idle;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        if (_resourceService is null && context.Services.TryGet<IResourceService>(out var resourceService))
        {
            _resourceService = resourceService;
        }

        if (_resolver is null && context.Services.TryGet<ISceneKeyResolver>(out var resolver))
        {
            _resolver = resolver;
        }

        if (_transitionAdapter is null && context.Services.TryGet<ISceneTransitionAdapter>(out var transitionAdapter))
        {
            _transitionAdapter = transitionAdapter;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<SceneRequestResult> RequestSceneAsync(
        SceneRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (Volatile.Read(ref _transitionInProgress) != 0)
        {
            return Task.FromResult(RejectTransitionInProgress(request));
        }

        var previousState = State;
        State = SceneTransitionState.Validating;

        if (_resourceService is not null)
        {
            var resourceResolution = _resourceService.Resolve(request.SceneKey);
            if (resourceResolution.Succeeded)
            {
                var sceneValidation = ValidateResourceScene(request, resourceResolution);
                if (sceneValidation is not null)
                {
                    State = SceneTransitionState.Failed;
                    return Task.FromResult(sceneValidation);
                }

                if (_transitionAdapter is null)
                {
                    State = SceneTransitionState.Idle;
                    return Task.FromResult(SceneRequestResult.Resolved(request));
                }

                return RequestTransitionAsync(request, resourceResolution, previousState, cancellationToken);
            }

            var resourceRejected = SceneRequestResult.Rejected(
                request,
                resourceResolution.ErrorCode,
                resourceResolution.Message);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                resourceRejected.ErrorCode!,
                "Scene resource key rejected",
                resourceRejected.Message,
                request,
                new Dictionary<string, string>
                {
                    ["resource_key"] = resourceResolution.ResourceKey,
                    ["resource_status"] = resourceResolution.Status.ToString()
                });

            State = SceneTransitionState.Failed;
            return Task.FromResult(resourceRejected);
        }

        if (_resolver is null)
        {
            var missingResolver = SceneRequestResult.SceneResolverUnavailable(request);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                missingResolver.ErrorCode!,
                "Scene resolver is unavailable",
                missingResolver.Message,
                request);
            State = SceneTransitionState.Failed;
            return Task.FromResult(missingResolver);
        }

        var resolution = _resolver.Resolve(request.SceneKey);
        if (resolution.Succeeded)
        {
            if (_transitionAdapter is null)
            {
                State = SceneTransitionState.Idle;
                return Task.FromResult(SceneRequestResult.Resolved(request));
            }

            return RequestTransitionAsync(request, resolution, previousState, cancellationToken);
        }

        var rejected = SceneRequestResult.Rejected(
            request,
            resolution.ErrorCode,
            resolution.Message);

        SceneRequestDiagnostics.Emit(
            _diagnostics,
            resolution.Diagnostic?.Severity ?? FrameworkDiagnosticSeverity.Warning,
            rejected.ErrorCode!,
            "Scene request rejected",
            rejected.Message,
            request,
            resolution.Diagnostic?.Context,
            resolution.Diagnostic is null
                ? null
                : [resolution.Diagnostic.SuggestedAction]);

        State = SceneTransitionState.Failed;
        return Task.FromResult(rejected);
    }

    private async Task<SceneRequestResult> RequestTransitionAsync(
        SceneRequest request,
        ResourceResolveResult resolution,
        SceneTransitionState previousState,
        CancellationToken cancellationToken)
    {
        if (string.Equals(ActiveSceneKey, resolution.ResourceKey, StringComparison.Ordinal))
        {
            var duplicate = SceneRequestResult.AlreadyActive(request);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                duplicate.ErrorCode!,
                "Scene transition duplicate rejected",
                duplicate.Message,
                request);
            State = SceneTransitionState.Completed;
            return duplicate;
        }

        if (Interlocked.CompareExchange(ref _transitionInProgress, 1, 0) != 0)
        {
            State = previousState;
            return RejectTransitionInProgress(request);
        }

        try
        {
            State = SceneTransitionState.Switching;
            object loadedResource;
            try
            {
                loadedResource = await _resourceService!
                    .LoadAsync<object>(resolution.ResourceKey, null, cancellationToken)
                    ;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                State = SceneTransitionState.Failed;
                throw;
            }
            catch (Exception ex)
            {
                State = SceneTransitionState.Failed;
                var resourceFailed = SceneRequestResult.TransitionFailed(
                    request,
                    "gf.scene.transition.resource_load_failed",
                    "Scene transition failed because GF-RESOURCE could not load the requested scene resource.");
                SceneRequestDiagnostics.Emit(
                    _diagnostics,
                    FrameworkDiagnosticSeverity.Warning,
                    resourceFailed.ErrorCode!,
                    "Scene transition resource load failed",
                    resourceFailed.Message,
                    request,
                    new Dictionary<string, string>
                    {
                        ["resource_key"] = resolution.ResourceKey,
                        ["resource_category"] = resolution.Category?.ToString() ?? string.Empty,
                        ["resource_expected_type"] = resolution.ExpectedType ?? string.Empty,
                        ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                    });
                return resourceFailed;
            }

            var adapterRequest = new SceneTransitionAdapterRequest(request, resolution, loadedResource);
            var adapterResult = await _transitionAdapter!.ChangeSceneAsync(adapterRequest, cancellationToken);

            if (adapterResult.Succeeded)
            {
                ActiveSceneKey = adapterResult.SceneKey;
                State = SceneTransitionState.Completed;
                return SceneRequestResult.TransitionCompleted(
                    request,
                    adapterResult.Message,
                    adapterResult.TransitionClaimed);
            }

            State = SceneTransitionState.Failed;
            var failed = SceneRequestResult.TransitionFailed(
                request,
                adapterResult.ErrorCode,
                adapterResult.Message);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                failed.ErrorCode!,
                "Scene transition adapter failed",
                failed.Message,
                request,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _transitionAdapter.AdapterName,
                    ["resource_key"] = resolution.ResourceKey
                });
            return failed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            State = SceneTransitionState.Failed;
            throw;
        }
        catch (Exception ex)
        {
            State = SceneTransitionState.Failed;
            var failed = SceneRequestResult.TransitionFailed(
                request,
                "gf.scene.transition.exception",
                "Scene transition adapter threw before completing the scene request.");
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                failed.ErrorCode!,
                "Scene transition adapter threw",
                failed.Message,
                request,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _transitionAdapter!.AdapterName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }
        finally
        {
            Interlocked.Exchange(ref _transitionInProgress, 0);
        }
    }

    private async Task<SceneRequestResult> RequestTransitionAsync(
        SceneRequest request,
        SceneKeyResolutionResult resolution,
        SceneTransitionState previousState,
        CancellationToken cancellationToken)
    {
        if (string.Equals(ActiveSceneKey, resolution.SceneKey, StringComparison.Ordinal))
        {
            var duplicate = SceneRequestResult.AlreadyActive(request);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                duplicate.ErrorCode!,
                "Scene transition duplicate rejected",
                duplicate.Message,
                request);
            State = SceneTransitionState.Completed;
            return duplicate;
        }

        if (Interlocked.CompareExchange(ref _transitionInProgress, 1, 0) != 0)
        {
            State = previousState;
            return RejectTransitionInProgress(request);
        }

        try
        {
            State = SceneTransitionState.Switching;
            var adapterRequest = new SceneTransitionAdapterRequest(request, resolution);
            var adapterResult = await _transitionAdapter!.ChangeSceneAsync(adapterRequest, cancellationToken);

            if (adapterResult.Succeeded)
            {
                ActiveSceneKey = adapterResult.SceneKey;
                State = SceneTransitionState.Completed;
                return SceneRequestResult.TransitionCompleted(
                    request,
                    adapterResult.Message,
                    adapterResult.TransitionClaimed);
            }

            State = SceneTransitionState.Failed;
            var failed = SceneRequestResult.TransitionFailed(
                request,
                adapterResult.ErrorCode,
                adapterResult.Message);
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                failed.ErrorCode!,
                "Scene transition adapter failed",
                failed.Message,
                request,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _transitionAdapter.AdapterName,
                    ["scene_resolution_boundary"] = "legacy_scene_key_resolver"
                });
            return failed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            State = SceneTransitionState.Failed;
            throw;
        }
        catch (Exception ex)
        {
            State = SceneTransitionState.Failed;
            var failed = SceneRequestResult.TransitionFailed(
                request,
                "gf.scene.transition.exception",
                "Scene transition adapter threw before completing the scene request.");
            SceneRequestDiagnostics.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                failed.ErrorCode!,
                "Scene transition adapter threw",
                failed.Message,
                request,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _transitionAdapter!.AdapterName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }
        finally
        {
            Interlocked.Exchange(ref _transitionInProgress, 0);
        }
    }

    private SceneRequestResult? ValidateResourceScene(
        SceneRequest request,
        ResourceResolveResult resolution)
    {
        var validSceneCategory = resolution.Category == ResourceCatalogCategory.Scene;
        var validExpectedType = string.Equals(
            resolution.ExpectedType,
            ResourceCatalogEntry.PackedSceneExpectedType,
            StringComparison.Ordinal);

        if (validSceneCategory && validExpectedType)
        {
            return null;
        }

        var typeMismatch = SceneRequestResult.Rejected(
            request,
            "gf.scene.resource.type_mismatch",
            "Scene request resolved to a resource catalog entry that is not a PackedScene scene resource.");
        SceneRequestDiagnostics.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            typeMismatch.ErrorCode!,
            "Scene resource type mismatch",
            typeMismatch.Message,
            request,
            new Dictionary<string, string>
            {
                ["resource_key"] = resolution.ResourceKey,
                ["resource_category"] = resolution.Category?.ToString() ?? string.Empty,
                ["resource_expected_type"] = resolution.ExpectedType ?? string.Empty
            });
        return typeMismatch;
    }

    private SceneRequestResult RejectTransitionInProgress(SceneRequest request)
    {
        var inProgress = SceneRequestResult.TransitionInProgress(request);
        SceneRequestDiagnostics.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            inProgress.ErrorCode!,
            "Scene transition already in progress",
            inProgress.Message,
            request);
        return inProgress;
    }
}
