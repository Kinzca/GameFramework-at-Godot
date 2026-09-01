using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local screen route and back-stack service for Project Default FairyGUI UIForms.
/// </summary>
public sealed class FairyGuiUiFormScreenRouter
{
    private const string OwnerSystem = "projectdefault.fairygui.screen_router";

    private readonly object _sync = new();
    private readonly FairyGuiUiFormScreenRouteRegistry _routeRegistry;
    private readonly FairyGuiUiFormRegistry _uiFormRegistry;
    private readonly FairyGuiUiFormStack _stack;
    private readonly IResourceService _resourceService;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly List<FairyGuiUiFormScreenBackStackEntry> _backStack = [];
    private FairyGuiUiFormScreenBackStackEntry? _activeScreen;

    /// <summary>Creates a FairyGUI UIForm screen router.</summary>
    public FairyGuiUiFormScreenRouter(
        FairyGuiUiFormScreenRouteRegistry routeRegistry,
        FairyGuiUiFormRegistry uiFormRegistry,
        IResourceService resourceService,
        FairyGuiUiFormStack? stack = null,
        IFrameworkDiagnostics? diagnostics = null)
    {
        _routeRegistry = routeRegistry ?? throw new ArgumentNullException(nameof(routeRegistry));
        _uiFormRegistry = uiFormRegistry ?? throw new ArgumentNullException(nameof(uiFormRegistry));
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
        _stack = stack ?? new FairyGuiUiFormStack();
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
    }

    /// <summary>Gets the adapter-local UIForm stack used by this router.</summary>
    public FairyGuiUiFormStack Stack => _stack;

    /// <summary>Gets the currently active screen route, if one has been opened through this router.</summary>
    public FairyGuiUiFormScreenBackStackEntry? ActiveScreen
    {
        get
        {
            lock (_sync)
            {
                return _activeScreen;
            }
        }
    }

    /// <summary>Gets the current back stack snapshot in oldest-to-newest order.</summary>
    public IReadOnlyList<FairyGuiUiFormScreenBackStackEntry> BackStack
    {
        get
        {
            lock (_sync)
            {
                return SnapshotBackStack();
            }
        }
    }

    /// <summary>Resolves one screen route without changing navigation state.</summary>
    public FairyGuiUiFormScreenRouteResult Resolve(string routeId)
    {
        lock (_sync)
        {
            if (!TryResolveRoute(FairyGuiUiFormScreenRouteOperation.Resolve, routeId, out var route, out var failure))
            {
                return failure!;
            }

            return new FairyGuiUiFormScreenRouteResult(
                FairyGuiUiFormScreenRouteOperation.Resolve,
                FairyGuiUiFormScreenRouteStatus.Succeeded,
                route!.RouteId,
                targetRouteId: route.RouteId,
                route.UiKey,
                handle: null,
                FairyGuiUiFormScreenRouteFailureStage.None,
                FairyGuiUiFormScreenRouteFallbackDecision.None,
                "FairyGUI screen route resolved.",
                diagnostics: [],
                SnapshotBackStack());
        }
    }

    /// <summary>Validates that a screen route can be activated without changing route or stack state.</summary>
    public FairyGuiUiFormScreenRouteResult ValidateNavigation(string routeId)
    {
        lock (_sync)
        {
            if (!TryResolveRoute(FairyGuiUiFormScreenRouteOperation.Navigate, routeId, out var route, out var routeFailure))
            {
                return routeFailure!;
            }

            if (!TryPrepareDescriptor(FairyGuiUiFormScreenRouteOperation.Navigate, route!, out _, out var prepareFailure))
            {
                return prepareFailure!;
            }

            return new FairyGuiUiFormScreenRouteResult(
                FairyGuiUiFormScreenRouteOperation.Navigate,
                FairyGuiUiFormScreenRouteStatus.Succeeded,
                _activeScreen?.RouteId,
                route.RouteId,
                route.UiKey,
                handle: null,
                FairyGuiUiFormScreenRouteFailureStage.None,
                FairyGuiUiFormScreenRouteFallbackDecision.None,
                "FairyGUI screen route navigation prerequisites validated.",
                diagnostics: [],
                SnapshotBackStack());
        }
    }

    /// <summary>Navigates to a registered screen route through descriptor/resource validation and UIForm stack replace.</summary>
    public FairyGuiUiFormScreenRouteResult NavigateTo(string routeId)
    {
        return NavigateTo(routeId, openedHandle: null);
    }

