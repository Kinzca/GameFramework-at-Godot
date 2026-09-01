using System.Collections.ObjectModel;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local popup/modal operation kind for Project Default FairyGUI UIForms.
/// </summary>
public enum FairyGuiUiFormPopupModalOperation
{
    /// <summary>Open a popup UIForm above the active screen.</summary>
    OpenPopup,

    /// <summary>Open a modal UIForm above screens and popups.</summary>
    OpenModal,

    /// <summary>Close an active popup or modal UIForm.</summary>
    Close
}

/// <summary>
/// Adapter-local popup/modal operation status.
/// </summary>
public enum FairyGuiUiFormPopupModalStatus
{
    /// <summary>The popup/modal operation succeeded.</summary>
    Succeeded,

    /// <summary>The close request targeted a handle already closed by this controller.</summary>
    AlreadyClosed,

    /// <summary>The requested UI key is invalid or not registered.</summary>
    MissingDescriptor,

    /// <summary>The close request targeted a handle that is not tracked by the stack.</summary>
    MissingHandle,

    /// <summary>The descriptor or stack entry is not usable as the requested popup/modal surface.</summary>
    UnsupportedSurface,

    /// <summary>The host rejected or failed concrete surface close.</summary>
    HostCloseFailed,

    /// <summary>The adapter-local UIForm stack rejected the operation.</summary>
    StackRejected
}

/// <summary>
/// Source of lower-layer blocking for a modal UIForm.
/// </summary>
public enum FairyGuiUiFormModalBlockingSource
{
    /// <summary>No lower-layer blocking is active.</summary>
    None,

    /// <summary>Blocking is represented by adapter-local state only.</summary>
    AdapterState,

    /// <summary>Blocking is expected to be provided by the concrete FairyGUI runtime.</summary>
    FairyGuiRuntime,

    /// <summary>Blocking is represented by an explicit automated test seam.</summary>
    TestSeam
}

/// <summary>
/// Plain snapshot of modal lower-layer blocking state.
/// </summary>
public sealed record FairyGuiUiFormModalBlockingState
{
    /// <summary>Creates a modal blocking snapshot.</summary>
    public FairyGuiUiFormModalBlockingState(
        bool blocksLowerLayers,
        UiHandle? activeModalHandle,
        string? activeScreenUiKey,
        IReadOnlyList<UiLayer>? blockedLayers,
        FairyGuiUiFormModalBlockingSource source)
    {
        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source), "Modal blocking source must be defined.");
        }

        BlocksLowerLayers = blocksLowerLayers;
        ActiveModalHandle = activeModalHandle;
        ActiveModalUiKey = activeModalHandle?.UiKey;
        ActiveScreenUiKey = string.IsNullOrWhiteSpace(activeScreenUiKey)
            ? null
            : UiKey.Require(activeScreenUiKey);
        BlockedLayers = Array.AsReadOnly((blockedLayers ?? []).ToArray());
        Source = blocksLowerLayers ? source : FairyGuiUiFormModalBlockingSource.None;
    }

    /// <summary>Gets whether lower layers should currently be treated as blocked.</summary>
    public bool BlocksLowerLayers { get; }

    /// <summary>Gets the active modal handle, if a modal is blocking lower layers.</summary>
    public UiHandle? ActiveModalHandle { get; }

    /// <summary>Gets the active modal UI key, if present.</summary>
    public string? ActiveModalUiKey { get; }

    /// <summary>Gets the active screen UI key that sits below the modal, if known.</summary>
    public string? ActiveScreenUiKey { get; }

    /// <summary>Gets framework layers considered blocked by the modal.</summary>
    public IReadOnlyList<UiLayer> BlockedLayers { get; }

    /// <summary>Gets the source that owns the blocking claim.</summary>
    public FairyGuiUiFormModalBlockingSource Source { get; }

    /// <summary>Gets a reusable non-blocking snapshot.</summary>
    public static FairyGuiUiFormModalBlockingState None { get; } = new(
        blocksLowerLayers: false,
        activeModalHandle: null,
        activeScreenUiKey: null,
        blockedLayers: [],
        FairyGuiUiFormModalBlockingSource.None);
}

