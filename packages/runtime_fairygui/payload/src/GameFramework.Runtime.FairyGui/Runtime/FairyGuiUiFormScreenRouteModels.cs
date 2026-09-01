using System.Collections.ObjectModel;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Operation requested from the adapter-local FairyGUI UIForm screen router.
/// </summary>
public enum FairyGuiUiFormScreenRouteOperation
{
    /// <summary>Resolve route metadata without changing stack state.</summary>
    Resolve,

    /// <summary>Navigate to a registered screen route.</summary>
    Navigate,

    /// <summary>Navigate back to the previous screen route.</summary>
    Back
}

/// <summary>
/// Result status for a FairyGUI UIForm screen route operation.
/// </summary>
public enum FairyGuiUiFormScreenRouteStatus
{
    /// <summary>The route operation changed or resolved state successfully.</summary>
    Succeeded,

    /// <summary>The route operation was valid but did not need to change state.</summary>
    NoOp,

    /// <summary>The route operation failed and preserved existing route state.</summary>
    Failed
}

/// <summary>
/// First failing stage for route diagnostics.
/// </summary>
public enum FairyGuiUiFormScreenRouteFailureStage
{
    /// <summary>No failure occurred.</summary>
    None,

    /// <summary>The route id was invalid or unknown.</summary>
    RouteLookup,

    /// <summary>The target UIForm descriptor could not be resolved.</summary>
    UiFormDescriptorLookup,

    /// <summary>The target UIForm resource key failed GF-RESOURCE resolution.</summary>
    ResourceResolution,

    /// <summary>The UIForm stack rejected the screen open or replacement.</summary>
    Open,

    /// <summary>The back stack was empty or inconsistent with active screen state.</summary>
    BackStack
}

/// <summary>
/// Explicit fallback or degraded-route decision for route failures.
/// </summary>
public enum FairyGuiUiFormScreenRouteFallbackDecision
{
    /// <summary>No fallback decision is needed.</summary>
    None,

    /// <summary>Keep the current route active and do not mutate UIForm stack state.</summary>
    PreserveCurrentRoute,

    /// <summary>Use the Godot-native fallback UI path instead of the FairyGUI route.</summary>
    UseGodotNativeFallback,

    /// <summary>Disable this route until registration, resource, or adapter setup is repaired.</summary>
    DisableFairyGuiRoute
}

/// <summary>
/// Adapter-local route policy for one screen route.
/// </summary>
public sealed record FairyGuiUiFormScreenRoutePolicy
{
    /// <summary>Creates a route policy.</summary>
    public FairyGuiUiFormScreenRoutePolicy(
        bool recordsBackStack = true,
        bool preservesCurrentRouteOnFailure = true,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackOnFailure = FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback)
    {
        if (!Enum.IsDefined(fallbackOnFailure))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackOnFailure), "Fallback decision must be defined.");
        }

        RecordsBackStack = recordsBackStack;
        PreservesCurrentRouteOnFailure = preservesCurrentRouteOnFailure;
        FallbackOnFailure = fallbackOnFailure;
    }

    /// <summary>Gets whether navigation to this route records the previous screen for back navigation.</summary>
    public bool RecordsBackStack { get; }

    /// <summary>Gets whether failed navigation must preserve the currently active route.</summary>
    public bool PreservesCurrentRouteOnFailure { get; }

    /// <summary>Gets the fallback decision when this route cannot activate.</summary>
    public FairyGuiUiFormScreenRouteFallbackDecision FallbackOnFailure { get; }
}

/// <summary>
/// Adapter-local screen route descriptor mapping a stable route id to a UI key.
/// </summary>
public sealed record FairyGuiUiFormScreenRouteDescriptor
{
    /// <summary>Creates a screen route descriptor.</summary>
    public FairyGuiUiFormScreenRouteDescriptor(
        string routeId,
        string uiKey,
        FairyGuiUiFormScreenRoutePolicy? policy = null,
        string? displayName = null)
    {
        RouteId = string.IsNullOrWhiteSpace(routeId) ? string.Empty : routeId.Trim();
        UiKey = string.IsNullOrWhiteSpace(uiKey) ? string.Empty : uiKey.Trim();
        Policy = policy ?? new FairyGuiUiFormScreenRoutePolicy();
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
    }

    /// <summary>Gets the stable screen route id.</summary>
    public string RouteId { get; }

    /// <summary>Gets the stable target UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets adapter-local route behavior.</summary>
    public FairyGuiUiFormScreenRoutePolicy Policy { get; }

    /// <summary>Gets optional display text for evidence or editor tooling.</summary>
    public string? DisplayName { get; }
}

