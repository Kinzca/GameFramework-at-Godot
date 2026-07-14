using System.Diagnostics;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default FairyGUI UIForm adapter behind the Core <see cref="IUiService"/> contract.
/// </summary>
public sealed class FairyGuiUiFormAdapter : IUiService, IDefaultLoadingStatusSink
{
    private readonly object _sync = new();
    private readonly FairyGuiUiFormRegistry _registry;
    private readonly IFairyGuiUiFormSurfaceHost _surfaceHost;
    private readonly Func<Guid> _instanceIdFactory;
    private readonly Dictionary<Guid, UiHandle> _openHandlesById = new();
    private readonly Dictionary<Guid, FairyGuiUiFormDescriptor> _descriptorsByInstanceId = new();
    private readonly List<FairyGuiUiFormLifecycleSnapshot> _lifecycleSnapshots = [];
    private readonly List<DefaultLoadingStatusModel> _loadingStatusHistory = [];
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IResourceService? _resourceService;
    private IEventBus? _eventBus;
    private bool _initialized;

    /// <summary>Creates a FairyGUI UIForm adapter from validated descriptors and a concrete host seam.</summary>
    public FairyGuiUiFormAdapter(
        FairyGuiUiFormRegistry registry,
        IFairyGuiUiFormSurfaceHost surfaceHost,
        Func<Guid>? instanceIdFactory = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _surfaceHost = surfaceHost ?? throw new ArgumentNullException(nameof(surfaceHost));
        _instanceIdFactory = instanceIdFactory ?? Guid.NewGuid;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-FAIRYGUI-UIFORM";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IResourceService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<UiHandle> OpenHandles
    {
        get
        {
            lock (_sync)
            {
                return Array.AsReadOnly(_openHandlesById.Values.OrderBy(handle => handle.InstanceId).ToArray());
            }
        }
    }

    /// <summary>Gets host-owned active FairyGUI UIForm surface count.</summary>
    public int ActiveHostSurfaceCount => _surfaceHost.ActiveSurfaceCount;

    /// <summary>Gets adapter-local lifecycle snapshots in emission order.</summary>
    public IReadOnlyList<FairyGuiUiFormLifecycleSnapshot> LifecycleSnapshots
    {
        get
        {
            lock (_sync)
            {
                return Array.AsReadOnly(_lifecycleSnapshots.ToArray());
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<DefaultLoadingStatusModel> LoadingStatusHistory
    {
        get
        {
            lock (_sync)
            {
                return Array.AsReadOnly(_loadingStatusHistory.ToArray());
            }
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        _resourceService = context.Services.Get<IResourceService>();
        context.Services.TryGet<IEventBus>(out _eventBus);
        lock (_sync)
        {
            _initialized = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        UiHandle[] handles;
        lock (_sync)
        {
            handles = _openHandlesById.Values.ToArray();
            _initialized = false;
        }

        foreach (var handle in handles)
        {
            await CloseFormDuringShutdownAsync(handle, cancellationToken);
        }

        await ShutdownHostBestEffortAsync(cancellationToken);
        lock (_sync)
        {
            _openHandlesById.Clear();
            _descriptorsByInstanceId.Clear();
            _loadingStatusHistory.Clear();
        }
    }

    /// <inheritdoc />
    public async Task<UiOpenResult> OpenAsync(
        string uiKey,
        UiOpenOptions? options,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        cancellationToken.ThrowIfCancellationRequested();
        var requestedLayer = options?.Layer ?? UiLayer.Screen;
        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiOpenResult.InvalidKey(uiKey, requestedLayer, Elapsed(started));
            RecordLifecycle(invalid.UiKey, instanceId: null, invalid.Layer, FairyGuiUiFormLifecycleState.Failed, invalid.ErrorCode, invalid.Message);
            EmitOpenFailure(invalid, "FairyGUI UIForm open rejected", invalid.Message);
            return invalid;
        }

        if (!IsInitialized())
        {
            var notInitialized = UiOpenResult.Failed(
                normalizedKey,
                requestedLayer,
                "gf.ui.fairygui.uiform.adapter_not_initialized",
                "FairyGUI UIForm adapter is not initialized.",
                Elapsed(started));
            RecordLifecycle(normalizedKey, instanceId: null, notInitialized.Layer, FairyGuiUiFormLifecycleState.Failed, notInitialized.ErrorCode, notInitialized.Message);
            EmitOpenFailure(notInitialized, "FairyGUI UIForm adapter is not initialized", notInitialized.Message);
            return notInitialized;
        }

        if (!_registry.TryGet(normalizedKey, out var descriptor))
        {
            var missingDescriptor = UiOpenResult.Failed(
                normalizedKey,
                requestedLayer,
                "gf.ui.fairygui.uiform.unknown_key",
                "FairyGUI UIForm key is not registered.",
                Elapsed(started));
            RecordLifecycle(normalizedKey, instanceId: null, missingDescriptor.Layer, FairyGuiUiFormLifecycleState.Failed, missingDescriptor.ErrorCode, missingDescriptor.Message);
            EmitOpenFailure(missingDescriptor, "FairyGUI UIForm descriptor missing", missingDescriptor.Message);
            return missingDescriptor;
        }

        var resolvedDescriptor = descriptor!;
        var effectiveOptions = options ?? new UiOpenOptions(resolvedDescriptor.Layer);
        if (!effectiveOptions.AllowDuplicate && TryGetOpenHandle(normalizedKey, out var existingHandle))
        {
            var alreadyOpen = UiOpenResult.AlreadyOpen(existingHandle!, Elapsed(started));
            EmitOpenFailure(alreadyOpen, "FairyGUI UIForm already open", alreadyOpen.Message);
            return alreadyOpen;
        }

        var loadedPackage = await LoadPackageAsync(resolvedDescriptor, effectiveOptions.Layer, started, cancellationToken);
        if (!loadedPackage.Succeeded)
        {
            return loadedPackage.Result!;
        }

        UiHandle handle;
        try
        {
            handle = new UiHandle(CreateInstanceId(), normalizedKey, effectiveOptions.Layer);
        }
        catch (Exception ex)
        {
            ReleaseLoadedResourceAfterOpenFailure(resolvedDescriptor.PackageResourceKey);
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.fairygui.uiform.instance_id_failed",
                "FairyGUI UIForm adapter could not create a stable instance id.",
                Elapsed(started));
            RecordLifecycle(normalizedKey, instanceId: null, failed.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm instance id creation failed", failed.Message, ExceptionContext(ex));
            return failed;
        }

        RecordLifecycle(normalizedKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Opening, errorCode: null, "FairyGUI UIForm opening.");
        var surfaceRequest = new FairyGuiUiFormSurfaceRequest(
            handle,
            resolvedDescriptor,
            loadedPackage.Resource!,
            loadedPackage.ResourcePath!,
            effectiveOptions);
        var hostResult = await OpenHostAsync(surfaceRequest, started, cancellationToken);
        if (!hostResult.Succeeded)
        {
            try
            {
                await CloseSurfaceAfterOpenFailureAsync(handle);
            }
            finally
            {
                ReleaseLoadedResourceAfterOpenFailure(resolvedDescriptor.PackageResourceKey);
            }

            return hostResult.Result!;
        }

        if (!TryAddOwnedHandle(handle, resolvedDescriptor))
        {
            try
            {
                await CloseSurfaceAfterOpenFailureAsync(handle);
            }
            finally
            {
                ReleaseLoadedResourceAfterOpenFailure(resolvedDescriptor.PackageResourceKey);
            }

            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.fairygui.uiform.instance_duplicate",
                "FairyGUI UIForm adapter produced a duplicate instance id.",
                Elapsed(started));
            RecordLifecycle(normalizedKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm duplicate instance rejected", failed.Message);
            return failed;
        }

        RecordLifecycle(normalizedKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Opened, errorCode: null, "FairyGUI UIForm opened.");
        var opened = UiOpenResult.Opened(handle, Elapsed(started));
        _eventBus?.Publish(new UiOpenedEvent(handle.UiKey, handle.InstanceId, handle.Layer, opened.Elapsed));
        return opened;
    }

    /// <inheritdoc />
    public async Task<UiCloseResult> CloseAsync(
        UiHandle handle,
        UiCloseOptions? options,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        _ = options;
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetOwnedHandle(handle, out var ownedHandle))
        {
            var unknown = UiCloseResult.UnknownHandle(handle, Elapsed(started));
            RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Failed, unknown.ErrorCode, unknown.Message);
            EmitCloseFailure(unknown, "FairyGUI UIForm close rejected", unknown.Message);
            return unknown;
        }

        RecordLifecycle(ownedHandle!.UiKey, ownedHandle.InstanceId, ownedHandle.Layer, FairyGuiUiFormLifecycleState.Closing, errorCode: null, "FairyGUI UIForm closing.");
        var hostResult = await CloseHostAsync(ownedHandle, started, cancellationToken);
        if (!hostResult.Succeeded)
        {
            return hostResult.Result!;
        }

        RemoveOwnedHandle(ownedHandle);
        RecordLifecycle(ownedHandle.UiKey, ownedHandle.InstanceId, ownedHandle.Layer, FairyGuiUiFormLifecycleState.Closed, errorCode: null, "FairyGUI UIForm closed.");
        var closed = UiCloseResult.Closed(ownedHandle, Elapsed(started));
        _eventBus?.Publish(new UiClosedEvent(closed.UiKey, ownedHandle.InstanceId, ownedHandle.Layer, closed.Elapsed));
        return closed;
    }

    /// <inheritdoc />
    public Task<UiCloseResult> CloseByKeyAsync(
        string uiKey,
        UiCloseOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiCloseResult.InvalidKey(uiKey, TimeSpan.Zero);
            EmitCloseFailure(invalid, "FairyGUI UIForm close rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        if (!TryGetOpenHandle(normalizedKey, out var handle))
        {
            var notOpen = UiCloseResult.NotOpen(normalizedKey, TimeSpan.Zero);
            EmitCloseFailure(notOpen, "FairyGUI UIForm close found no open instance", notOpen.Message);
            return Task.FromResult(notOpen);
        }

        return CloseAsync(handle!, options, cancellationToken);
    }

    /// <inheritdoc />
    public bool IsOpen(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out var normalizedKey) && TryGetOpenHandle(normalizedKey, out _);
    }

    /// <inheritdoc />
    public async Task<DefaultLoadingStatusBindingResult> BindLoadingStatusAsync(
        UiHandle handle,
        DefaultLoadingStatusModel model,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(model);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetOwnedHandle(handle, out var ownedHandle))
        {
            return DefaultLoadingStatusBindingResult.Failed(
                "gf.ui.fairygui.uiform.loading_status_unknown_handle",
                "FairyGUI Loading status binding requires an open adapter-owned handle.");
        }

        if (_surfaceHost is not IFairyGuiTemplateUiFormBindingHost bindingHost)
        {
            return DefaultLoadingStatusBindingResult.Failed(
                "gf.ui.fairygui.uiform.loading_status_binding_unavailable",
                "The selected FairyGUI UIForm host does not expose the generated Loading binding boundary.");
        }

        if (model.ProgressPercent is not { } progressPercent)
        {
            return DefaultLoadingStatusBindingResult.Failed(
                "gf.ui.fairygui.uiform.loading_status_progress_missing",
                "FairyGUI Loading status binding requires an explicit startup-stage progress percentage.");
        }

        FairyGuiTemplateUiFormBindingResult result;
        try
        {
            result = await bindingHost
                .BindLoadingAsync(
                    new FairyGuiTemplateLoadingBindingRequest(
                        ownedHandle!,
                        FrameworkLoadingBinding.TitleTextName,
                        FrameworkLoadingBinding.LoadingTextName,
                        FrameworkLoadingBinding.ProgressBarName,
                        FrameworkLoadingBinding.PercentTextName,
                        model.Title,
                        model.Message,
                        new FairyGuiTemplateLoadingStatus(progressPercent, model.Message)),
                    cancellationToken)
                ;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return DefaultLoadingStatusBindingResult.Failed(
                "gf.ui.fairygui.uiform.loading_status_bind_exception",
                $"FairyGUI Loading status binding threw {ex.GetType().Name}.");
        }

        if (!result.Succeeded)
        {
            return DefaultLoadingStatusBindingResult.Failed(
                result.ErrorCode ?? "gf.ui.fairygui.uiform.loading_status_bind_failed",
                result.Message);
        }

        lock (_sync)
        {
            _loadingStatusHistory.Add(model);
        }

        return DefaultLoadingStatusBindingResult.Bound(result.Message);
    }

    private async Task<PackageLoadOutcome> LoadPackageAsync(
        FairyGuiUiFormDescriptor descriptor,
        UiLayer layer,
        long started,
        CancellationToken cancellationToken)
    {
        RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.LoadingPackage, errorCode: null, "FairyGUI UIForm package loading.");
        var resourceService = _resourceService!;
        var resolution = resourceService.Resolve(descriptor.PackageResourceKey);
        if (!resolution.Succeeded)
        {
            var failed = UiOpenResult.Failed(
                descriptor.UiKey,
                layer,
                resolution.ErrorCode ?? "gf.ui.fairygui.package_unresolved",
                "FairyGUI UIForm package key did not resolve through GF-RESOURCE.",
                Elapsed(started));
            RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm package key did not resolve", failed.Message);
            return PackageLoadOutcome.Failed(failed);
        }

        var validation = ValidatePackageResourceResolution(descriptor, resolution, layer, started);
        if (validation is not null)
        {
            return PackageLoadOutcome.Failed(validation);
        }

        try
        {
            var package = await resourceService
                .LoadAsync<object>(descriptor.PackageResourceKey, new ResourceLoadOptions(reportProgress: true), cancellationToken)
                ;
            return PackageLoadOutcome.Loaded(package, resolution.ResourcePath!);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiOpenResult(
                UiOpenStatus.Canceled,
                descriptor.UiKey,
                handle: null,
                layer,
                "gf.ui.open.canceled",
                "FairyGUI UIForm package load was canceled.",
                Elapsed(started));
            RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.Failed, canceled.ErrorCode, canceled.Message);
            EmitOpenFailure(canceled, "FairyGUI UIForm package load canceled", canceled.Message);
            return PackageLoadOutcome.Failed(canceled);
        }
        catch (Exception ex)
        {
            var failed = UiOpenResult.Failed(
                descriptor.UiKey,
                layer,
                "gf.ui.fairygui.package_load_failed",
                "FairyGUI UIForm package load failed before host open.",
                Elapsed(started));
            RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm package load failed", failed.Message, ExceptionContext(ex));
            return PackageLoadOutcome.Failed(failed);
        }
    }