/// <summary>
/// Plain request for opening a popup or modal UIForm.
/// </summary>
public sealed record FairyGuiUiFormPopupModalOpenRequest
{
    /// <summary>Creates a popup/modal open request.</summary>
    public FairyGuiUiFormPopupModalOpenRequest(
        string uiKey,
        string ownerSystem,
        string? ownerScope = null,
        bool allowDuplicate = false,
        FairyGuiUiFormModalBlockingSource blockingSource = FairyGuiUiFormModalBlockingSource.AdapterState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);
        if (!Enum.IsDefined(blockingSource))
        {
            throw new ArgumentOutOfRangeException(nameof(blockingSource), "Modal blocking source must be defined.");
        }

        UiKey = uiKey.Trim();
        OwnerSystem = ownerSystem.Trim();
        OwnerScope = string.IsNullOrWhiteSpace(ownerScope) ? UiKey : ownerScope.Trim();
        AllowDuplicate = allowDuplicate;
        BlockingSource = blockingSource == FairyGuiUiFormModalBlockingSource.None
            ? FairyGuiUiFormModalBlockingSource.AdapterState
            : blockingSource;
    }

    /// <summary>Gets the requested UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the owner system requesting the surface.</summary>
    public string OwnerSystem { get; }

    /// <summary>Gets the owner scope, such as a screen route or feature id.</summary>
    public string OwnerScope { get; }

    /// <summary>Gets whether duplicate popup keys may be opened when policy permits it.</summary>
    public bool AllowDuplicate { get; }

    /// <summary>Gets the modal blocking source to record when opening a modal.</summary>
    public FairyGuiUiFormModalBlockingSource BlockingSource { get; }
}

/// <summary>
/// Plain request for closing a popup or modal UIForm.
/// </summary>
public sealed record FairyGuiUiFormPopupModalCloseRequest
{
    /// <summary>Creates a popup/modal close request.</summary>
    public FairyGuiUiFormPopupModalCloseRequest(UiHandle handle, string ownerSystem)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        Handle = handle;
        OwnerSystem = ownerSystem.Trim();
    }

    /// <summary>Gets the handle to close.</summary>
    public UiHandle Handle { get; }

    /// <summary>Gets the owner system requesting close.</summary>
    public string OwnerSystem { get; }
}

/// <summary>
/// Plain diagnostic emitted by the Project Default popup/modal controller.
/// </summary>
public sealed record FairyGuiUiFormPopupModalDiagnostic
{
    /// <summary>Creates a popup/modal diagnostic.</summary>
    public FairyGuiUiFormPopupModalDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        FrameworkDiagnosticAction suggestedAction,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(suggestedAction);

        Code = code.Trim();
        SystemId = "GF-UI";
        Message = message.Trim();
        Severity = severity;
        SuggestedAction = suggestedAction;
        Audience = FrameworkDiagnosticAudience.Developer;
        BlocksCoreBoot = false;
        Context = CopyContext(context);
        RelatedAdrIds = Array.AsReadOnly(["ADR-0009", "ADR-0016"]);
        RelatedTraceabilityIds = Array.AsReadOnly([
            "TR-game-concept-005",
            "TR-systems-index-013",
            "TR-systems-index-017"
        ]);
    }

    /// <summary>Gets the stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning system id.</summary>
    public string SystemId { get; }

    /// <summary>Gets a readable diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets the target diagnostic audience.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Gets the suggested remediation action.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Gets whether this issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot { get; }

    /// <summary>Gets sanitized plain-string context.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    /// <summary>Gets related ADR ids.</summary>
    public IReadOnlyList<string> RelatedAdrIds { get; }

    /// <summary>Gets related traceability ids.</summary>
    public IReadOnlyList<string> RelatedTraceabilityIds { get; }

    private static IReadOnlyDictionary<string, string> CopyContext(IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return ReadOnlyDictionary<string, string>.Empty;
        }

        return new ReadOnlyDictionary<string, string>(
            context.ToDictionary(
                pair => RequireContextKey(pair.Key),
                pair => SanitizeContextValue(pair.Value),
                StringComparer.Ordinal));
    }

    private static string RequireContextKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return key.Trim();
    }

    private static string SanitizeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return IsUnsafeContextValue(normalized)
            ? "[redacted]"
            : normalized;
    }

    private static bool IsUnsafeContextValue(string normalized)
    {
        return normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.Contains("\\", StringComparison.Ordinal) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.StartsWith("~/", StringComparison.Ordinal) ||
            IsWindowsAbsolutePath(normalized);
    }

    private static bool IsWindowsAbsolutePath(string normalized)
    {
        return normalized.Length >= 3 &&
            char.IsLetter(normalized[0]) &&
            normalized[1] == ':' &&
            normalized[2] is '/' or '\\';
    }
}