/// <summary>
/// Plain entry recorded in the screen route back stack.
/// </summary>
public sealed record FairyGuiUiFormScreenBackStackEntry
{
    /// <summary>Creates a back stack entry.</summary>
    public FairyGuiUiFormScreenBackStackEntry(string routeId, string uiKey, UiHandle handle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(uiKey);
        ArgumentNullException.ThrowIfNull(handle);

        RouteId = ResourceKey.Require(routeId);
        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        Handle = handle;
    }

    /// <summary>Gets the screen route id.</summary>
    public string RouteId { get; }

    /// <summary>Gets the screen UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the UI handle that was active when this back-stack entry was recorded.</summary>
    public UiHandle Handle { get; }
}

/// <summary>
/// Plain diagnostic emitted by the Project Default FairyGUI screen router.
/// </summary>
public sealed record FairyGuiUiFormScreenRouteDiagnostic
{
    /// <summary>Creates a screen route diagnostic.</summary>
    public FairyGuiUiFormScreenRouteDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        FrameworkDiagnosticAction suggestedAction,
        FairyGuiUiFormScreenRouteFailureStage stage,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackDecision,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(suggestedAction);
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), "Route failure stage must be defined.");
        }

        if (!Enum.IsDefined(fallbackDecision))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackDecision), "Route fallback decision must be defined.");
        }

        Code = code.Trim();
        SystemId = "GF-UI";
        Message = message.Trim();
        Severity = severity;
        SuggestedAction = suggestedAction;
        Audience = FrameworkDiagnosticAudience.Developer;
        BlocksCoreBoot = false;
        Stage = stage;
        FallbackDecision = fallbackDecision;
        Context = CopyContext(context);
        RelatedAdrIds = Array.AsReadOnly(["ADR-0007", "ADR-0009", "ADR-0016"]);
        RelatedTraceabilityIds = Array.AsReadOnly([
            "TR-game-concept-004",
            "TR-systems-index-013",
            "TR-systems-index-017",
            "TR-systems-index-021"
        ]);
    }

    /// <summary>Gets the stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning system id.</summary>
    public string SystemId { get; }

    /// <summary>Gets the diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets the diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets the primary diagnostic audience.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Gets the suggested remediation action.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Gets whether this Project Default route issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot { get; }

    /// <summary>Gets the first failing route stage.</summary>
    public FairyGuiUiFormScreenRouteFailureStage Stage { get; }

    /// <summary>Gets the explicit fallback or degraded-route decision.</summary>
    public FairyGuiUiFormScreenRouteFallbackDecision FallbackDecision { get; }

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
/// Plain result returned by FairyGUI screen route operations.
/// </summary>
public sealed record FairyGuiUiFormScreenRouteResult
{
    /// <summary>Creates a screen route result.</summary>
    public FairyGuiUiFormScreenRouteResult(
        FairyGuiUiFormScreenRouteOperation operation,
        FairyGuiUiFormScreenRouteStatus status,
        string? routeId,
        string? targetRouteId,
        string? uiKey,
        UiHandle? handle,
        FairyGuiUiFormScreenRouteFailureStage stage,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackDecision,
        string message,
        IReadOnlyList<FairyGuiUiFormScreenRouteDiagnostic>? diagnostics = null,
        IReadOnlyList<FairyGuiUiFormScreenBackStackEntry>? backStack = null,
        FairyGuiUiFormStackOperationResult? stackResult = null)
    {
        if (!Enum.IsDefined(operation))
        {
            throw new ArgumentOutOfRangeException(nameof(operation), "Route operation must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Route status must be defined.");
        }

        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), "Route stage must be defined.");
        }

        if (!Enum.IsDefined(fallbackDecision))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackDecision), "Fallback decision must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var diagnosticList = diagnostics?.ToArray() ?? [];
        if (status == FairyGuiUiFormScreenRouteStatus.Failed && diagnosticList.Length == 0)
        {
            throw new ArgumentException("Failed route results must include diagnostics.", nameof(diagnostics));
        }

        Operation = operation;
        Status = status;
        RouteId = NormalizeOptionalRoute(routeId);
        TargetRouteId = NormalizeOptionalRoute(targetRouteId);
        UiKey = NormalizeOptionalUiKey(uiKey);
        Handle = handle;
        Stage = stage;
        FallbackDecision = fallbackDecision;
        Message = message.Trim();
        Diagnostics = Array.AsReadOnly(diagnosticList);
        BackStack = Array.AsReadOnly((backStack ?? []).ToArray());
        StackResult = stackResult;
    }

    /// <summary>Gets the route operation kind.</summary>
    public FairyGuiUiFormScreenRouteOperation Operation { get; }

    /// <summary>Gets the operation status.</summary>
    public FairyGuiUiFormScreenRouteStatus Status { get; }

    /// <summary>Gets whether the route operation succeeded and changed or resolved state.</summary>
    public bool Succeeded => Status == FairyGuiUiFormScreenRouteStatus.Succeeded;

    /// <summary>Gets whether the route operation was valid but did not change state.</summary>
    public bool IsNoOp => Status == FairyGuiUiFormScreenRouteStatus.NoOp;

    /// <summary>Gets whether the route operation failed.</summary>
    public bool Failed => Status == FairyGuiUiFormScreenRouteStatus.Failed;

    /// <summary>Gets the source or resolved route id, when available.</summary>
    public string? RouteId { get; }

    /// <summary>Gets the target route id, when this is a navigation/back operation.</summary>
    public string? TargetRouteId { get; }

    /// <summary>Gets the target UI key, when available.</summary>
    public string? UiKey { get; }

    /// <summary>Gets the target UI handle when navigation opened a screen.</summary>
    public UiHandle? Handle { get; }

    /// <summary>Gets the first failing stage, or None on success.</summary>
    public FairyGuiUiFormScreenRouteFailureStage Stage { get; }

    /// <summary>Gets the explicit fallback/degraded decision.</summary>
    public FairyGuiUiFormScreenRouteFallbackDecision FallbackDecision { get; }

    /// <summary>Gets a readable operation message.</summary>
    public string Message { get; }

    /// <summary>Gets diagnostics produced by the operation.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenRouteDiagnostic> Diagnostics { get; }

    /// <summary>Gets the post-operation back stack snapshot.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenBackStackEntry> BackStack { get; }

    /// <summary>Gets the underlying stack operation result, when one was attempted.</summary>
    public FairyGuiUiFormStackOperationResult? StackResult { get; }

    private static string? NormalizeOptionalRoute(string? routeId)
    {
        return string.IsNullOrWhiteSpace(routeId) ? null : ResourceKey.Require(routeId);
    }

    private static string? NormalizeOptionalUiKey(string? uiKey)
    {
        return string.IsNullOrWhiteSpace(uiKey) ? null : GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
    }
}

