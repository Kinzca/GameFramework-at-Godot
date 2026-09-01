using System.Collections.ObjectModel;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local semantic role for FairyGUI UIForm layer policy.
/// </summary>
public enum FairyGuiUiFormLayerRole
{
    /// <summary>Background UI below the primary screen.</summary>
    Background,

    /// <summary>HUD UI above the primary screen.</summary>
    Hud,

    /// <summary>Primary screen UIForm.</summary>
    Screen,

    /// <summary>Transient popup UIForm.</summary>
    Popup,

    /// <summary>Modal UIForm backed by the framework overlay layer.</summary>
    Modal,

    /// <summary>System or overlay UIForm backed by the framework overlay layer.</summary>
    SystemOverlay,

    /// <summary>Loading or transition UIForm.</summary>
    Loading
}

/// <summary>
/// UIForm stack operation kind.
/// </summary>
public enum FairyGuiUiFormStackOperation
{
    /// <summary>Open or push a UIForm onto the stack.</summary>
    Open,

    /// <summary>Replace the active entry for a replaceable role.</summary>
    Replace,

    /// <summary>Close the current top-most UIForm.</summary>
    CloseTop,

    /// <summary>Close one UIForm by handle.</summary>
    CloseHandle,

    /// <summary>Close transient UIForms until the active screen is top-most.</summary>
    CloseToScreen,

    /// <summary>Clear all UIForms tracked by the stack.</summary>
    Clear,

    /// <summary>Update lifecycle state for a tracked UIForm.</summary>
    LifecycleTransition
}

/// <summary>
/// UIForm stack operation result status.
/// </summary>
public enum FairyGuiUiFormStackOperationStatus
{
    /// <summary>The operation changed stack state successfully.</summary>
    Succeeded,

    /// <summary>The operation was valid but did not need to change stack state.</summary>
    NoOp,

    /// <summary>The operation was rejected and stack state was preserved.</summary>
    Failed
}

/// <summary>
/// Plain Project Default diagnostic emitted by the FairyGUI UIForm stack.
/// </summary>
public sealed record FairyGuiUiFormStackDiagnostic
{
    /// <summary>Creates a stack diagnostic.</summary>
    public FairyGuiUiFormStackDiagnostic(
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
            "TR-game-concept-004",
            "TR-game-concept-005",
            "TR-systems-index-013",
            "TR-systems-index-017",
            "TR-systems-index-021"
        ]);
    }

    /// <summary>Gets the stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning systems-index id.</summary>
    public string SystemId { get; }

    /// <summary>Gets the readable diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets the diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets the primary diagnostic audience.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Gets the suggested action for this stack issue.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Gets whether this Project Default issue blocks reusable Core boot.</summary>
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
/// Request for opening or replacing a FairyGUI UIForm in the adapter-local stack.
/// </summary>
public sealed record FairyGuiUiFormStackOpenRequest
{
    /// <summary>Creates a UIForm stack open request.</summary>
    public FairyGuiUiFormStackOpenRequest(
        FairyGuiUiFormDescriptor descriptor,
        string ownerSystem,
        string? ownerScope = null,
        bool allowDuplicate = false,
        FairyGuiUiFormLayerRole? requestedRole = null,
        UiHandle? openedHandle = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);

        Descriptor = descriptor;
        OwnerSystem = ownerSystem.Trim();
        OwnerScope = string.IsNullOrWhiteSpace(ownerScope) ? descriptor.UiKey : ownerScope.Trim();
        AllowDuplicate = allowDuplicate;
        RequestedRole = requestedRole;
        OpenedHandle = openedHandle;
    }

    /// <summary>Gets the registered UIForm descriptor to open.</summary>
    public FairyGuiUiFormDescriptor Descriptor { get; }

    /// <summary>Gets the stable owner system that requested this UIForm.</summary>
    public string OwnerSystem { get; }

    /// <summary>Gets the stable owner scope, such as a route id or procedure id.</summary>
    public string OwnerScope { get; }

    /// <summary>Gets whether a duplicate key may be opened when layer policy permits it.</summary>
    public bool AllowDuplicate { get; }

    /// <summary>Gets an explicit adapter-local role override, or null to use the policy default for the Core layer.</summary>
    public FairyGuiUiFormLayerRole? RequestedRole { get; }

    /// <summary>Gets an already-open Core UI handle that should be tracked by the stack instead of creating a synthetic handle.</summary>
    public UiHandle? OpenedHandle { get; }
}