/// <summary>
/// Plain result returned by popup/modal lifecycle operations.
/// </summary>
public sealed record FairyGuiUiFormPopupModalResult
{
    /// <summary>Creates a popup/modal operation result.</summary>
    public FairyGuiUiFormPopupModalResult(
        FairyGuiUiFormPopupModalOperation operation,
        FairyGuiUiFormPopupModalStatus status,
        string? uiKey,
        UiHandle? handle,
        FairyGuiUiFormLayerRole? layerRole,
        FairyGuiUiFormModalBlockingState blockingState,
        string message,
        IReadOnlyList<FairyGuiUiFormPopupModalDiagnostic>? diagnostics = null,
        FairyGuiUiFormStackOperationResult? stackResult = null)
    {
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), "Popup/modal operation must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Popup/modal status must be defined.");
        }

        ArgumentNullException.ThrowIfNull(blockingState);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var diagnosticList = diagnostics?.ToArray() ?? [];
        if (IsFailure(status) && diagnosticList.Length == 0)
        {
            throw new ArgumentException("Failed popup/modal results must include diagnostics.", nameof(diagnostics));
        }

        Operation = operation;
        Status = status;
        UiKey = string.IsNullOrWhiteSpace(uiKey) ? null : GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        Handle = handle;
        LayerRole = layerRole;
        BlockingState = blockingState;
        Message = message.Trim();
        Diagnostics = Array.AsReadOnly(diagnosticList);
        StackResult = stackResult;
    }

    /// <summary>Gets the operation kind.</summary>
    public FairyGuiUiFormPopupModalOperation Operation { get; }

    /// <summary>Gets the operation status.</summary>
    public FairyGuiUiFormPopupModalStatus Status { get; }

    /// <summary>Gets whether the operation succeeded.</summary>
    public bool Succeeded => Status == FairyGuiUiFormPopupModalStatus.Succeeded;

    /// <summary>Gets whether the operation was a valid no-op.</summary>
    public bool IsNoOp => Status == FairyGuiUiFormPopupModalStatus.AlreadyClosed;

    /// <summary>Gets whether the operation failed.</summary>
    public bool Failed => IsFailure(Status);

    /// <summary>Gets the target UI key, if known.</summary>
    public string? UiKey { get; }

    /// <summary>Gets the affected handle, when available.</summary>
    public UiHandle? Handle { get; }

    /// <summary>Gets the adapter-local layer role involved in the operation.</summary>
    public FairyGuiUiFormLayerRole? LayerRole { get; }

    /// <summary>Gets the modal blocking snapshot after the operation.</summary>
    public FairyGuiUiFormModalBlockingState BlockingState { get; }

    /// <summary>Gets a readable operation message.</summary>
    public string Message { get; }

    /// <summary>Gets diagnostics produced by the operation.</summary>
    public IReadOnlyList<FairyGuiUiFormPopupModalDiagnostic> Diagnostics { get; }

    /// <summary>Gets the underlying stack result, when one was attempted.</summary>
    public FairyGuiUiFormStackOperationResult? StackResult { get; }

    private static bool IsFailure(FairyGuiUiFormPopupModalStatus status)
    {
        return status is not FairyGuiUiFormPopupModalStatus.Succeeded and
            not FairyGuiUiFormPopupModalStatus.AlreadyClosed;
    }
}