    private UiOpenResult? ValidatePackageResourceResolution(
        FairyGuiUiFormDescriptor descriptor,
        ResourceResolveResult resolution,
        UiLayer layer,
        long started)
    {
        if (resolution.Category != ResourceCatalogCategory.Ui)
        {
            var failed = UiOpenResult.Failed(
                descriptor.UiKey,
                layer,
                "gf.ui.fairygui.package_category_mismatch",
                "FairyGUI UIForm package key resolved to a non-UI catalog entry.",
                Elapsed(started));
            RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm package category mismatch", failed.Message);
            return failed;
        }

        if (!string.Equals(resolution.ExpectedType, ResourceCatalogEntry.BytesExpectedType, StringComparison.Ordinal))
        {
            var failed = UiOpenResult.Failed(
                descriptor.UiKey,
                layer,
                "gf.ui.fairygui.package_expected_type_mismatch",
                "FairyGUI UIForm package key must resolve to package bytes.",
                Elapsed(started));
            RecordLifecycle(descriptor.UiKey, instanceId: null, layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm package expected type mismatch", failed.Message);
            return failed;
        }

        return null;
    }

    private async Task<OpenHostOutcome> OpenHostAsync(
        FairyGuiUiFormSurfaceRequest request,
        long started,
        CancellationToken cancellationToken)
    {
        FairyGuiUiFormSurfaceResult surfaceResult;
        try
        {
            surfaceResult = await _surfaceHost.OpenAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiOpenResult(
                UiOpenStatus.Canceled,
                request.UiKey,
                handle: null,
                request.Handle.Layer,
                "gf.ui.open.canceled",
                "FairyGUI UIForm host open was canceled.",
                Elapsed(started));
            RecordLifecycle(request.UiKey, request.Handle.InstanceId, request.Handle.Layer, FairyGuiUiFormLifecycleState.Failed, canceled.ErrorCode, canceled.Message);
            EmitOpenFailure(canceled, "FairyGUI UIForm host open canceled", canceled.Message);
            return OpenHostOutcome.Failed(canceled);
        }
        catch (Exception ex)
        {
            var failed = UiOpenResult.Failed(
                request.UiKey,
                request.Handle.Layer,
                "gf.ui.fairygui.host_open_exception",
                "FairyGUI UIForm host threw during open.",
                Elapsed(started));
            RecordLifecycle(request.UiKey, request.Handle.InstanceId, request.Handle.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(failed, "FairyGUI UIForm host threw", failed.Message, ExceptionContext(ex));
            return OpenHostOutcome.Failed(failed);
        }

        if (!surfaceResult.Succeeded)
        {
            var failed = UiOpenResult.Failed(
                request.UiKey,
                request.Handle.Layer,
                surfaceResult.ErrorCode ?? "gf.ui.fairygui.host_open_failed",
                surfaceResult.Message,
                Elapsed(started));
            RecordLifecycle(request.UiKey, request.Handle.InstanceId, request.Handle.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitOpenFailure(
                failed,
                "FairyGUI UIForm host rejected open",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_status"] = surfaceResult.Status.ToString(),
                    ["package_name"] = request.PackageName,
                    ["component_name"] = request.ComponentName,
                    ["binding_type"] = request.GeneratedBindingTypeName ?? "none"
                });
            return OpenHostOutcome.Failed(failed);
        }

        return OpenHostOutcome.Opened();
    }

    private async Task<CloseHostOutcome> CloseHostAsync(
        UiHandle handle,
        long started,
        CancellationToken cancellationToken)
    {
        FairyGuiUiFormSurfaceResult hostResult;
        try
        {
            hostResult = await _surfaceHost.CloseAsync(handle, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiCloseResult(
                UiCloseStatus.Canceled,
                handle.UiKey,
                handle: null,
                "gf.ui.close.canceled",
                "FairyGUI UIForm close was canceled.",
                Elapsed(started));
            RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Failed, canceled.ErrorCode, canceled.Message);
            EmitCloseFailure(canceled, "FairyGUI UIForm close canceled", canceled.Message, layerOverride: handle.Layer);
            return CloseHostOutcome.Failed(canceled);
        }
        catch (Exception ex)
        {
            var failed = FailedCloseResult(
                handle,
                "gf.ui.fairygui.host_close_exception",
                "FairyGUI UIForm host threw during close.",
                Elapsed(started));
            RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitCloseFailure(failed, "FairyGUI UIForm host close threw", failed.Message, ExceptionContext(ex), handle.Layer);
            return CloseHostOutcome.Failed(failed);
        }

        if (!hostResult.Succeeded)
        {
            var failed = FailedCloseResult(
                handle,
                hostResult.ErrorCode ?? "gf.ui.fairygui.host_close_failed",
                hostResult.Message,
                Elapsed(started));
            RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Failed, failed.ErrorCode, failed.Message);
            EmitCloseFailure(
                failed,
                "FairyGUI UIForm host rejected close",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_status"] = hostResult.Status.ToString()
                },
                handle.Layer);
            return CloseHostOutcome.Failed(failed);
        }

        return CloseHostOutcome.Closed();
    }

