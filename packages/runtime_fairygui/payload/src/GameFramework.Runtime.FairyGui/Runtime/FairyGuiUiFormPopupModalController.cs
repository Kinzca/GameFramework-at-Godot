using System.Globalization;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local popup/modal lifecycle controller for Project Default FairyGUI UIForms.
/// </summary>
public sealed class FairyGuiUiFormPopupModalController
{
    private const string EvidencePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";

    private readonly object _sync = new();
    private readonly FairyGuiUiFormRegistry _registry;
    private readonly FairyGuiUiFormStack _stack;
    private readonly IFairyGuiUiFormSurfaceHost? _surfaceHost;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly HashSet<string> _closedHandles = new(StringComparer.Ordinal);
    private FairyGuiUiFormModalBlockingState _blockingState = FairyGuiUiFormModalBlockingState.None;

    /// <summary>Creates a popup/modal controller from Project Default UIForm registry and stack state.</summary>
    public FairyGuiUiFormPopupModalController(
        FairyGuiUiFormRegistry registry,
        FairyGuiUiFormStack stack,
        IFairyGuiUiFormSurfaceHost? surfaceHost = null,
        IFrameworkDiagnostics? diagnostics = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _surfaceHost = surfaceHost;
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
    }

    /// <summary>Gets the shared adapter-local UIForm stack used by popup/modal operations.</summary>
    public FairyGuiUiFormStack Stack => _stack;

    /// <summary>Gets the latest modal lower-layer blocking state.</summary>
    public FairyGuiUiFormModalBlockingState BlockingState
    {
        get
        {
            lock (_sync)
            {
                return _blockingState;
            }
        }
    }

    /// <summary>Opens a popup UIForm above the active screen without changing the screen back stack.</summary>
    public FairyGuiUiFormPopupModalResult OpenPopup(FairyGuiUiFormPopupModalOpenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return OpenTransient(request, FairyGuiUiFormPopupModalOperation.OpenPopup, FairyGuiUiFormLayerRole.Popup, UiLayer.Popup);
    }

    /// <summary>Opens a modal UIForm and records lower-layer blocking state.</summary>
    public FairyGuiUiFormPopupModalResult OpenModal(FairyGuiUiFormPopupModalOpenRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return OpenTransient(request, FairyGuiUiFormPopupModalOperation.OpenModal, FairyGuiUiFormLayerRole.Modal, UiLayer.Overlay);
    }

