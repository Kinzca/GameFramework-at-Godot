using System.Diagnostics;
using System.Text.Json;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default FairyGUI adapter that can run the minimal Loading -> Home -> Guide walkthrough.
/// </summary>
public sealed class FairyGuiRuntimeWalkthroughAdapter : IUiService
{
    /// <summary>Home component button that advances the manual walkthrough to Guide.</summary>
    public const string HomeGuideButtonName = "learnButton";

    /// <summary>Guide component button that returns the walkthrough to Home.</summary>
    public const string GuideBackButtonName = "backBtn";

    private readonly object _sync = new();
    private readonly IFairyGuiRuntimeHost _host;
    private readonly Func<Guid> _instanceIdFactory;
    private readonly Dictionary<string, FairyGuiRuntimePackageDefinition> _definitionsByKey;
    private readonly Dictionary<Guid, UiHandle> _openHandlesById = new();
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private bool _initialized;

    /// <summary>Creates a FairyGUI runtime walkthrough adapter.</summary>
    public FairyGuiRuntimeWalkthroughAdapter(
        IFairyGuiRuntimeHost host,
        IEnumerable<FairyGuiRuntimePackageDefinition>? definitions = null,
        Func<Guid>? instanceIdFactory = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _instanceIdFactory = instanceIdFactory ?? Guid.NewGuid;
        _definitionsByKey = (definitions ?? FairyGuiRuntimePackageDefinition.CreateDefaultWalkthrough())
            .ToDictionary(definition => definition.UiKey, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public string ServiceName => "GF-FAIRYGUI-UI";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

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

    /// <summary>Gets host-owned active FairyGUI surface count.</summary>
    public int ActiveHostSurfaceCount => _host.ActiveSurfaceCount;

    /// <summary>
    /// Releases host-owned Godot/FairyGUI runtime nodes for automated quit-after probes.
    /// Normal editor play keeps the final walkthrough surface visible for manual inspection.
    /// </summary>
    public void ReleaseRuntimeHostForQuitAfter()
    {
        if (_host is GodotFairyGuiRuntimeHost godotHost)
        {
            godotHost.ReleaseStageForQuitAfter();
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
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
            await CloseAsync(handle, new UiCloseOptions(immediate: true, reason: "fairygui-shutdown"), cancellationToken)
                ;
        }

        await _host.ShutdownAsync(cancellationToken);
        lock (_sync)
        {
            _openHandlesById.Clear();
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
        var effectiveOptions = options ?? new UiOpenOptions(UiLayer.Screen);

        if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
        {
            var invalid = UiOpenResult.InvalidKey(uiKey, effectiveOptions.Layer, Elapsed(started));
            EmitOpenFailure(invalid);
            return invalid;
        }

        if (!IsInitialized())
        {
            var notInitialized = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.fairygui.adapter_not_initialized",
                "FairyGUI runtime adapter is not initialized.",
                Elapsed(started));
            EmitOpenFailure(notInitialized);
            return notInitialized;
        }

        if (!_definitionsByKey.TryGetValue(normalizedKey, out var definition))
        {
            var missingDefinition = UiOpenResult.AdapterUnavailable(normalizedKey, effectiveOptions.Layer, Elapsed(started));
            EmitOpenFailure(missingDefinition);
            return missingDefinition;
        }

        if (!effectiveOptions.AllowDuplicate && TryGetOpenHandle(normalizedKey, out var existingHandle))
        {
            return UiOpenResult.AlreadyOpen(existingHandle!, Elapsed(started));
        }

        var handle = new UiHandle(CreateInstanceId(), normalizedKey, effectiveOptions.Layer);
        FairyGuiRuntimeHostResult hostResult;
        try
        {
            hostResult = await _host.OpenAsync(definition, handle, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiOpenResult(
                UiOpenStatus.Canceled,
                normalizedKey,
                handle: null,
                effectiveOptions.Layer,
                "gf.ui.open.canceled",
                "FairyGUI UI open was canceled.",
                Elapsed(started));
            EmitOpenFailure(canceled);
            return canceled;
        }
        catch (Exception ex)
        {
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                "gf.ui.fairygui.host_exception",
                "FairyGUI host threw during open.",
                Elapsed(started));
            EmitOpenFailure(failed, ex);
            return failed;
        }

        if (!hostResult.Succeeded)
        {
            var failed = UiOpenResult.Failed(
                normalizedKey,
                effectiveOptions.Layer,
                hostResult.ErrorCode ?? "gf.ui.fairygui.host_open_failed",
                hostResult.Message,
                Elapsed(started));
            EmitOpenFailure(failed);
            return failed;
        }

        var contentBindingFailure = await BindContentIfAvailableAsync(
            definition,
            handle,
            normalizedKey,
            effectiveOptions.Layer,
            started,
            cancellationToken);
        if (contentBindingFailure is not null)
        {
            EmitOpenFailure(contentBindingFailure);
            return contentBindingFailure;
        }

        lock (_sync)
        {
            _openHandlesById.Add(handle.InstanceId, handle);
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
        _ = options;
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetOwnedHandle(handle, out var ownedHandle))
        {
            var unknown = UiCloseResult.UnknownHandle(handle, Elapsed(started));
            EmitCloseFailure(unknown);
            return unknown;
        }

        FairyGuiRuntimeHostResult hostResult;
        try
        {
            hostResult = await _host.CloseAsync(ownedHandle!, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            var canceled = new UiCloseResult(
                UiCloseStatus.Canceled,
                handle.UiKey,
                handle: null,
                "gf.ui.close.canceled",
                "FairyGUI UI close was canceled.",
                Elapsed(started));
            EmitCloseFailure(canceled);
            return canceled;
        }
        catch (Exception ex)
        {
            var failed = new UiCloseResult(
                UiCloseStatus.Failed,
                ownedHandle!.UiKey,
                handle: null,
                "gf.ui.fairygui.host_close_exception",
                "FairyGUI host threw during close.",
                Elapsed(started));
            EmitCloseFailure(failed, ex);
            return failed;
        }

        if (!hostResult.Succeeded)
        {
            var failed = new UiCloseResult(
                UiCloseStatus.Failed,
                ownedHandle!.UiKey,
                handle: null,
                hostResult.ErrorCode ?? "gf.ui.fairygui.host_close_failed",
                hostResult.Message,
                Elapsed(started));
            EmitCloseFailure(failed);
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
            EmitCloseFailure(invalid);
            return Task.FromResult(invalid);
        }

        if (!TryGetOpenHandle(normalizedKey, out var handle))
        {
            var notOpen = UiCloseResult.NotOpen(normalizedKey, TimeSpan.Zero);
            EmitCloseFailure(notOpen);
            return Task.FromResult(notOpen);
        }

        return CloseAsync(handle!, options, cancellationToken);
    }

    /// <inheritdoc />
    public bool IsOpen(string uiKey)
    {
        return UiKey.TryNormalize(uiKey, out var normalizedKey) && TryGetOpenHandle(normalizedKey, out _);
    }

    /// <summary>Closes any current FairyGUI surface and opens the requested UI key.</summary>
    public async Task<UiOpenResult> SwitchToAsync(
        string uiKey,
        UiOpenOptions? options,
        CancellationToken cancellationToken)
    {
        foreach (var handle in OpenHandles)
        {
            var closed = await CloseAsync(
                handle,
                new UiCloseOptions(immediate: true, reason: "fairygui-switch"),
                cancellationToken);
            if (!closed.Succeeded)
            {
                return UiOpenResult.Failed(
                    uiKey,
                    options?.Layer ?? handle.Layer,
                    closed.ErrorCode ?? "gf.ui.fairygui.switch_close_failed",
                    closed.Message,
                    closed.Elapsed);
            }
        }

        return await OpenAsync(uiKey, options, cancellationToken);
    }

    private async Task<UiOpenResult?> BindContentIfAvailableAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        string normalizedKey,
        UiLayer layer,
        long started,
        CancellationToken cancellationToken)
    {
        if (_host is not IFairyGuiRuntimeContentHost contentHost)
        {
            return null;
        }

        FairyGuiRuntimeContentBindingResult contentResult;
        try
        {
            contentResult = contentHost.BindContent(definition, handle);
        }
        catch (Exception ex)
        {
            await TryRollbackHostOpenAsync(handle, cancellationToken);
            return UiOpenResult.Failed(
                normalizedKey,
                layer,
                "gf.ui.fairygui.content_binding_exception",
                $"FairyGUI template content binding threw {ex.GetType().Name}.",
                Elapsed(started));
        }

        if (contentResult.Succeeded)
        {
            return null;
        }

        await TryRollbackHostOpenAsync(handle, cancellationToken);
        return UiOpenResult.Failed(
            normalizedKey,
            layer,
            contentResult.ErrorCode ?? "gf.ui.fairygui.content_binding_failed",
            contentResult.Message,
            Elapsed(started));
    }

    private async Task TryRollbackHostOpenAsync(UiHandle handle, CancellationToken cancellationToken)
    {
        try
        {
            await _host.CloseAsync(handle, cancellationToken);
        }
        catch
        {
            // The open result surfaces the content-binding failure that caused rollback.
        }
    }

    /// <summary>Runs the minimal Loading -> Home walkthrough and binds Home's button to open Guide.</summary>
    public async Task<FairyGuiRuntimeWalkthroughResult> RunDefaultWalkthroughAsync(CancellationToken cancellationToken)
    {
        var stageResults = new List<FairyGuiRuntimeWalkthroughStageResult>();
        UiHandle? finalHandle = null;
        FairyGuiRuntimePackageDefinition? homeDefinition = null;
        FairyGuiRuntimePackageDefinition? guideDefinition = null;

        foreach (var definition in FairyGuiRuntimePackageDefinition.CreateDefaultWalkthrough())
        {
            if (definition.UiKey == FairyGuiAdapterProofPath.GameUiKey)
            {
                guideDefinition = definition;
                break;
            }

            var opened = stageResults.Count == 0
                ? await OpenAsync(definition.UiKey, new UiOpenOptions(definition.Layer), cancellationToken)
                : await SwitchToAsync(definition.UiKey, new UiOpenOptions(definition.Layer), cancellationToken);

            if (!opened.Succeeded)
            {
                stageResults.Add(FairyGuiRuntimeWalkthroughStageResult.Failed(definition, opened.ErrorCode, opened.Message));
                AddSkippedStagesAfterFailure(definition, stageResults);
                return FairyGuiRuntimeWalkthroughResult.Failed(stageResults, opened.ErrorCode, opened.Message);
            }

            finalHandle = opened.Handle;
            homeDefinition = definition;
            stageResults.Add(FairyGuiRuntimeWalkthroughStageResult.Passed(definition, opened.Handle!.InstanceId));
        }

        if (finalHandle is null || homeDefinition is null || guideDefinition is null)
        {
            return FairyGuiRuntimeWalkthroughResult.Failed(
                stageResults,
                "gf.ui.fairygui.walkthrough_definition_missing",
                "FairyGUI walkthrough definitions did not include the Home and Guide stages.");
        }

        var binding = BindHomeGuideAction(finalHandle, homeDefinition, guideDefinition);
        if (!binding.Succeeded)
        {
            stageResults.Add(FairyGuiRuntimeWalkthroughStageResult.Failed(
                guideDefinition,
                binding.ErrorCode,
                binding.Message));
            return FairyGuiRuntimeWalkthroughResult.Failed(stageResults, binding.ErrorCode, binding.Message);
        }

        stageResults.Add(FairyGuiRuntimeWalkthroughStageResult.WaitingForInteraction(
            guideDefinition,
            HomeGuideButtonName));
        return FairyGuiRuntimeWalkthroughResult.Passed(stageResults, finalHandle, HomeGuideButtonName);
    }

    private FairyGuiRuntimeInteractionBindingResult BindHomeGuideAction(
        UiHandle homeHandle,
        FairyGuiRuntimePackageDefinition homeDefinition,
        FairyGuiRuntimePackageDefinition guideDefinition)
    {
        if (_host is not IFairyGuiRuntimeInteractionHost interactionHost)
        {
            return FairyGuiRuntimeInteractionBindingResult.Failed(
                "gf.ui.fairygui.interaction_host_unavailable",
                "FairyGUI host does not support runtime interaction binding.");
        }

        return interactionHost.BindPrimaryAction(
            homeHandle,
            HomeGuideButtonName,
            async cancellationToken =>
            {
                var opened = await SwitchToAsync(
                    guideDefinition.UiKey,
                    new UiOpenOptions(guideDefinition.Layer),
                    cancellationToken);
                if (!opened.Succeeded && opened.Status != UiOpenStatus.AlreadyOpen)
                {
                    FrameworkDiagnosticsEmitter.Emit(
                        _diagnostics,
                        FrameworkDiagnosticSeverity.Warning,
                        opened.ErrorCode ?? "gf.ui.fairygui.home_guide_transition_failed",
                        "FairyGUI Home button transition failed",
                        opened.Message,
                        blocksBoot: false,
                        context: DiagnosticContext(opened.UiKey, exception: null),
                        actions: DiagnosticActions(),
                        relatedAdrIds: ["ADR-0009", "ADR-0016"],
                        relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
                    return;
                }

                if (opened.Handle is not null)
                {
                    var backBinding = BindGuideBackAction(opened.Handle, homeDefinition, guideDefinition);
                    if (!backBinding.Succeeded)
                    {
                        EmitInteractionBindingFailure(
                            backBinding,
                            opened.Handle.UiKey,
                            GuideBackButtonName,
                            "FairyGUI Guide back button binding failed");
                    }
                }
            });
    }

    private FairyGuiRuntimeInteractionBindingResult BindGuideBackAction(
        UiHandle guideHandle,
        FairyGuiRuntimePackageDefinition homeDefinition,
        FairyGuiRuntimePackageDefinition guideDefinition)
    {
        if (_host is not IFairyGuiRuntimeInteractionHost interactionHost)
        {
            return FairyGuiRuntimeInteractionBindingResult.Failed(
                "gf.ui.fairygui.interaction_host_unavailable",
                "FairyGUI host does not support runtime interaction binding.");
        }

        return interactionHost.BindPrimaryAction(
            guideHandle,
            GuideBackButtonName,
            async cancellationToken =>
            {
                var opened = await SwitchToAsync(
                    homeDefinition.UiKey,
                    new UiOpenOptions(homeDefinition.Layer),
                    cancellationToken);
                if (!opened.Succeeded && opened.Status != UiOpenStatus.AlreadyOpen)
                {
                    FrameworkDiagnosticsEmitter.Emit(
                        _diagnostics,
                        FrameworkDiagnosticSeverity.Warning,
                        opened.ErrorCode ?? "gf.ui.fairygui.guide_home_transition_failed",
                        "FairyGUI Guide back transition failed",
                        opened.Message,
                        blocksBoot: false,
                        context: DiagnosticContext(opened.UiKey, exception: null),
                        actions: DiagnosticActions(),
                        relatedAdrIds: ["ADR-0009", "ADR-0016"],
                        relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
                    return;
                }

                if (opened.Handle is not null)
                {
                    var homeBinding = BindHomeGuideAction(opened.Handle, homeDefinition, guideDefinition);
                    if (!homeBinding.Succeeded)
                    {
                        EmitInteractionBindingFailure(
                            homeBinding,
                            opened.Handle.UiKey,
                            HomeGuideButtonName,
                            "FairyGUI Home button rebinding failed");
                    }
                }
            });
    }

    private void EmitInteractionBindingFailure(
        FairyGuiRuntimeInteractionBindingResult binding,
        string uiKey,
        string childName,
        string title)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            binding.ErrorCode ?? "gf.ui.fairygui.interaction_binding_failed",
            title,
            binding.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["child_name"] = childName
            },
            actions: DiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static void AddSkippedStagesAfterFailure(
        FairyGuiRuntimePackageDefinition failedDefinition,
        List<FairyGuiRuntimeWalkthroughStageResult> stageResults)
    {
        var shouldSkip = false;
        foreach (var definition in FairyGuiRuntimePackageDefinition.CreateDefaultWalkthrough())
        {
            if (definition.UiKey == failedDefinition.UiKey)
            {
                shouldSkip = true;
                continue;
            }

            if (shouldSkip)
            {
                stageResults.Add(FairyGuiRuntimeWalkthroughStageResult.Skipped(definition));
            }
        }
    }

    private Guid CreateInstanceId()
    {
        var instanceId = _instanceIdFactory();
        if (instanceId == Guid.Empty)
        {
            throw new InvalidOperationException("FairyGUI adapter instance id factory returned Guid.Empty.");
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

    private void RemoveOwnedHandle(UiHandle handle)
    {
        lock (_sync)
        {
            _openHandlesById.Remove(handle.InstanceId);
        }
    }

    private void EmitOpenFailure(UiOpenResult result, Exception? exception = null)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.ui.fairygui.open_failed",
            "FairyGUI UI open failed",
            result.Message,
            blocksBoot: false,
            context: DiagnosticContext(result.UiKey, exception),
            actions: DiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private void EmitCloseFailure(UiCloseResult result, Exception? exception = null)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.ui.fairygui.close_failed",
            "FairyGUI UI close failed",
            result.Message,
            blocksBoot: false,
            context: DiagnosticContext(result.UiKey, exception),
            actions: DiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-021"]);
    }

    private static Dictionary<string, string> DiagnosticContext(string uiKey, Exception? exception)
    {
        var context = new Dictionary<string, string>
        {
            ["ui_key"] = uiKey
        };
        if (exception is not null)
        {
            context["exception_type"] = exception.GetType().FullName ?? exception.GetType().Name;
        }

        return context;
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> DiagnosticActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Run FairyGUI walkthrough evidence",
                "Record Loading, Home, Guide visibility and first failing stage.",
                command: null,
                documentPath: "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-runtime-walkthrough.md")
        ];
    }

    private static TimeSpan Elapsed(long started)
    {
        return Stopwatch.GetElapsedTime(started);
    }
}

/// <summary>Host boundary that owns concrete FairyGUI/Godot calls.</summary>
public interface IFairyGuiRuntimeHost
{
    /// <summary>Gets host-owned open surface count.</summary>
    int ActiveSurfaceCount { get; }

    /// <summary>Opens a FairyGUI package component for the supplied handle.</summary>
    Task<FairyGuiRuntimeHostResult> OpenAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        CancellationToken cancellationToken);

    /// <summary>Closes a FairyGUI surface by framework handle.</summary>
    Task<FairyGuiRuntimeHostResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken);