/// <summary>
/// Validation result for a FairyGUI screen route registry.
/// </summary>
public sealed record FairyGuiUiFormScreenRouteRegistrationResult
{
    /// <summary>Creates a route registration result.</summary>
    public FairyGuiUiFormScreenRouteRegistrationResult(
        IReadOnlyList<FairyGuiUiFormScreenRouteDescriptor> routes,
        IReadOnlyList<FairyGuiUiFormScreenRouteDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(diagnostics);

        Routes = Array.AsReadOnly(routes.ToArray());
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets whether route registration validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets whether any route issue blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot => Diagnostics.Any(diagnostic => diagnostic.BlocksCoreBoot);

    /// <summary>Gets routes that passed validation.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenRouteDescriptor> Routes { get; }

    /// <summary>Gets validation diagnostics.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenRouteDiagnostic> Diagnostics { get; }
}

/// <summary>
/// Adapter-local registry for Project Default FairyGUI screen routes.
/// </summary>
public sealed class FairyGuiUiFormScreenRouteRegistry
{
    private readonly IReadOnlyDictionary<string, FairyGuiUiFormScreenRouteDescriptor> _routesById;

    private FairyGuiUiFormScreenRouteRegistry(IReadOnlyDictionary<string, FairyGuiUiFormScreenRouteDescriptor> routesById)
    {
        _routesById = routesById;
    }

    /// <summary>Gets registered routes in deterministic route-id order.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenRouteDescriptor> Routes =>
        Array.AsReadOnly(_routesById.Values.OrderBy(route => route.RouteId, StringComparer.Ordinal).ToArray());

    /// <summary>Gets the number of registered screen routes.</summary>
    public int Count => _routesById.Count;

    /// <summary>Returns whether the registry contains a route id.</summary>
    public bool Contains(string routeId)
    {
        return ResourceKey.TryNormalize(routeId, out var normalizedRouteId) &&
            _routesById.ContainsKey(normalizedRouteId);
    }

    /// <summary>Attempts to resolve a route descriptor by route id.</summary>
    public bool TryGet(string routeId, out FairyGuiUiFormScreenRouteDescriptor? route)
    {
        if (!ResourceKey.TryNormalize(routeId, out var normalizedRouteId))
        {
            route = null;
            return false;
        }

        return _routesById.TryGetValue(normalizedRouteId, out route);
    }