    private async Task CloseFormDuringShutdownAsync(UiHandle handle, CancellationToken cancellationToken)
    {
        RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Closing, errorCode: null, "FairyGUI UIForm shutdown close started.");
        try
        {
            var hostResult = await _surfaceHost.CloseAsync(handle, cancellationToken);
            if (hostResult.Succeeded)
            {
                _eventBus?.Publish(new UiClosedEvent(handle.UiKey, handle.InstanceId, handle.Layer, TimeSpan.Zero));
            }
            else
            {
                EmitCloseFailure(
                    FailedCloseResult(handle, hostResult.ErrorCode ?? "gf.ui.fairygui.host_close_failed", hostResult.Message, TimeSpan.Zero),
                    "FairyGUI UIForm host rejected shutdown close",
                    hostResult.Message,
                    new Dictionary<string, string> { ["host_status"] = hostResult.Status.ToString() },
                    handle.Layer);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitCloseFailure(
                FailedCloseResult(handle, "gf.ui.fairygui.host_close_exception", "FairyGUI UIForm host threw during shutdown close.", TimeSpan.Zero),
                "FairyGUI UIForm host shutdown close threw",
                "FairyGUI UIForm host threw during shutdown close.",
                ExceptionContext(ex),
                handle.Layer);
        }

        RemoveOwnedHandle(handle);
        RecordLifecycle(handle.UiKey, handle.InstanceId, handle.Layer, FairyGuiUiFormLifecycleState.Disposed, errorCode: null, "FairyGUI UIForm disposed during shutdown.");
    }