    /// <summary>Shuts down the host and releases all owned surfaces.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}

/// <summary>Optional host boundary for binding concrete FairyGUI interactions without leaking FairyGUI into Core.</summary>
public interface IFairyGuiRuntimeInteractionHost
{
    /// <summary>Binds the primary user action on an opened surface.</summary>
    FairyGuiRuntimeInteractionBindingResult BindPrimaryAction(
        UiHandle handle,
        string childName,
        Func<CancellationToken, Task> action);
}

/// <summary>Result status for concrete FairyGUI interaction binding.</summary>
public enum FairyGuiRuntimeInteractionBindingStatus
{
    /// <summary>The interaction was bound successfully.</summary>
    Bound,

    /// <summary>The requested handle is not owned by the host.</summary>
    UnknownInstance,

    /// <summary>The requested child object could not be found.</summary>
    MissingChild,

    /// <summary>The host failed while binding the interaction.</summary>
    Failed
}

/// <summary>Plain result returned by concrete FairyGUI interaction binding.</summary>
public sealed record FairyGuiRuntimeInteractionBindingResult
{
    private FairyGuiRuntimeInteractionBindingResult(
        FairyGuiRuntimeInteractionBindingStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported FairyGUI interaction binding status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets binding status.</summary>
    public FairyGuiRuntimeInteractionBindingStatus Status { get; }

    /// <summary>Gets stable error code when binding failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets readable binding result message.</summary>
    public string Message { get; }

    /// <summary>Gets whether binding succeeded.</summary>
    public bool Succeeded => Status == FairyGuiRuntimeInteractionBindingStatus.Bound;

    /// <summary>Creates a successful binding result.</summary>
    public static FairyGuiRuntimeInteractionBindingResult Bound()
    {
        return new FairyGuiRuntimeInteractionBindingResult(
            FairyGuiRuntimeInteractionBindingStatus.Bound,
            errorCode: null,
            "FairyGUI interaction bound.");
    }

    /// <summary>Creates an unknown-instance binding result.</summary>
    public static FairyGuiRuntimeInteractionBindingResult UnknownInstance()
    {
        return new FairyGuiRuntimeInteractionBindingResult(
            FairyGuiRuntimeInteractionBindingStatus.UnknownInstance,
            "gf.ui.fairygui.interaction_instance_unknown",
            "FairyGUI host does not own the requested interaction surface.");
    }

    /// <summary>Creates a missing-child binding result.</summary>
    public static FairyGuiRuntimeInteractionBindingResult MissingChild(string childName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(childName);
        return new FairyGuiRuntimeInteractionBindingResult(
            FairyGuiRuntimeInteractionBindingStatus.MissingChild,
            "gf.ui.fairygui.interaction_child_missing",
            "FairyGUI surface does not contain the requested child: " + childName.Trim() + ".");
    }

    /// <summary>Creates a failed binding result.</summary>
    public static FairyGuiRuntimeInteractionBindingResult Failed(string errorCode, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new FairyGuiRuntimeInteractionBindingResult(
            FairyGuiRuntimeInteractionBindingStatus.Failed,
            errorCode,
            message);
    }
}

/// <summary>Static metadata for one FairyGUI package/component used by the walkthrough.</summary>
public sealed record FairyGuiRuntimePackageDefinition
{
    /// <summary>Creates a FairyGUI package definition.</summary>
    public FairyGuiRuntimePackageDefinition(
        string uiKey,
        UiLayer layer,
        string packageName,
        string componentName,
        string packageBytesPath)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unsupported UI layer.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);

        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        Layer = layer;
        PackageName = packageName.Trim();
        ComponentName = componentName.Trim();
        PackageBytesPath = ResourceCatalogEntry.RequireLocalProjectPath(packageBytesPath);
    }