    /// <summary>Creates a screen route registry when all route descriptors are valid.</summary>
    public static FairyGuiUiFormScreenRouteRegistrationResult TryCreate(
        IEnumerable<FairyGuiUiFormScreenRouteDescriptor?> routes,
        out FairyGuiUiFormScreenRouteRegistry? registry)
    {
        ArgumentNullException.ThrowIfNull(routes);

        var routeList = routes.ToArray();
        var validRoutes = new List<FairyGuiUiFormScreenRouteDescriptor>();
        var diagnostics = new List<FairyGuiUiFormScreenRouteDiagnostic>();
        var routeCounts = CountRouteIds(routeList);
        var reportedDuplicateRouteIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var route in routeList)
        {
            if (ValidateCandidateRoute(route, routeCounts, reportedDuplicateRouteIds, diagnostics))
            {
                validRoutes.Add(new FairyGuiUiFormScreenRouteDescriptor(
                    ResourceKey.Require(route!.RouteId),
                    GameFrameworkAtGodot.Core.UiKey.Require(route.UiKey),
                    route.Policy,
                    route.DisplayName));
            }
        }

        if (diagnostics.Count > 0)
        {
            registry = null;
            return new FairyGuiUiFormScreenRouteRegistrationResult(validRoutes, diagnostics);
        }

        registry = new FairyGuiUiFormScreenRouteRegistry(
            validRoutes.ToDictionary(route => route.RouteId, StringComparer.Ordinal));
        return new FairyGuiUiFormScreenRouteRegistrationResult(validRoutes, diagnostics);
    }

    /// <summary>Creates a registry or throws if any route descriptor fails validation.</summary>
    public static FairyGuiUiFormScreenRouteRegistry Create(IEnumerable<FairyGuiUiFormScreenRouteDescriptor?> routes)
    {
        var result = TryCreate(routes, out var registry);
        if (!result.Succeeded)
        {
            throw new ArgumentException(result.Diagnostics[0].Message, nameof(routes));
        }

        return registry!;
    }

    private static bool ValidateCandidateRoute(
        FairyGuiUiFormScreenRouteDescriptor? route,
        IReadOnlyDictionary<string, int> routeCounts,
        HashSet<string> reportedDuplicateRouteIds,
        List<FairyGuiUiFormScreenRouteDiagnostic> diagnostics)
    {
        if (route is null)
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.route.descriptor_null",
                "FairyGUI screen route descriptor is null.",
                "Remove the null route descriptor or replace it with a complete screen route descriptor.",
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                new Dictionary<string, string> { ["route"] = "null" }));
            return false;
        }

        var diagnosticCountBeforeRoute = diagnostics.Count;
        if (!ResourceKey.TryNormalize(route.RouteId, out var normalizedRouteId))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.route.invalid_route_id",
                "FairyGUI screen route id is invalid.",
                "Use lowercase stable route ids with letters, digits, '.', '_' or '-'.",
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                new Dictionary<string, string> { ["route_id"] = route.RouteId }));
        }

        if (!GameFrameworkAtGodot.Core.UiKey.TryNormalize(route.UiKey, out _))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.route.invalid_ui_key",
                "FairyGUI screen route target UI key is invalid.",
                "Map each route to a normalized UI key registered by the UIForm registry.",
                FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                new Dictionary<string, string>
                {
                    ["route_id"] = route.RouteId,
                    ["ui_key"] = route.UiKey
                }));
        }

        var hasRouteDiagnostics = diagnostics.Count > diagnosticCountBeforeRoute;
        var hasDuplicateRoute = false;
        if (normalizedRouteId is not null &&
            routeCounts.TryGetValue(normalizedRouteId, out var routeCount) &&
            routeCount > 1 &&
            reportedDuplicateRouteIds.Add(normalizedRouteId))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.route.duplicate_route_id",
                $"FairyGUI screen route `{normalizedRouteId}` is registered more than once.",
                "Keep exactly one descriptor for each stable screen route id.",
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                new Dictionary<string, string> { ["route_id"] = normalizedRouteId }));
            hasDuplicateRoute = true;
        }

        return !hasRouteDiagnostics && !hasDuplicateRoute;
    }

    private static IReadOnlyDictionary<string, int> CountRouteIds(IEnumerable<FairyGuiUiFormScreenRouteDescriptor?> routes)
    {
        return routes
            .Where(route => route is not null && ResourceKey.TryNormalize(route.RouteId, out _))
            .Select(route => ResourceKey.Require(route!.RouteId))
            .GroupBy(routeId => routeId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
    }

    internal static FairyGuiUiFormScreenRouteDiagnostic CreateDiagnostic(
        string code,
        string message,
        string action,
        FairyGuiUiFormScreenRouteFailureStage stage,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackDecision,
        IReadOnlyDictionary<string, string> context,
        FrameworkDiagnosticSeverity severity = FrameworkDiagnosticSeverity.Warning)
    {
        return new FairyGuiUiFormScreenRouteDiagnostic(
            code,
            message,
            severity,
            new FrameworkDiagnosticAction(
                "Fix FairyGUI screen route",
                action,
                command: null,
                documentPath: "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md"),
            stage,
            fallbackDecision,
            context);
    }
}
