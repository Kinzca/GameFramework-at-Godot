using System.Diagnostics;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default UI adapter that opens and binds the Godot-native Loading UI by stable resource key.
/// </summary>
public sealed class GodotLoadingUiAdapter : IUiService, IDefaultLoadingStatusSink
{
    /// <summary>Default Loading UI resource key used by Project Default.</summary>
    public const string DefaultLoadingUiKey = "ui.default.loading";

    private readonly object _sync = new();
    private readonly IGodotLoadingUiSurfaceHost _surfaceHost;
    private readonly Func<Guid> _instanceIdFactory;
    private readonly string _loadingUiKey;
    private readonly Dictionary<Guid, UiHandle> _openHandlesById = new();
    private readonly Dictionary<Guid, GodotLoadingUiStatusSnapshot> _lastStatusById = new();
    private readonly List<DefaultLoadingStatusModel> _loadingStatusHistory = [];
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IResourceService? _resourceService;
    private IEventBus? _eventBus;
    private bool _initialized;

    /// <summary>Creates a Loading UI adapter with an adapter-local Godot surface host.</summary>
    public GodotLoadingUiAdapter(
        IGodotLoadingUiSurfaceHost surfaceHost,
        string loadingUiKey = DefaultLoadingUiKey,
        Func<Guid>? instanceIdFactory = null)
    {
        _surfaceHost = surfaceHost ?? throw new ArgumentNullException(nameof(surfaceHost));
        _loadingUiKey = UiKey.Require(loadingUiKey);
        _instanceIdFactory = instanceIdFactory ?? Guid.NewGuid;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-DEFAULT-UI";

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

    /// <summary>Gets the adapter-owned active UI/signal connection count reported by the host.</summary>
    public int ActiveHostConnectionCount => _surfaceHost.ActiveConnectionCount;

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

        UiHandle[] openHandles;
        lock (_sync)
        {
            openHandles = _openHandlesById.Values.ToArray();
            _initialized = false;
        }

        foreach (var handle in openHandles)
        {
            await CloseSurfaceDuringShutdownAsync(handle, cancellationToken).ConfigureAwait(false);
        }

        await ShutdownHostBestEffortAsync(cancellationToken).ConfigureAwait(false);
        lock (_sync)
        {
            _openHandlesById.Clear();
            _lastStatusById.Clear();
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
        var effectiveOptions = options ?? new UiOpenOptions(UiLayer.Loading);
        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiOpenResult.InvalidKey(uiKey, effectiveOptions.Layer, Elapsed(started));
            EmitOpenFailure(invalid, "Loading UI open rejected", invalid.Message);
            return invalid;
        }

        if (!IsInitialized())
        {
            var notInitialized = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.adapter.not_initialized",
                "Godot Loading UI adapter is not initialized.",
                Elapsed(started));
            EmitOpenFailure(notInitialized, "Loading UI adapter is not initialized", notInitialized.Message);
            return notInitialized;
        }

        if (!effectiveOptions.AllowDuplicate && TryGetOpenHandle(normalizedKey, out var existingHandle))
        {
            var alreadyOpen = UiOpenResult.AlreadyOpen(existingHandle!, Elapsed(started));
            EmitOpenFailure(alreadyOpen, "Loading UI already open", alreadyOpen.Message);
            return alreadyOpen;
        }