    /// <summary>Gets the stable framework UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the FairyGUI package name.</summary>
    public string PackageName { get; }

    /// <summary>Gets the FairyGUI component name.</summary>
    public string ComponentName { get; }

    /// <summary>Gets the local package bytes path.</summary>
    public string PackageBytesPath { get; }

    /// <summary>Gets the package bytes path without extension for FairyGUI asset prefix use.</summary>
    public string AssetNamePrefix => PackageBytesPath.EndsWith(".bytes", StringComparison.Ordinal)
        ? PackageBytesPath[..^".bytes".Length]
        : PackageBytesPath;

    /// <summary>Returns the default Loading -> Home -> Guide package definitions.</summary>
    public static IReadOnlyList<FairyGuiRuntimePackageDefinition> CreateDefaultWalkthrough()
    {
        var catalogEntries = LoadDefaultCatalogEntries();
        return Array.AsReadOnly(
        [
            new FairyGuiRuntimePackageDefinition(
                FairyGuiAdapterProofPath.LoadingUiKey,
                UiLayer.Loading,
                "FrameworkLoading",
                "framework_load_main",
                catalogEntries.GetValueOrDefault(FairyGuiAdapterProofPath.LoadingUiKey) ?? BuildDefaultPackagePath("FrameworkLoading")),
            new FairyGuiRuntimePackageDefinition(
                FairyGuiAdapterProofPath.StartUiKey,
                UiLayer.Screen,
                "FrameworkHome",
                "framework_home_main",
                catalogEntries.GetValueOrDefault(FairyGuiAdapterProofPath.StartUiKey) ?? BuildDefaultPackagePath("FrameworkHome")),
            new FairyGuiRuntimePackageDefinition(
                FairyGuiAdapterProofPath.GameUiKey,
                UiLayer.Screen,
                "FrameworkGuide",
                "framework_guide_main",
                catalogEntries.GetValueOrDefault(FairyGuiAdapterProofPath.GameUiKey) ?? BuildDefaultPackagePath("FrameworkGuide"))
        ]);
    }