    /// <summary>Closes an active popup or modal UIForm and restores modal blocking state when appropriate.</summary>
    public async Task<FairyGuiUiFormPopupModalResult> CloseAsync(
        FairyGuiUiFormPopupModalCloseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (IsAlreadyClosed(request.Handle))
        {
            var diagnostic = Diagnostic(
                "gf.ui.fairygui.popup_modal.already_closed",
                "FairyGUI popup/modal handle is already closed.",
                "No repair is needed; avoid duplicate close requests for the same popup/modal handle.",
                ContextForHandle(request.Handle, request.OwnerSystem),
                FrameworkDiagnosticSeverity.Info);
            return Result(
                FairyGuiUiFormPopupModalOperation.Close,
                FairyGuiUiFormPopupModalStatus.AlreadyClosed,
                request.Handle.UiKey,
                request.Handle,
                layerRole: null,
                BlockingState,
                "FairyGUI popup/modal handle is already closed.",
                [diagnostic]);
        }

        if (!_stack.TryGet(request.Handle, out var entry))
        {
            var diagnostic = Diagnostic(
                "gf.ui.fairygui.popup_modal.missing_handle",
                "FairyGUI popup/modal handle is not active in the UIForm stack.",
                "Use the handle returned by popup/modal open and avoid closing handles owned by screen routes or fallback UI.",
                ContextForHandle(request.Handle, request.OwnerSystem),
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            return Result(
                FairyGuiUiFormPopupModalOperation.Close,
                FairyGuiUiFormPopupModalStatus.MissingHandle,
                request.Handle.UiKey,
                request.Handle,
                layerRole: null,
                BlockingState,
                "FairyGUI popup/modal handle is not active.",
                [diagnostic]);
        }

        if (entry!.LayerRole is not FairyGuiUiFormLayerRole.Popup and not FairyGuiUiFormLayerRole.Modal)
        {
            var diagnostic = UnsupportedSurfaceDiagnostic(
                request.Handle.UiKey,
                request.OwnerSystem,
                expectedRole: "Popup|Modal",
                actualLayer: entry.Layer,
                actualRole: entry.LayerRole);
            EmitDiagnostic(diagnostic);
            return Result(
                FairyGuiUiFormPopupModalOperation.Close,
                FairyGuiUiFormPopupModalStatus.UnsupportedSurface,
                request.Handle.UiKey,
                request.Handle,
                entry.LayerRole,
                BlockingState,
                "FairyGUI popup/modal close rejected a non-popup/modal surface.",
                [diagnostic]);
        }

        if (_surfaceHost is not null)
        {
            var hostResult = await _surfaceHost.CloseAsync(request.Handle, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                var diagnostic = Diagnostic(
                    "gf.ui.fairygui.popup_modal.host_close_failed",
                    "FairyGUI popup/modal host close failed.",
                    "Inspect the concrete FairyGUI host close path; keep the stack entry active so the close can be retried.",
                    ContextForHandle(request.Handle, request.OwnerSystem, new Dictionary<string, string>
                    {
                        ["host_name"] = _surfaceHost.HostName,
                        ["host_status"] = hostResult.Status.ToString(),
                        ["host_error_code"] = hostResult.ErrorCode ?? "none"
                    }),
                    FrameworkDiagnosticSeverity.Warning);
                EmitDiagnostic(diagnostic);
                return Result(
                    FairyGuiUiFormPopupModalOperation.Close,
                    FairyGuiUiFormPopupModalStatus.HostCloseFailed,
                    request.Handle.UiKey,
                    request.Handle,
                    entry.LayerRole,
                    BlockingState,
                    "FairyGUI popup/modal host close failed.",
                    [diagnostic]);
            }
        }

        var stackResult = _stack.Close(request.Handle, request.OwnerSystem);
        if (!stackResult.Succeeded)
        {
            var diagnostic = StackRejectedDiagnostic(
                FairyGuiUiFormPopupModalOperation.Close,
                request.Handle.UiKey,
                request.OwnerSystem,
                stackResult);
            EmitDiagnostic(diagnostic);
            return Result(
                FairyGuiUiFormPopupModalOperation.Close,
                FairyGuiUiFormPopupModalStatus.StackRejected,
                request.Handle.UiKey,
                request.Handle,
                entry.LayerRole,
                BlockingState,
                "FairyGUI popup/modal stack close was rejected.",
                [diagnostic],
                stackResult);
        }

        MarkClosed(request.Handle);
        if (entry.LayerRole == FairyGuiUiFormLayerRole.Modal && IsActiveModal(request.Handle))
        {
            SetBlockingState(FairyGuiUiFormModalBlockingState.None);
        }

        return Result(
            FairyGuiUiFormPopupModalOperation.Close,
            FairyGuiUiFormPopupModalStatus.Succeeded,
            request.Handle.UiKey,
            request.Handle,
            entry.LayerRole,
            BlockingState,
            "FairyGUI popup/modal closed.",
            diagnostics: [],
            stackResult);
    }

    private FairyGuiUiFormPopupModalResult OpenTransient(
        FairyGuiUiFormPopupModalOpenRequest request,
        FairyGuiUiFormPopupModalOperation operation,
        FairyGuiUiFormLayerRole role,
        UiLayer requiredLayer)
    {
        if (!UiKey.TryNormalize(request.UiKey, out var normalizedKey) ||
            !_registry.TryGet(normalizedKey, out var descriptor))
        {
            var diagnostic = Diagnostic(
                "gf.ui.fairygui.popup_modal.uiform_missing",
                "FairyGUI popup/modal UIForm is not registered.",
                "Register the popup/modal UIForm descriptor before opening it through the Project Default controller.",
                new Dictionary<string, string>
                {
                    ["ui_key"] = request.UiKey,
                    ["owner_system"] = request.OwnerSystem,
                    ["owner_scope"] = request.OwnerScope,
                    ["operation"] = operation.ToString()
                },
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            return Result(
                operation,
                FairyGuiUiFormPopupModalStatus.MissingDescriptor,
                uiKey: null,
                handle: null,
                layerRole: role,
                BlockingState,
                "FairyGUI popup/modal UIForm is not registered.",
                [diagnostic]);
        }

        if (descriptor!.Layer != requiredLayer)
        {
            var diagnostic = UnsupportedSurfaceDiagnostic(
                descriptor.UiKey,
                request.OwnerSystem,
                expectedRole: role.ToString(),
                actualLayer: descriptor.Layer,
                actualRole: null);
            EmitDiagnostic(diagnostic);
            return Result(
                operation,
                FairyGuiUiFormPopupModalStatus.UnsupportedSurface,
                descriptor.UiKey,
                handle: null,
                role,
                BlockingState,
                "FairyGUI popup/modal descriptor uses an unsupported layer.",
                [diagnostic]);
        }

        var stackResult = _stack.Open(new FairyGuiUiFormStackOpenRequest(
            descriptor,
            request.OwnerSystem,
            request.OwnerScope,
            request.AllowDuplicate,
            role));
        if (!stackResult.Succeeded)
        {
            var diagnostic = StackRejectedDiagnostic(operation, descriptor.UiKey, request.OwnerSystem, stackResult);
            EmitDiagnostic(diagnostic);
            return Result(
                operation,
                FairyGuiUiFormPopupModalStatus.StackRejected,
                descriptor.UiKey,
                handle: null,
                role,
                BlockingState,
                "FairyGUI popup/modal stack open was rejected.",
                [diagnostic],
                stackResult);
        }

        var handle = stackResult.AffectedHandles.Last(affected =>
            string.Equals(affected.UiKey, descriptor.UiKey, StringComparison.Ordinal));
        if (role == FairyGuiUiFormLayerRole.Modal)
        {
            SetBlockingState(CreateBlockingState(handle, request.BlockingSource));
        }

        return Result(
            operation,
            FairyGuiUiFormPopupModalStatus.Succeeded,
            descriptor.UiKey,
            handle,
            role,
            BlockingState,
            "FairyGUI popup/modal opened.",
            diagnostics: [],
            stackResult);
    }

    private FairyGuiUiFormModalBlockingState CreateBlockingState(
        UiHandle modalHandle,
        FairyGuiUiFormModalBlockingSource source)
    {
        var activeScreen = _stack.Entries.LastOrDefault(entry => entry.LayerRole == FairyGuiUiFormLayerRole.Screen);
        return new FairyGuiUiFormModalBlockingState(
            blocksLowerLayers: true,
            modalHandle,
            activeScreen?.UiKey,
            [
                UiLayer.Background,
                UiLayer.Hud,
                UiLayer.Screen,
                UiLayer.Popup
            ],
            source);
    }

    private void SetBlockingState(FairyGuiUiFormModalBlockingState state)
    {
        lock (_sync)
        {
            _blockingState = state;
        }
    }

    private bool IsActiveModal(UiHandle handle)
    {
        return BlockingState.ActiveModalHandle is { } modalHandle &&
            modalHandle.InstanceId == handle.InstanceId &&
            string.Equals(modalHandle.UiKey, handle.UiKey, StringComparison.Ordinal);
    }

    private bool IsAlreadyClosed(UiHandle handle)
    {
        lock (_sync)
        {
            return _closedHandles.Contains(ClosedKey(handle));
        }
    }

    private void MarkClosed(UiHandle handle)
    {
        lock (_sync)
        {
            _closedHandles.Add(ClosedKey(handle));
        }
    }

    private static string ClosedKey(UiHandle handle)
    {
        return handle.InstanceId.ToString("D") + "|" + handle.UiKey;
    }

    private FairyGuiUiFormPopupModalDiagnostic UnsupportedSurfaceDiagnostic(
        string uiKey,
        string ownerSystem,
        string expectedRole,
        UiLayer actualLayer,
        FairyGuiUiFormLayerRole? actualRole)
    {
        return Diagnostic(
            "gf.ui.fairygui.popup_modal.unsupported_surface",
            "FairyGUI UIForm surface is not supported by the popup/modal controller.",
            "Register popups on Core Popup and modals on Core Overlay with adapter-local Modal role.",
            new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["owner_system"] = ownerSystem,
                ["expected_role"] = expectedRole,
                ["actual_layer"] = actualLayer.ToString(),
                ["actual_role"] = actualRole?.ToString() ?? "descriptor"
            },
            FrameworkDiagnosticSeverity.Warning);
    }

    private FairyGuiUiFormPopupModalDiagnostic StackRejectedDiagnostic(
        FairyGuiUiFormPopupModalOperation operation,
        string uiKey,
        string ownerSystem,
        FairyGuiUiFormStackOperationResult stackResult)
    {
        var first = stackResult.Diagnostics.FirstOrDefault();
        return Diagnostic(
            "gf.ui.fairygui.popup_modal.stack_rejected",
            "FairyGUI popup/modal stack operation was rejected.",
            "Inspect the UIForm stack diagnostic and correct layer, duplicate, or handle ownership before retrying.",
            new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
                ["owner_system"] = ownerSystem,
                ["operation"] = operation.ToString(),
                ["stack_operation"] = stackResult.Operation.ToString(),
                ["stack_status"] = stackResult.Status.ToString(),
                ["stack_error_code"] = first?.Code ?? "none"
            },
            first?.Severity ?? FrameworkDiagnosticSeverity.Warning);
    }