    /// <summary>Commits a registered screen route after the concrete UI service has opened the target UIForm.</summary>
    public FairyGuiUiFormScreenRouteResult NavigateToOpened(string routeId, UiHandle openedHandle)
    {
        ArgumentNullException.ThrowIfNull(openedHandle);
        return NavigateTo(routeId, openedHandle);
    }

    /// <summary>Navigates to a registered screen route through descriptor/resource validation and UIForm stack replace.</summary>
    private FairyGuiUiFormScreenRouteResult NavigateTo(string routeId, UiHandle? openedHandle)
    {
        lock (_sync)
        {
            if (!TryResolveRoute(FairyGuiUiFormScreenRouteOperation.Navigate, routeId, out var route, out var routeFailure))
            {
                return routeFailure!;
            }

            if (_activeScreen is not null && string.Equals(_activeScreen.RouteId, route!.RouteId, StringComparison.Ordinal))
            {
                var diagnostic = CreateDiagnostic(
                    "gf.ui.fairygui.route.already_active",
                    "FairyGUI screen route is already active.",
                    "No repair is needed; avoid duplicate navigation requests when the target route is already active.",
                    FairyGuiUiFormScreenRouteFailureStage.None,
                    FairyGuiUiFormScreenRouteFallbackDecision.None,
                    route,
                    extraContext: new Dictionary<string, string> { ["active_route_id"] = _activeScreen.RouteId },
                    FrameworkDiagnosticSeverity.Info);
                return NoOp(
                    FairyGuiUiFormScreenRouteOperation.Navigate,
                    route,
                    "FairyGUI screen route is already active.",
                    diagnostic);
            }

            if (!TryPrepareDescriptor(FairyGuiUiFormScreenRouteOperation.Navigate, route, out var descriptor, out var prepareFailure))
            {
                return prepareFailure!;
            }

            var previous = _activeScreen;
            var stackResult = _stack.Replace(new FairyGuiUiFormStackOpenRequest(
                descriptor!,
                OwnerSystem,
                ownerScope: route.RouteId,
                allowDuplicate: false,
                requestedRole: FairyGuiUiFormLayerRole.Screen,
                openedHandle));
            if (!stackResult.Succeeded)
            {
                var diagnostic = CreateStackDiagnostic(route, stackResult);
                EmitDiagnostic(diagnostic);
                return Failed(
                    FairyGuiUiFormScreenRouteOperation.Navigate,
                    route,
                    FairyGuiUiFormScreenRouteFailureStage.Open,
                    route.Policy.PreservesCurrentRouteOnFailure
                        ? FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute
                        : route.Policy.FallbackOnFailure,
                    "FairyGUI screen route open was rejected by the UIForm stack.",
                    diagnostic,
                    stackResult);
            }

            var targetHandle = stackResult.AffectedHandles.Last(handle => string.Equals(handle.UiKey, route.UiKey, StringComparison.Ordinal));
            if (previous is not null && route.Policy.RecordsBackStack)
            {
                _backStack.Add(previous);
            }

            _activeScreen = new FairyGuiUiFormScreenBackStackEntry(route.RouteId, route.UiKey, targetHandle);
            return Succeeded(
                FairyGuiUiFormScreenRouteOperation.Navigate,
                previous?.RouteId,
                route,
                targetHandle,
                "FairyGUI screen route navigation completed.",
                stackResult);
        }
    }

    /// <summary>Navigates back to the previous screen route.</summary>
    public FairyGuiUiFormScreenRouteResult Back()
    {
        return Back(openedHandle: null);
    }

    /// <summary>Commits back navigation after the concrete UI service has opened the back target UIForm.</summary>
    public FairyGuiUiFormScreenRouteResult BackToOpened(UiHandle openedHandle)
    {
        ArgumentNullException.ThrowIfNull(openedHandle);
        return Back(openedHandle);
    }