    private static IReadOnlyDictionary<string, string> LoadDefaultCatalogEntries()
    {
        var catalogPath = FindCatalogPath();
        if (catalogPath is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        using var document = JsonDocument.Parse(File.ReadAllText(catalogPath));
        return document.RootElement.GetProperty("entries").EnumerateArray()
            .Where(entry =>
                entry.TryGetProperty("resource_key", out var key) &&
                entry.TryGetProperty("path", out var path) &&
                !string.IsNullOrWhiteSpace(key.GetString()) &&
                !string.IsNullOrWhiteSpace(path.GetString()))
            .ToDictionary(
                entry => entry.GetProperty("resource_key").GetString()!,
                entry => entry.GetProperty("path").GetString()!,
                StringComparer.Ordinal);
    }

    private static string? FindCatalogPath()
    {
        var candidates = new List<string>
        {
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        };

        foreach (var candidate in candidates)
        {
            var directory = new DirectoryInfo(candidate);
            while (directory is not null)
            {
                var catalogPath = Path.Combine(
                    directory.FullName,
                    "addons",
                    "game_framework_project_default",
                    "fairygui",
                    "fairygui_template_catalog.json");
                if (File.Exists(catalogPath))
                {
                    return catalogPath;
                }

                directory = directory.Parent;
            }
        }

        return null;
    }

    private static string BuildDefaultPackagePath(string packageName)
    {
        var resourceRoot = "res:/" + "/addons/game_framework_project_default/fairygui/";
        return resourceRoot + packageName + "/" + packageName + "_fui.bytes";
    }
}

/// <summary>Concrete host result status values.</summary>
public enum FairyGuiRuntimeHostStatus
{
    /// <summary>The host opened a surface.</summary>
    Opened,