        var resourceService = _resourceService!;
        var resolution = resourceService.Resolve(normalizedKey);
        if (!resolution.Succeeded)
        {
            var unresolved = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                resolution.ErrorCode ?? "gf.ui.loading.resource_unresolved",
                "Loading UI resource key did not resolve through GF-RESOURCE.",
                Elapsed(started));
            EmitOpenFailure(unresolved, "Loading UI resource key did not resolve", unresolved.Message);
            return unresolved;
        }

        if (resolution.Category != ResourceCatalogCategory.Ui)
        {
            var wrongCategory = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.loading.resource_category_mismatch",
                "Loading UI resource key resolved to a non-UI catalog entry.",
                Elapsed(started));
            EmitOpenFailure(wrongCategory, "Loading UI resource category mismatch", wrongCategory.Message);
            return wrongCategory;
        }

        object loadedResource;
        try
        {
            loadedResource = await resourceService
                .LoadAsync<object>(normalizedKey, new ResourceLoadOptions(reportProgress: true), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiOpenResult(
                UiOpenStatus.Canceled,
                normalizedKey,
                handle: null,
                effectiveOptions.Layer,
                "gf.ui.open.canceled",
                "Loading UI open was canceled.",
                Elapsed(started));
            EmitOpenFailure(canceled, "Loading UI open canceled", canceled.Message);
            return canceled;
        }
        catch (Exception ex)
        {
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.loading.resource_load_failed",
                "Loading UI resource load failed before a UI surface could open.",
                Elapsed(started));
            EmitOpenFailure(
                failed,
                "Loading UI resource load failed",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }

        UiHandle handle;
        try
        {
            handle = new UiHandle(CreateInstanceId(), normalizedKey, effectiveOptions.Layer);
        }
        catch (Exception ex)
        {
            ReleaseLoadedResourceAfterOpenFailure(normalizedKey);
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.loading.instance_id_failed",
                "Loading UI adapter could not create a stable instance id.",
                Elapsed(started));
            EmitOpenFailure(
                failed,
                "Loading UI instance id creation failed",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }

        GodotLoadingUiSurfaceResult hostResult;
        try
        {
            hostResult = await _surfaceHost.OpenAsync(handle, loadedResource, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ReleaseLoadedResourceAfterOpenFailure(normalizedKey);
            var canceled = new UiOpenResult(
                UiOpenStatus.Canceled,
                normalizedKey,
                handle: null,
                effectiveOptions.Layer,
                "gf.ui.open.canceled",
                "Loading UI host open was canceled.",
                Elapsed(started));
            EmitOpenFailure(canceled, "Loading UI host open canceled", canceled.Message);
            return canceled;
        }
        catch (Exception ex)
        {
            ReleaseLoadedResourceAfterOpenFailure(normalizedKey);
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.loading.host_exception",
                "Loading UI host threw before returning a plain result.",
                Elapsed(started));
            EmitOpenFailure(
                failed,
                "Loading UI host threw",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }

        if (!hostResult.Succeeded)
        {
            ReleaseLoadedResourceAfterOpenFailure(normalizedKey);
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                hostResult.ErrorCode ?? "gf.ui.loading.host_failed",
                hostResult.Message,
                Elapsed(started));
            EmitOpenFailure(
                failed,
                "Loading UI host rejected open",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["host_status"] = hostResult.Status.ToString()
                });
            return failed;
        }

        if (!TryAddOwnedHandle(handle))
        {
            await CloseSurfaceAfterOwnershipFailureAsync(handle, cancellationToken).ConfigureAwait(false);
            ReleaseLoadedResourceAfterOpenFailure(normalizedKey);
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.loading.instance_duplicate",
                "Loading UI adapter produced a duplicate instance id.",
                Elapsed(started));
            EmitOpenFailure(failed, "Loading UI duplicate instance rejected", failed.Message);
            return failed;
        }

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
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);
        _ = options;

        if (!TryGetOwnedHandle(handle, out var ownedHandle))
        {
            var unknown = UiCloseResult.UnknownHandle(handle, Elapsed(started));
            EmitCloseFailure(unknown, "Loading UI close rejected", unknown.Message);
            return unknown;
        }

        GodotLoadingUiSurfaceResult hostResult;
        try
        {
            hostResult = await _surfaceHost.CloseAsync(ownedHandle!, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiCloseResult(
                UiCloseStatus.Canceled,
                handle.UiKey,
                handle: null,
                "gf.ui.close.canceled",
                "Loading UI close was canceled.",
                Elapsed(started));
            EmitCloseFailure(canceled, "Loading UI close canceled", canceled.Message);
            return canceled;
        }
        catch (Exception ex)
        {
            var failed = new UiCloseResult(
                UiCloseStatus.Failed,
                ownedHandle!.UiKey,
                handle: null,
                "gf.ui.loading.host_close_exception",
                "Loading UI host threw during close.",
                Elapsed(started));
            EmitCloseFailure(
                failed,
                "Loading UI host close threw",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }

        if (!hostResult.Succeeded)
        {
            var failed = new UiCloseResult(
                UiCloseStatus.Failed,
                ownedHandle!.UiKey,
                handle: null,
                hostResult.ErrorCode ?? "gf.ui.loading.host_close_failed",
                hostResult.Message,
                Elapsed(started));
            EmitCloseFailure(
                failed,
                "Loading UI host rejected close",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["host_status"] = hostResult.Status.ToString()
                });
            return failed;
        }

        RemoveOwnedHandle(ownedHandle!);
        var closed = UiCloseResult.Closed(ownedHandle!, Elapsed(started));
        _eventBus?.Publish(new UiClosedEvent(closed.UiKey, ownedHandle!.InstanceId, ownedHandle.Layer, closed.Elapsed));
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
            EmitCloseFailure(invalid, "Loading UI close rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        if (!TryGetOpenHandle(normalizedKey, out var handle))
        {
            var notOpen = UiCloseResult.NotOpen(normalizedKey, TimeSpan.Zero);
            EmitCloseFailure(notOpen, "Loading UI close found no open instance", notOpen.Message);
            return Task.FromResult(notOpen);
        }

        return CloseAsync(handle!, options, cancellationToken);
    }

    /// <inheritdoc />
    public bool IsOpen(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out var normalizedKey) && TryGetOpenHandle(normalizedKey, out _);
    }

    /// <summary>Binds a Project Default status model to an open Loading UI handle.</summary>
    public async Task<GodotLoadingUiStatusBindingResult> BindStatusAsync(
        UiHandle handle,
        DefaultLoadingStatusModel model,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(model);

        if (!TryGetOwnedHandle(handle, out var ownedHandle))
        {
            var unknown = GodotLoadingUiStatusBindingResult.UnknownHandle(handle);
            EmitStatusFailure(unknown, "Loading UI status binding rejected", unknown.Message);
            return unknown;
        }

        var snapshot = GodotLoadingUiStatusSnapshot.FromModel(ownedHandle!, model);
        GodotLoadingUiSurfaceResult hostResult;
        try
        {
            hostResult = await _surfaceHost.BindStatusAsync(ownedHandle!, snapshot, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var failed = GodotLoadingUiStatusBindingResult.Failed(
                ownedHandle!,
                "gf.ui.loading.status_bind_exception",
                "Loading UI host threw during status binding.");
            EmitStatusFailure(
                failed,
                "Loading UI status host threw",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failed;
        }

        if (!hostResult.Succeeded)
        {
            var failed = GodotLoadingUiStatusBindingResult.Failed(
                ownedHandle!,
                hostResult.ErrorCode ?? "gf.ui.loading.status_bind_failed",
                hostResult.Message);
            EmitStatusFailure(
                failed,
                "Loading UI status host rejected binding",
                failed.Message,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["host_status"] = hostResult.Status.ToString()
                });
            return failed;
        }

        lock (_sync)
        {
            _lastStatusById[ownedHandle!.InstanceId] = snapshot;
        }

        return GodotLoadingUiStatusBindingResult.Bound(snapshot);
    }

    /// <inheritdoc />
    public async Task<DefaultLoadingStatusBindingResult> BindLoadingStatusAsync(
        UiHandle handle,
        DefaultLoadingStatusModel model,
        CancellationToken cancellationToken)
    {
        var result = await BindStatusAsync(handle, model, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return DefaultLoadingStatusBindingResult.Failed(
                result.ErrorCode ?? "gf.ui.loading.status_bind_failed",
                result.Message);
        }

        lock (_sync)
        {
            _loadingStatusHistory.Add(model);
        }

        return DefaultLoadingStatusBindingResult.Bound(result.Message);
    }

    /// <summary>Attempts to get the last plain status snapshot bound to a Loading UI handle.</summary>
    public bool TryGetStatusSnapshot(UiHandle handle, out GodotLoadingUiStatusSnapshot? snapshot)
    {
        ArgumentNullException.ThrowIfNull(handle);
        lock (_sync)
        {
            return _lastStatusById.TryGetValue(handle.InstanceId, out snapshot);
        }
    }

    private Guid CreateInstanceId()
    {
        var instanceId = _instanceIdFactory();
        if (instanceId == Guid.Empty)
        {
            throw new InvalidOperationException("Loading UI adapter instance id factory returned Guid.Empty.");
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

    private bool TryAddOwnedHandle(UiHandle handle)
    {
        lock (_sync)
        {
            if (_openHandlesById.ContainsKey(handle.InstanceId))
            {
                return false;
            }

            _openHandlesById.Add(handle.InstanceId, handle);
            return true;
        }
    }

    private void RemoveOwnedHandle(UiHandle handle)
    {
        lock (_sync)
        {
            _openHandlesById.Remove(handle.InstanceId);
            _lastStatusById.Remove(handle.InstanceId);
        }
    }

    private async Task CloseSurfaceDuringShutdownAsync(UiHandle handle, CancellationToken cancellationToken)
    {
        try
        {
            var hostResult = await _surfaceHost.CloseAsync(handle, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                EmitCloseFailure(
                    FailedCloseResult(handle, hostResult.ErrorCode ?? "gf.ui.loading.host_close_failed", hostResult.Message, TimeSpan.Zero),
                    "Loading UI host rejected shutdown close",
                    hostResult.Message,
                    new Dictionary<string, string>
                    {
                        ["host_name"] = _surfaceHost.HostName,
                        ["host_status"] = hostResult.Status.ToString()
                    });
                return;
            }

            RemoveOwnedHandle(handle);
            _eventBus?.Publish(new UiClosedEvent(handle.UiKey, handle.InstanceId, handle.Layer, TimeSpan.Zero));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitCloseFailure(
                FailedCloseResult(
                    handle,
                    "gf.ui.loading.host_close_exception",
                    "Loading UI host threw during shutdown close.",
                    TimeSpan.Zero),
                "Loading UI host shutdown close threw",
                "Loading UI host threw during shutdown close.",
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
        }
    }

    private async Task CloseSurfaceAfterOwnershipFailureAsync(UiHandle handle, CancellationToken cancellationToken)
    {
        try
        {
            var hostResult = await _surfaceHost.CloseAsync(handle, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                EmitCloseFailure(
                    FailedCloseResult(
                        handle,
                        hostResult.ErrorCode ?? "gf.ui.loading.host_close_failed",
                        hostResult.Message,
                        TimeSpan.Zero),
                    "Loading UI host rejected rollback close",
                    hostResult.Message,
                    new Dictionary<string, string>
                    {
                        ["host_name"] = _surfaceHost.HostName,
                        ["host_status"] = hostResult.Status.ToString()
                    });
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitCloseFailure(
                FailedCloseResult(
                    handle,
                    "gf.ui.loading.host_close_exception",
                    "Loading UI host threw while rolling back a failed open.",
                    TimeSpan.Zero),
                "Loading UI host rollback close threw",
                "Loading UI host threw while rolling back a failed open.",
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
        }
    }

    private async Task ShutdownHostBestEffortAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _surfaceHost.ShutdownAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            EmitDiagnostic(
                "gf.ui.loading.host_shutdown_exception",
                "Loading UI host shutdown threw",
                "Loading UI host threw during best-effort shutdown cleanup.",
                FrameworkDiagnosticSeverity.Warning,
                _loadingUiKey,
                UiLayer.Loading,
                new Dictionary<string, string>
                {
                    ["host_name"] = _surfaceHost.HostName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
        }
    }

    private void ReleaseLoadedResourceAfterOpenFailure(string normalizedKey)
    {
        _resourceService?.Release(normalizedKey);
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
            result.ErrorCode ?? "gf.ui.open.failed",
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
            result.ErrorCode ?? "gf.ui.open.failed",
            result.Message,
            result.Elapsed));
    }

    private void EmitCloseFailure(
        UiCloseResult result,
        string title,
        string message,
        IReadOnlyDictionary<string, string>? extraContext = null)
    {
        EmitDiagnostic(
            result.ErrorCode ?? "gf.ui.close.failed",
            title,
            message,
            FrameworkDiagnosticSeverity.Warning,
            result.UiKey,
            result.Handle?.Layer ?? UiLayer.Loading,
            extraContext);
    }

    private void EmitStatusFailure(
        GodotLoadingUiStatusBindingResult result,
        string title,
        string message,
        IReadOnlyDictionary<string, string>? extraContext = null)
    {
        EmitDiagnostic(
            result.ErrorCode ?? "gf.ui.loading.status_bind_failed",
            title,
            message,
            FrameworkDiagnosticSeverity.Warning,
            result.UiKey,
            UiLayer.Loading,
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
            ["host_name"] = _surfaceHost.HostName,
            ["loading_ui_key"] = _loadingUiKey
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
            blocksBoot: false,
            context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect Loading UI adapter",
                    "Verify the Project Default Loading UI resource key, host lifecycle, and status binding evidence.",
                    command: null,
                    documentPath: "ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/story-003-godot-loading-ui-adapter-lifecycle-and-status-binding.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0007", "ADR-0005", "ADR-0016"],
            relatedTraceabilityIds:
            [
                "TR-systems-index-013",
                "TR-systems-index-017",
                "TR-systems-index-021",
                "TR-game-concept-004",
                "TR-game-concept-008"
            ]);
    }

    private static TimeSpan Elapsed(long started)
    {
        return Stopwatch.GetElapsedTime(started);
    }
}