    /// <summary>Navigates back to the previous screen route.</summary>
    private FairyGuiUiFormScreenRouteResult Back(UiHandle? openedHandle)
    {
        lock (_sync)
        {
            if (_backStack.Count == 0)
            {
                var diagnostic = CreateDiagnostic(
                    "gf.ui.fairygui.route.back_stack_empty",
                    "FairyGUI screen route back stack is empty.",
                    "No repair is needed if the current screen is the root route; otherwise verify every forward navigation records a previous screen.",
                    FairyGuiUiFormScreenRouteFailureStage.BackStack,
                    FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute,
                    route: null,
                    extraContext: ActiveContext(),
                    FrameworkDiagnosticSeverity.Info);
                return NoOp(
                    FairyGuiUiFormScreenRouteOperation.Back,
                    route: null,
                    "FairyGUI screen route back stack is empty.",
                    diagnostic);
            }

            if (_activeScreen is null || !_stack.IsOpen(_activeScreen.UiKey))
            {
                var diagnostic = CreateDiagnostic(
                    "gf.ui.fairygui.route.back_stack_mismatch",
                    "FairyGUI screen route back stack does not match the active UIForm stack.",
                    "Rebuild the screen route from a known root screen or fall back to the Godot-native route before continuing navigation.",
                    FairyGuiUiFormScreenRouteFailureStage.BackStack,
                    FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                    route: null,
                    extraContext: ActiveContext(),
                    FrameworkDiagnosticSeverity.Warning);
                EmitDiagnostic(diagnostic);
                return Failed(
                    FairyGuiUiFormScreenRouteOperation.Back,
                    route: null,
                    FairyGuiUiFormScreenRouteFailureStage.BackStack,
                    FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                    "FairyGUI screen route back stack is inconsistent.",
                    diagnostic,
                    stackResult: null);
            }

            var target = _backStack[^1];
            if (!_routeRegistry.TryGet(target.RouteId, out var route))
            {
                var diagnostic = CreateDiagnostic(
                    "gf.ui.fairygui.route.back_target_missing",
                    "FairyGUI screen route back target is not registered.",
                    "Register the route id before allowing it onto the back stack.",
                    FairyGuiUiFormScreenRouteFailureStage.BackStack,
                    FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                    route: null,
                    extraContext: new Dictionary<string, string>
                    {
                        ["target_route_id"] = target.RouteId,
                        ["target_ui_key"] = target.UiKey
                    },
                    FrameworkDiagnosticSeverity.Warning);
                EmitDiagnostic(diagnostic);
                return Failed(
                    FairyGuiUiFormScreenRouteOperation.Back,
                    route: null,
                    FairyGuiUiFormScreenRouteFailureStage.BackStack,
                    FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                    "FairyGUI screen route back target is missing.",
                    diagnostic,
                    stackResult: null);
            }

            if (!TryPrepareDescriptor(FairyGuiUiFormScreenRouteOperation.Back, route!, out var descriptor, out var prepareFailure))
            {
                return prepareFailure!;
            }

            var stackResult = _stack.Replace(new FairyGuiUiFormStackOpenRequest(
                descriptor!,
                OwnerSystem,
                ownerScope: route!.RouteId,
                allowDuplicate: false,
                requestedRole: FairyGuiUiFormLayerRole.Screen,
                openedHandle));
            if (!stackResult.Succeeded)
            {
                var diagnostic = CreateStackDiagnostic(route, stackResult);
                EmitDiagnostic(diagnostic);
                return Failed(
                    FairyGuiUiFormScreenRouteOperation.Back,
                    route,
                    FairyGuiUiFormScreenRouteFailureStage.Open,
                    FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute,
                    "FairyGUI screen route back target was rejected by the UIForm stack.",
                    diagnostic,
                    stackResult);
            }

            _backStack.RemoveAt(_backStack.Count - 1);
            var targetHandle = stackResult.AffectedHandles.Last(handle => string.Equals(handle.UiKey, route.UiKey, StringComparison.Ordinal));
            var previousRouteId = _activeScreen.RouteId;
            _activeScreen = new FairyGuiUiFormScreenBackStackEntry(route.RouteId, route.UiKey, targetHandle);
            return Succeeded(
                FairyGuiUiFormScreenRouteOperation.Back,
                previousRouteId,
                route,
                targetHandle,
                "FairyGUI screen route back navigation completed.",
                stackResult);
        }
    }