    /// <summary>The host closed a surface.</summary>
    Closed,

    /// <summary>The requested handle is unknown to the host.</summary>
    UnknownInstance,

    /// <summary>The host operation failed.</summary>
    Failed
}

/// <summary>Plain host result for FairyGUI concrete operations.</summary>
public sealed record FairyGuiRuntimeHostResult
{
    /// <summary>Creates a host result.</summary>
    public FairyGuiRuntimeHostResult(FairyGuiRuntimeHostStatus status, string? errorCode, string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported FairyGUI host status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets host operation status.</summary>
    public FairyGuiRuntimeHostStatus Status { get; }

    /// <summary>Gets stable error code when the host failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets whether the host operation succeeded.</summary>
    public bool Succeeded => Status is FairyGuiRuntimeHostStatus.Opened or FairyGuiRuntimeHostStatus.Closed;

    /// <summary>Creates opened result.</summary>
    public static FairyGuiRuntimeHostResult Opened()
    {
        return new FairyGuiRuntimeHostResult(FairyGuiRuntimeHostStatus.Opened, errorCode: null, "FairyGUI surface opened.");
    }

    /// <summary>Creates closed result.</summary>
    public static FairyGuiRuntimeHostResult Closed()
    {
        return new FairyGuiRuntimeHostResult(FairyGuiRuntimeHostStatus.Closed, errorCode: null, "FairyGUI surface closed.");
    }

    /// <summary>Creates unknown instance result.</summary>
    public static FairyGuiRuntimeHostResult UnknownInstance()
    {
        return new FairyGuiRuntimeHostResult(
            FairyGuiRuntimeHostStatus.UnknownInstance,
            "gf.ui.fairygui.instance_unknown",
            "FairyGUI host does not own the requested instance.");
    }

    /// <summary>Creates failed result.</summary>
    public static FairyGuiRuntimeHostResult Failed(string errorCode, string message)
    {
        return new FairyGuiRuntimeHostResult(FairyGuiRuntimeHostStatus.Failed, errorCode, message);
    }
}

/// <summary>Walkthrough result status values.</summary>
public enum FairyGuiRuntimeWalkthroughStatus
{
    /// <summary>Loading and Home opened, and Home is waiting for user interaction to enter Guide.</summary>
    ReadyForHomeInteraction,