/// <summary>
/// Plain adapter-local stack entry for one open FairyGUI UIForm.
/// </summary>
public sealed record FairyGuiUiFormStackEntry
{
    /// <summary>Creates a UIForm stack entry.</summary>
    public FairyGuiUiFormStackEntry(
        UiHandle handle,
        FairyGuiUiFormLayerRole layerRole,
        FairyGuiUiFormLifecycleState state,
        string ownerSystem,
        string ownerScope,
        long openSequence)
    {
        ArgumentNullException.ThrowIfNull(handle);
        if (!Enum.IsDefined(layerRole))
        {
            throw new ArgumentOutOfRangeException(nameof(layerRole), "UIForm layer role must be defined.");
        }

        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), "UIForm lifecycle state must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ownerSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerScope);

        Handle = handle;
        UiKey = handle.UiKey;
        Layer = handle.Layer;
        LayerRole = layerRole;
        State = state;
        OwnerSystem = ownerSystem.Trim();
        OwnerScope = ownerScope.Trim();
        OpenSequence = openSequence < 0 ? 0 : openSequence;
    }

    /// <summary>Gets the framework handle for this open UIForm.</summary>
    public UiHandle Handle { get; }

    /// <summary>Gets the normalized framework UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the adapter-local layer role.</summary>
    public FairyGuiUiFormLayerRole LayerRole { get; }

    /// <summary>Gets the current adapter-local lifecycle state.</summary>
    public FairyGuiUiFormLifecycleState State { get; }

    /// <summary>Gets the stable owner system that opened this entry.</summary>
    public string OwnerSystem { get; }

    /// <summary>Gets the stable owner scope that opened this entry.</summary>
    public string OwnerScope { get; }

    /// <summary>Gets deterministic insertion order inside a layer role.</summary>
    public long OpenSequence { get; }

    /// <summary>Creates a copy with a different lifecycle state.</summary>
    public FairyGuiUiFormStackEntry WithState(FairyGuiUiFormLifecycleState state)
    {
        return new FairyGuiUiFormStackEntry(Handle, LayerRole, state, OwnerSystem, OwnerScope, OpenSequence);
    }
}

/// <summary>
/// Plain result for a FairyGUI UIForm stack operation.
/// </summary>
public sealed record FairyGuiUiFormStackOperationResult
{
    /// <summary>Creates a stack operation result.</summary>
    public FairyGuiUiFormStackOperationResult(
        FairyGuiUiFormStackOperation operation,
        FairyGuiUiFormStackOperationStatus status,
        string message,
        IReadOnlyList<UiHandle>? affectedHandles = null,
        IReadOnlyList<FairyGuiUiFormStackEntry>? entries = null,
        IReadOnlyList<FairyGuiUiFormStackDiagnostic>? diagnostics = null)
    {
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), "UIForm stack operation must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "UIForm stack operation status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var diagnosticList = diagnostics?.ToArray() ?? [];
        if (status == FairyGuiUiFormStackOperationStatus.Failed && diagnosticList.Length == 0)
        {
            throw new ArgumentException("Failed stack operations must include a diagnostic.", nameof(diagnostics));
        }

        Operation = operation;
        Status = status;
        Message = message.Trim();
        AffectedHandles = Array.AsReadOnly((affectedHandles ?? []).ToArray());
        Entries = Array.AsReadOnly((entries ?? []).ToArray());
        Diagnostics = Array.AsReadOnly(diagnosticList);
    }

    /// <summary>Gets the operation kind.</summary>
    public FairyGuiUiFormStackOperation Operation { get; }

    /// <summary>Gets the operation result status.</summary>
    public FairyGuiUiFormStackOperationStatus Status { get; }

    /// <summary>Gets whether the operation succeeded and changed stack state.</summary>
    public bool Succeeded => Status == FairyGuiUiFormStackOperationStatus.Succeeded;

    /// <summary>Gets whether the operation was valid but did not change stack state.</summary>
    public bool IsNoOp => Status == FairyGuiUiFormStackOperationStatus.NoOp;

    /// <summary>Gets whether the operation failed.</summary>
    public bool Failed => Status == FairyGuiUiFormStackOperationStatus.Failed;

    /// <summary>Gets a readable operation message.</summary>
    public string Message { get; }

    /// <summary>Gets handles affected by the operation in deterministic order.</summary>
    public IReadOnlyList<UiHandle> AffectedHandles { get; }

    /// <summary>Gets a post-operation stack snapshot.</summary>
    public IReadOnlyList<FairyGuiUiFormStackEntry> Entries { get; }

    /// <summary>Gets operation diagnostics.</summary>
    public IReadOnlyList<FairyGuiUiFormStackDiagnostic> Diagnostics { get; }
}