    private bool TryResolveRoute(
        FairyGuiUiFormScreenRouteOperation operation,
        string routeId,
        out FairyGuiUiFormScreenRouteDescriptor? route,
        out FairyGuiUiFormScreenRouteResult? failure)
    {
        route = null;
        failure = null;

        if (!ResourceKey.TryNormalize(routeId, out var normalizedRouteId))
        {
            var diagnostic = CreateDiagnostic(
                "gf.ui.fairygui.route.invalid_route_id",
                "FairyGUI screen route id is invalid.",
                "Use a registered lowercase stable route id.",
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                route: null,
                extraContext: new Dictionary<string, string> { ["route_id"] = routeId },
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            failure = Failed(
                operation,
                route: null,
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                "FairyGUI screen route id is invalid.",
                diagnostic,
                stackResult: null);
            return false;
        }

        if (!_routeRegistry.TryGet(normalizedRouteId, out route))
        {
            var diagnostic = CreateDiagnostic(
                "gf.ui.fairygui.route.unknown_route",
                "FairyGUI screen route id is not registered.",
                "Register the screen route id before routing UIForm navigation.",
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                route: null,
                extraContext: new Dictionary<string, string> { ["route_id"] = normalizedRouteId },
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            failure = Failed(
                operation,
                route: null,
                FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
                FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback,
                "FairyGUI screen route id is not registered.",
                diagnostic,
                stackResult: null);
            return false;
        }

        return true;
    }

    private bool TryPrepareDescriptor(
        FairyGuiUiFormScreenRouteOperation operation,
        FairyGuiUiFormScreenRouteDescriptor route,
        out FairyGuiUiFormDescriptor? descriptor,
        out FairyGuiUiFormScreenRouteResult? failure)
    {
        descriptor = null;
        failure = null;

        if (!_uiFormRegistry.TryGet(route.UiKey, out descriptor))
        {
            var diagnostic = CreateDiagnostic(
                "gf.ui.fairygui.route.uiform_missing",
                "FairyGUI screen route target UIForm is not registered.",
                "Register the UIForm descriptor before adding it to a screen route.",
                FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
                route.Policy.FallbackOnFailure,
                route,
                extraContext: null,
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            failure = Failed(
                operation,
                route,
                FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
                route.Policy.FallbackOnFailure,
                "FairyGUI screen route target UIForm is not registered.",
                diagnostic,
                stackResult: null);
            return false;
        }

        if (descriptor!.Layer != UiLayer.Screen)
        {
            var diagnostic = CreateDiagnostic(
                "gf.ui.fairygui.route.target_not_screen",
                "FairyGUI screen route target UIForm is not on the Screen layer.",
                "Only Screen-layer UIForms can be used as screen routes; use popup/modal stories for transient layers.",
                FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
                route.Policy.FallbackOnFailure,
                route,
                new Dictionary<string, string> { ["target_layer"] = descriptor.Layer.ToString() },
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            failure = Failed(
                operation,
                route,
                FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
                route.Policy.FallbackOnFailure,
                "FairyGUI screen route target UIForm is not on the Screen layer.",
                diagnostic,
                stackResult: null);
            return false;
        }

        var resolution = _resourceService.Resolve(descriptor.PackageResourceKey);
        if (!resolution.Succeeded)
        {
            var diagnostic = CreateDiagnostic(
                "gf.ui.fairygui.route.resource_unresolved",
                "FairyGUI screen route package resource key did not resolve.",
                "Add the target UIForm package key to GF-RESOURCE catalog before activating this route.",
                FairyGuiUiFormScreenRouteFailureStage.ResourceResolution,
                route.Policy.FallbackOnFailure,
                route,
                new Dictionary<string, string>
                {
                    ["package_resource_key"] = descriptor.PackageResourceKey,
                    ["resource_status"] = resolution.Status.ToString(),
                    ["resource_error_code"] = resolution.ErrorCode ?? "none"
                },
                FrameworkDiagnosticSeverity.Warning);
            EmitDiagnostic(diagnostic);
            failure = Failed(
                operation,
                route,
                FairyGuiUiFormScreenRouteFailureStage.ResourceResolution,
                route.Policy.FallbackOnFailure,
                "FairyGUI screen route package resource key did not resolve.",
                diagnostic,
                stackResult: null);
            return false;
        }

        return true;
    }

    private FairyGuiUiFormScreenRouteDiagnostic CreateStackDiagnostic(
        FairyGuiUiFormScreenRouteDescriptor route,
        FairyGuiUiFormStackOperationResult stackResult)
    {
        var firstStackDiagnostic = stackResult.Diagnostics.FirstOrDefault();
        return CreateDiagnostic(
            "gf.ui.fairygui.route.stack_open_failed",
            "FairyGUI screen route stack open failed.",
            "Inspect the UIForm stack diagnostic and route policy before retrying this navigation.",
            FairyGuiUiFormScreenRouteFailureStage.Open,
            route.Policy.PreservesCurrentRouteOnFailure
                ? FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute
                : route.Policy.FallbackOnFailure,
            route,
            new Dictionary<string, string>
            {
                ["stack_status"] = stackResult.Status.ToString(),
                ["stack_operation"] = stackResult.Operation.ToString(),
                ["stack_error_code"] = firstStackDiagnostic?.Code ?? "none"
            },
            firstStackDiagnostic?.Severity ?? FrameworkDiagnosticSeverity.Warning);
    }

    private FairyGuiUiFormScreenRouteResult Succeeded(
        FairyGuiUiFormScreenRouteOperation operation,
        string? sourceRouteId,
        FairyGuiUiFormScreenRouteDescriptor route,
        UiHandle handle,
        string message,
        FairyGuiUiFormStackOperationResult stackResult)
    {
        return new FairyGuiUiFormScreenRouteResult(
            operation,
            FairyGuiUiFormScreenRouteStatus.Succeeded,
            sourceRouteId,
            route.RouteId,
            route.UiKey,
            handle,
            FairyGuiUiFormScreenRouteFailureStage.None,
            FairyGuiUiFormScreenRouteFallbackDecision.None,
            message,
            diagnostics: [],
            SnapshotBackStack(),
            stackResult);
    }

    private FairyGuiUiFormScreenRouteResult NoOp(
        FairyGuiUiFormScreenRouteOperation operation,
        FairyGuiUiFormScreenRouteDescriptor? route,
        string message,
        FairyGuiUiFormScreenRouteDiagnostic diagnostic)
    {
        return new FairyGuiUiFormScreenRouteResult(
            operation,
            FairyGuiUiFormScreenRouteStatus.NoOp,
            route?.RouteId,
            route?.RouteId,
            route?.UiKey,
            handle: null,
            diagnostic.Stage,
            diagnostic.FallbackDecision,
            message,
            [diagnostic],
            SnapshotBackStack());
    }

    private FairyGuiUiFormScreenRouteResult Failed(
        FairyGuiUiFormScreenRouteOperation operation,
        FairyGuiUiFormScreenRouteDescriptor? route,
        FairyGuiUiFormScreenRouteFailureStage stage,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackDecision,
        string message,
        FairyGuiUiFormScreenRouteDiagnostic diagnostic,
        FairyGuiUiFormStackOperationResult? stackResult)
    {
        return new FairyGuiUiFormScreenRouteResult(
            operation,
            FairyGuiUiFormScreenRouteStatus.Failed,
            _activeScreen?.RouteId,
            route?.RouteId,
            route?.UiKey,
            handle: null,
            stage,
            fallbackDecision,
            message,
            [diagnostic],
            SnapshotBackStack(),
            stackResult);
    }

    private FairyGuiUiFormScreenRouteDiagnostic CreateDiagnostic(
        string code,
        string message,
        string action,
        FairyGuiUiFormScreenRouteFailureStage stage,
        FairyGuiUiFormScreenRouteFallbackDecision fallbackDecision,
        FairyGuiUiFormScreenRouteDescriptor? route,
        IReadOnlyDictionary<string, string>? extraContext,
        FrameworkDiagnosticSeverity severity)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["route_id"] = route?.RouteId ?? _activeScreen?.RouteId ?? "none",
            ["target_ui_key"] = route?.UiKey ?? "none",
            ["active_route_id"] = _activeScreen?.RouteId ?? "none",
            ["active_ui_key"] = _activeScreen?.UiKey ?? "none",
            ["back_stack_count"] = _backStack.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["fallback_decision"] = fallbackDecision.ToString(),
            ["stage"] = stage.ToString()
        };

        if (extraContext is not null)
        {
            foreach (var pair in extraContext)
            {
                context[pair.Key] = pair.Value;
            }
        }

        return FairyGuiUiFormScreenRouteRegistry.CreateDiagnostic(
            code,
            message,
            action,
            stage,
            fallbackDecision,
            context,
            severity);
    }

    private IReadOnlyDictionary<string, string> ActiveContext()
    {
        return new Dictionary<string, string>
        {
            ["active_route_id"] = _activeScreen?.RouteId ?? "none",
            ["active_ui_key"] = _activeScreen?.UiKey ?? "none"
        };
    }

    private IReadOnlyList<FairyGuiUiFormScreenBackStackEntry> SnapshotBackStack()
    {
        return Array.AsReadOnly(_backStack.ToArray());
    }

    private void EmitDiagnostic(FairyGuiUiFormScreenRouteDiagnostic diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            "FairyGUI screen route issue",
            diagnostic.Message,
            diagnostic.BlocksCoreBoot,
            diagnostic.Context,
            [diagnostic.SuggestedAction],
            diagnostic.RelatedAdrIds,
            diagnostic.RelatedTraceabilityIds,
            diagnostic.Audience);
    }
}