    /// <summary>A stage failed before the walkthrough could reach Guide.</summary>
    Failed
}

/// <summary>Per-stage walkthrough status values.</summary>
public enum FairyGuiRuntimeWalkthroughStageStatus
{
    /// <summary>The stage opened successfully.</summary>
    Passed,

    /// <summary>The stage failed.</summary>
    Failed,

    /// <summary>The stage was skipped after an earlier failure.</summary>
    Skipped,

    /// <summary>The stage is waiting for a user interaction rather than being auto-opened.</summary>
    WaitingForInteraction
}

/// <summary>Plain result for one FairyGUI walkthrough stage.</summary>
public sealed record FairyGuiRuntimeWalkthroughStageResult
{
    private FairyGuiRuntimeWalkthroughStageResult(
        FairyGuiRuntimeWalkthroughStageStatus status,
        FairyGuiRuntimePackageDefinition definition,
        Guid? instanceId,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported walkthrough stage status.");
        }

        ArgumentNullException.ThrowIfNull(definition);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        UiKey = definition.UiKey;
        PackageName = definition.PackageName;
        ComponentName = definition.ComponentName;
        InstanceId = instanceId;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets stage status.</summary>
    public FairyGuiRuntimeWalkthroughStageStatus Status { get; }

    /// <summary>Gets stage UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets FairyGUI package name.</summary>
    public string PackageName { get; }