    private static IReadOnlyDictionary<string, string> ContextForHandle(
        UiHandle handle,
        string ownerSystem,
        IReadOnlyDictionary<string, string>? extraContext = null)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ui_key"] = handle.UiKey,
            ["handle"] = handle.InstanceId.ToString("D"),
            ["layer"] = handle.Layer.ToString(),
            ["owner_system"] = ownerSystem
        };

        if (extraContext is not null)
        {
            foreach (var pair in extraContext)
            {
                context[pair.Key] = pair.Value;
            }
        }

        return context;
    }

    private static FairyGuiUiFormPopupModalResult Result(
        FairyGuiUiFormPopupModalOperation operation,
        FairyGuiUiFormPopupModalStatus status,
        string? uiKey,
        UiHandle? handle,
        FairyGuiUiFormLayerRole? layerRole,
        FairyGuiUiFormModalBlockingState blockingState,
        string message,
        IReadOnlyList<FairyGuiUiFormPopupModalDiagnostic> diagnostics,
        FairyGuiUiFormStackOperationResult? stackResult = null)
    {
        return new FairyGuiUiFormPopupModalResult(
            operation,
            status,
            uiKey,
            handle,
            layerRole,
            blockingState,
            message,
            diagnostics,
            stackResult);
    }

    private static FairyGuiUiFormPopupModalDiagnostic Diagnostic(
        string code,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context,
        FrameworkDiagnosticSeverity severity)
    {
        return new FairyGuiUiFormPopupModalDiagnostic(
            code,
            message,
            severity,
            new FrameworkDiagnosticAction(
                "Fix FairyGUI popup/modal lifecycle",
                action,
                command: null,
                documentPath: EvidencePath),
            context);
    }

    private void EmitDiagnostic(FairyGuiUiFormPopupModalDiagnostic diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            "FairyGUI popup/modal issue",
            diagnostic.Message,
            diagnostic.BlocksCoreBoot,
            diagnostic.Context,
            [diagnostic.SuggestedAction],
            diagnostic.RelatedAdrIds,
            diagnostic.RelatedTraceabilityIds,
            diagnostic.Audience);
    }
}