    private async Task CloseSurfaceAfterOpenFailureAsync(UiHandle handle)
    {
        try
        {
            await _surfaceHost.CloseAsync(handle, CancellationToken.None);
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                "gf.ui.fairygui.rollback_close_exception",
                "FairyGUI UIForm rollback close threw",
                "FairyGUI UIForm host threw while rolling back a failed open.",
                FrameworkDiagnosticSeverity.Warning,
                handle.UiKey,
                handle.Layer,
                ExceptionContext(ex));
        }
    }

    private async Task ShutdownHostBestEffortAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _surfaceHost.ShutdownAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                "gf.ui.fairygui.host_shutdown_exception",
                "FairyGUI UIForm host shutdown threw",
                "FairyGUI UIForm host threw during best-effort shutdown cleanup.",
                FrameworkDiagnosticSeverity.Warning,
                uiKey: "ui.fairygui",
                layer: UiLayer.Screen,
                extraContext: ExceptionContext(ex));
        }
    }

    private Guid CreateInstanceId()
    {
        var instanceId = _instanceIdFactory();
        if (instanceId == Guid.Empty)
        {
            throw new InvalidOperationException("FairyGUI UIForm adapter instance id factory returned Guid.Empty.");
        }

        return instanceId;
    }

    private bool IsInitialized()
    {
        lock (_sync)
        {
            return _initialized;
        }
    }

    private bool TryGetOpenHandle(string normalizedKey, out UiHandle? handle)
    {
        lock (_sync)
        {
            handle = _openHandlesById.Values.FirstOrDefault(candidate => candidate.UiKey == normalizedKey);
            return handle is not null;
        }
    }

    private bool TryGetOwnedHandle(UiHandle handle, out UiHandle? ownedHandle)
    {
        lock (_sync)
        {
            if (_openHandlesById.TryGetValue(handle.InstanceId, out ownedHandle) &&
                ownedHandle.UiKey == handle.UiKey)
            {
                return true;
            }
        }

        ownedHandle = null;
        return false;
    }

    private bool TryAddOwnedHandle(UiHandle handle, FairyGuiUiFormDescriptor descriptor)
    {
        lock (_sync)
        {
            if (_openHandlesById.ContainsKey(handle.InstanceId))
            {
                return false;
            }

            _openHandlesById.Add(handle.InstanceId, handle);
            _descriptorsByInstanceId.Add(handle.InstanceId, descriptor);
            return true;
        }
    }

    private void RemoveOwnedHandle(UiHandle handle)
    {
        lock (_sync)
        {
            _openHandlesById.Remove(handle.InstanceId);
            _descriptorsByInstanceId.Remove(handle.InstanceId);
        }
    }

    private void ReleaseLoadedResourceAfterOpenFailure(string packageResourceKey)
    {
        _resourceService?.Release(packageResourceKey);
    }

    private void RecordLifecycle(
        string uiKey,
        Guid? instanceId,
        UiLayer layer,
        FairyGuiUiFormLifecycleState state,
        string? errorCode,
        string message)
    {
        lock (_sync)
        {
            _lifecycleSnapshots.Add(new FairyGuiUiFormLifecycleSnapshot(uiKey, instanceId, layer, state, errorCode, message));
        }
    }

    private static UiCloseResult FailedCloseResult(UiHandle handle, string errorCode, string message, TimeSpan elapsed)
    {
        return new UiCloseResult(UiCloseStatus.Failed, handle.UiKey, handle: null, errorCode, message, elapsed);
    }

    private void EmitOpenFailure(
        UiOpenResult result,
        string title,
        string message,
        IReadOnlyDictionary<string, string>? extraContext = null)
    {
        EmitDiagnostic(
            result.ErrorCode ?? "gf.ui.fairygui.open_failed",
            title,
            message,
            FrameworkDiagnosticSeverity.Warning,
            result.UiKey,
            result.Layer,
            extraContext);
        _eventBus?.Publish(new UiOpenFailedEvent(
            result.UiKey,
            result.Layer,
            result.Status,
            result.ErrorCode ?? "gf.ui.fairygui.open_failed",
            result.Message,
            result.Elapsed));
    }

    private void EmitCloseFailure(
        UiCloseResult result,
        string title,
        string message,
        IReadOnlyDictionary<string, string>? extraContext = null,
        UiLayer? layerOverride = null)
    {
        EmitDiagnostic(
            result.ErrorCode ?? "gf.ui.fairygui.close_failed",
            title,
            message,
            FrameworkDiagnosticSeverity.Warning,
            result.UiKey,
            layerOverride ?? result.Handle?.Layer ?? UiLayer.Screen,
            extraContext);
    }

    private void EmitDiagnostic(
        string code,
        string title,
        string message,
        FrameworkDiagnosticSeverity severity,
        string uiKey,
        UiLayer layer,
        IReadOnlyDictionary<string, string>? extraContext)
    {
        var context = new Dictionary<string, string>
        {
            ["ui_key"] = uiKey,
            ["layer"] = layer.ToString(),
            ["service"] = ServiceName,
            ["host_name"] = _surfaceHost.HostName
        };

        if (_registry.TryGet(uiKey, out var descriptor))
        {
            context["package_resource_key"] = descriptor!.PackageResourceKey;
            context["package_name"] = descriptor.PackageName;
            context["component_name"] = descriptor.ComponentName;
            context["binding_type"] = descriptor.GeneratedBindingTypeName ?? "none";
        }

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
            blocksBoot: false,
            context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect FairyGUI UIForm adapter",
                    "Verify the Project Default UIForm registry, GF-RESOURCE package key, host plugin state, and generated binding metadata.",
                    command: null,
                    documentPath: "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-002-fairygui-uiform-adapter-open-close-lifecycle.md")
            ],
            relatedAdrIds: ["ADR-0007", "ADR-0009", "ADR-0005", "ADR-0016"],
            relatedTraceabilityIds:
            [
                "TR-game-concept-004",
                "TR-game-concept-005",
                "TR-game-concept-008",
                "TR-systems-index-007",
                "TR-systems-index-013",
                "TR-systems-index-017",
                "TR-systems-index-021"
            ]);
    }

    private static IReadOnlyDictionary<string, string> ExceptionContext(Exception ex)
    {
        return new Dictionary<string, string>
        {
            ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
        };
    }

    private static TimeSpan Elapsed(long started)
    {
        return Stopwatch.GetElapsedTime(started);
    }

    private sealed record PackageLoadOutcome(bool Succeeded, object? Resource, string? ResourcePath, UiOpenResult? Result)
    {
        public static PackageLoadOutcome Loaded(object resource, string resourcePath)
        {
            return new PackageLoadOutcome(true, resource, resourcePath, Result: null);
        }

        public static PackageLoadOutcome Failed(UiOpenResult result)
        {
            return new PackageLoadOutcome(false, Resource: null, ResourcePath: null, result);
        }
    }

    private sealed record OpenHostOutcome(bool Succeeded, UiOpenResult? Result)
    {
        public static OpenHostOutcome Opened()
        {
            return new OpenHostOutcome(true, Result: null);
        }

        public static OpenHostOutcome Failed(UiOpenResult result)
        {
            return new OpenHostOutcome(false, result);
        }
    }

    private sealed record CloseHostOutcome(bool Succeeded, UiCloseResult? Result)
    {
        public static CloseHostOutcome Closed()
        {
            return new CloseHostOutcome(true, Result: null);
        }

        public static CloseHostOutcome Failed(UiCloseResult result)
        {
            return new CloseHostOutcome(false, result);
        }
    }
}