    /// <summary>Gets FairyGUI component name.</summary>
    public string ComponentName { get; }

    /// <summary>Gets instance id for opened stages.</summary>
    public Guid? InstanceId { get; }

    /// <summary>Gets error code for failed stages.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets readable stage message.</summary>
    public string Message { get; }

    /// <summary>Creates passed stage result.</summary>
    public static FairyGuiRuntimeWalkthroughStageResult Passed(
        FairyGuiRuntimePackageDefinition definition,
        Guid instanceId)
    {
        return new FairyGuiRuntimeWalkthroughStageResult(
            FairyGuiRuntimeWalkthroughStageStatus.Passed,
            definition,
            instanceId,
            errorCode: null,
            "FairyGUI walkthrough stage opened.");
    }

    /// <summary>Creates failed stage result.</summary>
    public static FairyGuiRuntimeWalkthroughStageResult Failed(
        FairyGuiRuntimePackageDefinition definition,
        string? errorCode,
        string message)
    {
        return new FairyGuiRuntimeWalkthroughStageResult(
            FairyGuiRuntimeWalkthroughStageStatus.Failed,
            definition,
            instanceId: null,
            errorCode ?? "gf.ui.fairygui.walkthrough_stage_failed",
            message);
    }

    /// <summary>Creates skipped stage result.</summary>
    public static FairyGuiRuntimeWalkthroughStageResult Skipped(FairyGuiRuntimePackageDefinition definition)
    {
        return new FairyGuiRuntimeWalkthroughStageResult(
            FairyGuiRuntimeWalkthroughStageStatus.Skipped,
            definition,
            instanceId: null,
            errorCode: "gf.ui.fairygui.walkthrough_stage_skipped",
            "FairyGUI walkthrough stage skipped after an earlier failure.");
    }

    /// <summary>Creates a user-interaction stage result.</summary>
    public static FairyGuiRuntimeWalkthroughStageResult WaitingForInteraction(
        FairyGuiRuntimePackageDefinition definition,
        string triggerChildName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerChildName);
        return new FairyGuiRuntimeWalkthroughStageResult(
            FairyGuiRuntimeWalkthroughStageStatus.WaitingForInteraction,
            definition,
            instanceId: null,
            errorCode: null,
            "FairyGUI walkthrough stage waits for user interaction on " + triggerChildName.Trim() + ".");
    }
}

/// <summary>Plain result for the minimal FairyGUI runtime walkthrough.</summary>
public sealed record FairyGuiRuntimeWalkthroughResult
{
    private FairyGuiRuntimeWalkthroughResult(
        FairyGuiRuntimeWalkthroughStatus status,
        IReadOnlyList<FairyGuiRuntimeWalkthroughStageResult> stages,
        UiHandle? finalHandle,
        string? triggerChildName,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported walkthrough status.");
        }

        ArgumentNullException.ThrowIfNull(stages);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        Stages = Array.AsReadOnly(stages.ToArray());
        FinalHandle = finalHandle;
        TriggerChildName = string.IsNullOrWhiteSpace(triggerChildName) ? null : triggerChildName.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets walkthrough status.</summary>
    public FairyGuiRuntimeWalkthroughStatus Status { get; }

    /// <summary>Gets ordered stage results.</summary>
    public IReadOnlyList<FairyGuiRuntimeWalkthroughStageResult> Stages { get; }

    /// <summary>Gets final open handle when ready for visual inspection.</summary>
    public UiHandle? FinalHandle { get; }

    /// <summary>Gets the Home child name that advances the walkthrough to Guide.</summary>
    public string? TriggerChildName { get; }

    /// <summary>Gets error code when failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets whether Home is visible and ready for user interaction.</summary>
    public bool Succeeded => Status == FairyGuiRuntimeWalkthroughStatus.ReadyForHomeInteraction;

    /// <summary>Creates successful walkthrough result.</summary>
    public static FairyGuiRuntimeWalkthroughResult Passed(
        IReadOnlyList<FairyGuiRuntimeWalkthroughStageResult> stages,
        UiHandle finalHandle,
        string triggerChildName)
    {
        ArgumentNullException.ThrowIfNull(finalHandle);
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerChildName);
        return new FairyGuiRuntimeWalkthroughResult(
            FairyGuiRuntimeWalkthroughStatus.ReadyForHomeInteraction,
            stages,
            finalHandle,
            triggerChildName,
            errorCode: null,
            "FairyGUI walkthrough reached Home and is waiting for the Home button to enter Guide.");
    }

    /// <summary>Creates failed walkthrough result.</summary>
    public static FairyGuiRuntimeWalkthroughResult Failed(
        IReadOnlyList<FairyGuiRuntimeWalkthroughStageResult> stages,
        string? errorCode,
        string message)
    {
        return new FairyGuiRuntimeWalkthroughResult(
            FairyGuiRuntimeWalkthroughStatus.Failed,
            stages,
            finalHandle: null,
            triggerChildName: null,
            errorCode ?? "gf.ui.fairygui.walkthrough_failed",
            message);
    }
}
