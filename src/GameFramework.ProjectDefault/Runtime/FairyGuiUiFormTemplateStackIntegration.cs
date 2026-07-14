using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Result status for the Project Default Loading/Home/Guide UIForm stack integration.
/// </summary>
public enum FairyGuiUiFormTemplateStackIntegrationStatus
{
    /// <summary>The Loading/Home/Guide flow completed.</summary>
    Completed,

    /// <summary>Loading failed to open, bind, or enter the Loading layer stack.</summary>
    LoadingFailed,

    /// <summary>Home failed to become the active screen route or bind its generated controls.</summary>
    HomeFailed,

    /// <summary>Guide failed to become the active screen route or bind its generated controls.</summary>
    GuideFailed,

    /// <summary>Guide back navigation failed to restore Home through the route/back service.</summary>
    BackFailed
}

/// <summary>
/// Plain result for the Project Default Loading/Home/Guide UIForm stack integration.
/// </summary>
public sealed record FairyGuiUiFormTemplateStackIntegrationResult
{
    /// <summary>Creates an integration result.</summary>
    public FairyGuiUiFormTemplateStackIntegrationResult(
        FairyGuiUiFormTemplateStackIntegrationStatus status,
        string message,
        IReadOnlyList<string> visualPath,
        string fallbackDecision,
        string? firstFailureStage = null,
        string? firstFailureCode = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported template stack integration status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(visualPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackDecision);
        if (status != FairyGuiUiFormTemplateStackIntegrationStatus.Completed &&
            (string.IsNullOrWhiteSpace(firstFailureStage) || string.IsNullOrWhiteSpace(firstFailureCode)))
        {
            throw new ArgumentException("Failed template stack integration results require a first failure stage and code.");
        }

        Status = status;
        Message = message.Trim();
        VisualPath = Array.AsReadOnly(visualPath.ToArray());
        FallbackDecision = fallbackDecision.Trim();
        FirstFailureStage = string.IsNullOrWhiteSpace(firstFailureStage) ? null : firstFailureStage.Trim();
        FirstFailureCode = string.IsNullOrWhiteSpace(firstFailureCode) ? null : firstFailureCode.Trim();
    }

    /// <summary>Gets whether the flow completed.</summary>
    public bool Succeeded => Status == FairyGuiUiFormTemplateStackIntegrationStatus.Completed;

    /// <summary>Gets the integration status.</summary>
    public FairyGuiUiFormTemplateStackIntegrationStatus Status { get; }

    /// <summary>Gets the readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the observed automated visual path.</summary>
    public IReadOnlyList<string> VisualPath { get; }

    /// <summary>Gets the explicit fallback or degraded decision.</summary>
    public string FallbackDecision { get; }

    /// <summary>Gets the first failing stage, when any.</summary>
    public string? FirstFailureStage { get; }

    /// <summary>Gets the first failing diagnostic code, when any.</summary>
    public string? FirstFailureCode { get; }

    /// <summary>Creates a completed result.</summary>
    public static FairyGuiUiFormTemplateStackIntegrationResult Completed(IReadOnlyList<string> visualPath)
    {
        return new FairyGuiUiFormTemplateStackIntegrationResult(
            FairyGuiUiFormTemplateStackIntegrationStatus.Completed,
            "FairyGUI template UIForm stack integration completed.",
            visualPath,
            "NONE");
    }

    /// <summary>Creates a failed result.</summary>
    public static FairyGuiUiFormTemplateStackIntegrationResult Failed(
        FairyGuiUiFormTemplateStackIntegrationStatus status,
        string stage,
        string errorCode,
        string message,
        IReadOnlyList<string> visualPath)
    {
        return new FairyGuiUiFormTemplateStackIntegrationResult(
            status,
            message,
            visualPath,
            "DEGRADED_KEEP_MAIN_SCENE_AND_KEEP_GODOT_NATIVE_FALLBACK_AVAILABLE",
            stage,
            errorCode);
    }
}

/// <summary>
/// Project Default integration that routes the migrated Loading/Home/Guide FairyGUI UIForms through stack and screen routing.
/// </summary>
public sealed class FairyGuiUiFormTemplateStackIntegration
{
    /// <summary>Stable route id for the Home screen.</summary>
    public const string HomeRouteId = "home";

    /// <summary>Stable route id for the Guide screen.</summary>
    public const string GuideRouteId = "guide";

    private const string OwnerSystem = "projectdefault.fairygui.template_stack_integration";

    private readonly IUiService _uiService;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly FairyGuiUiFormScreenRouter _router;
    private readonly FairyGuiUiFormDescriptor _loadingDescriptor;
    private readonly FairyGuiTemplateUiFormFlow _templateFlow;
    private readonly Action<string> _probeSink;

    /// <summary>Creates a template stack integration.</summary>
    public FairyGuiUiFormTemplateStackIntegration(
        IUiService uiService,
        IFairyGuiTemplateUiFormBindingHost bindingHost,
        FairyGuiUiFormScreenRouter router,
        FairyGuiUiFormDescriptor loadingDescriptor,
        IFrameworkDiagnostics? diagnostics = null,
        Action<string>? navigationProbeSink = null,
        IReadOnlyList<FairyGuiTemplateGuideSection>? guideSections = null,
        DefaultTemplateLocalizationCatalog? localizationCatalog = null,
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? guideBackNavigationOverride = null,
        IEventBus? eventBus = null,
        IDefaultUiThreadDispatcher? uiThreadDispatcher = null)
    {
        _uiService = uiService ?? throw new ArgumentNullException(nameof(uiService));
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _probeSink = navigationProbeSink ?? Console.WriteLine;
        ArgumentNullException.ThrowIfNull(bindingHost);
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _loadingDescriptor = loadingDescriptor ?? throw new ArgumentNullException(nameof(loadingDescriptor));
        _templateFlow = new FairyGuiTemplateUiFormFlow(
            uiService,
            bindingHost,
            diagnostics,
            guideSections,
            localizationCatalog,
            NavigateHomeToGuideAsync,
            guideBackNavigationOverride ?? NavigateGuideToHomeAsync,
            eventBus,
            uiThreadDispatcher);
    }

    /// <summary>Gets the screen router used by the integration.</summary>
    public FairyGuiUiFormScreenRouter Router => _router;

    /// <summary>Gets the UIForm stack owned by the router.</summary>
    public FairyGuiUiFormStack Stack => _router.Stack;

    /// <summary>Creates the default Home/Guide route registry.</summary>
    public static FairyGuiUiFormScreenRouteRegistry CreateDefaultRouteRegistry()
    {
        return FairyGuiUiFormScreenRouteRegistry.Create(
        [
            new FairyGuiUiFormScreenRouteDescriptor(
                HomeRouteId,
                FrameworkHomeBinding.UiKey,
                new FairyGuiUiFormScreenRoutePolicy(recordsBackStack: false),
                "Framework Home"),
            new FairyGuiUiFormScreenRouteDescriptor(
                GuideRouteId,
                FrameworkGuideBinding.UiKey,
                new FairyGuiUiFormScreenRoutePolicy(recordsBackStack: true),
                "Framework Guide")
        ]);
    }

    /// <summary>Creates the default integration from Core UI/resource services and the Project Default FairyGUI binding host.</summary>
    public static FairyGuiUiFormTemplateStackIntegration CreateDefault(
        IUiService uiService,
        IFairyGuiTemplateUiFormBindingHost bindingHost,
        IResourceService resourceService,
        IFrameworkDiagnostics? diagnostics = null,
        Func<Guid>? stackInstanceIdFactory = null,
        Action<string>? navigationProbeSink = null,
        IReadOnlyList<FairyGuiTemplateGuideSection>? guideSections = null,
        DefaultTemplateLocalizationCatalog? localizationCatalog = null,
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? guideBackNavigationOverride = null,
        IEventBus? eventBus = null,
        IDefaultUiThreadDispatcher? uiThreadDispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(resourceService);
        var registry = FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors());
        if (!registry.TryGet(FrameworkLoadingBinding.UiKey, out var loadingDescriptor))
        {
            throw new InvalidOperationException("Default FairyGUI Loading UIForm descriptor is not registered.");
        }

        var router = new FairyGuiUiFormScreenRouter(
            CreateDefaultRouteRegistry(),
            registry,
            resourceService,
            new FairyGuiUiFormStack(instanceIdFactory: stackInstanceIdFactory),
            diagnostics);
        return new FairyGuiUiFormTemplateStackIntegration(
            uiService,
            bindingHost,
            router,
            loadingDescriptor!,
            diagnostics,
            navigationProbeSink,
            guideSections,
            localizationCatalog,
            guideBackNavigationOverride,
            eventBus,
            uiThreadDispatcher);
    }

    /// <summary>
    /// Runs Loading -> Home and optionally Home -> Guide -> Home through stack and route services.
    /// The Loading stage can be reused from an already-completed outer startup chain.
    /// </summary>
    public async Task<FairyGuiUiFormTemplateStackIntegrationResult> RunAsync(
        bool runAutomatedNavigation,
        CancellationToken cancellationToken,
        bool loadingAlreadyCompleted = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var visualPath = new List<string>();

        if (!loadingAlreadyCompleted)
        {
            var loading = await OpenLoadingAsync(
                new FairyGuiTemplateLoadingStatus(0, "Default Flow UIForm Loading"),
                cancellationToken);
            if (!loading.Succeeded)
            {
                return Failure(
                    FairyGuiUiFormTemplateStackIntegrationStatus.LoadingFailed,
                    "Loading",
                    loading.ErrorCode,
                    loading.Message,
                    visualPath);
            }

            var loadingComplete = await OpenLoadingAsync(
                new FairyGuiTemplateLoadingStatus(100, "Default Flow UIForm Ready"),
                cancellationToken);
            if (!loadingComplete.Succeeded)
            {
                return Failure(
                    FairyGuiUiFormTemplateStackIntegrationStatus.LoadingFailed,
                    "Loading",
                    loadingComplete.ErrorCode,
                    loadingComplete.Message,
                    visualPath);
            }
        }

        visualPath.Add("Loading");

        var home = await OpenHomeAsync(cancellationToken);
        if (!home.Succeeded)
        {
            return Failure(
                FairyGuiUiFormTemplateStackIntegrationStatus.HomeFailed,
                "Home",
                home.ErrorCode,
                home.Message,
                visualPath);
        }

        visualPath.Add("Home");
        if (runAutomatedNavigation)
        {
            var guide = await NavigateHomeToGuideAsync(cancellationToken);
            if (!guide.Succeeded)
            {
                return Failure(
                    FairyGuiUiFormTemplateStackIntegrationStatus.GuideFailed,
                    "Guide",
                    guide.ErrorCode,
                    guide.Message,
                    visualPath);
            }

            visualPath.Add("Guide");
            var back = await NavigateGuideToHomeAsync(cancellationToken);
            if (!back.Succeeded)
            {
                return Failure(
                    FairyGuiUiFormTemplateStackIntegrationStatus.BackFailed,
                    "Guide back to Home",
                    back.ErrorCode,
                    back.Message,
                    visualPath);
            }

            visualPath.Add("Home");
        }

        return FairyGuiUiFormTemplateStackIntegrationResult.Completed(visualPath);
    }

    /// <summary>Opens Loading through the Loading stack role and binds generated progress members.</summary>
    public async Task<FairyGuiTemplateUiFormBindingResult> OpenLoadingAsync(
        FairyGuiTemplateLoadingStatus status,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(status);
        var binding = await _templateFlow.OpenLoadingAsync(status, cancellationToken);
        if (!binding.Succeeded || binding.Handle is null)
        {
            return binding.Handle is null && binding.Succeeded
                ? FairyGuiTemplateUiFormBindingResult.Failed(
                    "gf.ui.fairygui.template_stack.opened_handle_missing",
                    "FairyGUI Loading opened without a trackable UI handle.")
                : binding;
        }

        var stackResult = _router.Stack.Replace(new FairyGuiUiFormStackOpenRequest(
            _loadingDescriptor,
            OwnerSystem,
            ownerScope: "loading",
            allowDuplicate: false,
            requestedRole: FairyGuiUiFormLayerRole.Loading,
            openedHandle: binding.Handle));
        if (!stackResult.Succeeded)
        {
            await CloseOpenedHandleBestEffortAsync(
                binding.Handle,
                "template-stack-loading-rollback",
                cancellationToken);
            return StackRejectedAsBindingFailure(
                stackResult,
                "gf.ui.fairygui.template_stack.loading_stack_rejected",
                "FairyGUI Loading stack replace was rejected.");
        }

        return binding;
    }

    /// <summary>Routes Home as the active screen, closes Loading, and binds the generated Home learn button.</summary>
    public async Task<FairyGuiTemplateUiFormBindingResult> OpenHomeAsync(CancellationToken cancellationToken)
    {
        var routeReady = _router.ValidateNavigation(HomeRouteId);
        if (!routeReady.Succeeded)
        {
            return RouteRejectedAsBindingFailure(routeReady);
        }

        var home = await _templateFlow.OpenHomeAsync(cancellationToken);
        if (!home.Succeeded || home.Handle is null)
        {
            if (home.Handle is not null)
            {
                await CloseOpenedHandleBestEffortAsync(
                    home.Handle,
                    "template-stack-home-binding-rollback",
                    cancellationToken);
            }

            return home.Handle is null && home.Succeeded
                ? FairyGuiTemplateUiFormBindingResult.Failed(
                    "gf.ui.fairygui.template_stack.opened_handle_missing",
                    "FairyGUI Home opened without a trackable UI handle.")
                : home;
        }

        var loadingClose = await _uiService
            .CloseByKeyAsync(
                FrameworkLoadingBinding.UiKey,
                new UiCloseOptions(immediate: true, reason: "template-stack-loading-complete"),
                cancellationToken)
            ;
        if (IsBlockingCloseFailure(loadingClose))
        {
            await CloseOpenedHandleBestEffortAsync(
                home.Handle,
                "template-stack-home-loading-close-rollback",
                cancellationToken);
            return FairyGuiTemplateUiFormBindingResult.OpenFailed(
                loadingClose.ErrorCode ?? "gf.ui.fairygui.template_stack.loading_close_failed",
                loadingClose.Message);
        }

        var route = _router.NavigateToOpened(HomeRouteId, home.Handle);
        if (route.Status == FairyGuiUiFormScreenRouteStatus.Failed)
        {
            await CloseOpenedHandleBestEffortAsync(
                home.Handle,
                "template-stack-home-route-rollback",
                cancellationToken);
            return RouteRejectedAsBindingFailure(route);
        }

        return home;
    }

    /// <summary>Routes Home -> Guide through the screen router, then performs the UI lifecycle and generated binding work.</summary>
    public async Task<FairyGuiTemplateUiFormNavigationResult> NavigateHomeToGuideAsync(CancellationToken cancellationToken)
    {
        var routeReady = _router.ValidateNavigation(GuideRouteId);
        if (!routeReady.Succeeded)
        {
            return RouteRejectedAsNavigationFailure(
                routeReady,
                FrameworkHomeBinding.UiKey,
                FrameworkGuideBinding.UiKey);
        }

        var guide = await _templateFlow.OpenGuideWithoutClosingHomeAsync(cancellationToken);
        if (!guide.Succeeded || guide.OpenResult?.Handle is null)
        {
            return guide.OpenResult?.Handle is null && guide.Succeeded
                ? MissingNavigationHandleFailure(
                    FrameworkHomeBinding.UiKey,
                    FrameworkGuideBinding.UiKey)
                : guide;
        }

        var homeClose = await _uiService
            .CloseByKeyAsync(
                FrameworkHomeBinding.UiKey,
                new UiCloseOptions(immediate: true, reason: "home-to-guide"),
                cancellationToken)
            ;
        if (IsBlockingCloseFailure(homeClose))
        {
            await CloseOpenedHandleBestEffortAsync(
                guide.OpenResult.Handle,
                "template-stack-guide-home-close-rollback",
                cancellationToken);
            return new FairyGuiTemplateUiFormNavigationResult(
                FairyGuiTemplateUiFormNavigationStatus.CloseFailed,
                FrameworkHomeBinding.UiKey,
                FrameworkGuideBinding.UiKey,
                homeClose.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_close_failed",
                homeClose.Message,
                guide.OpenResult,
                homeClose);
        }

        var route = _router.NavigateToOpened(GuideRouteId, guide.OpenResult.Handle);
        if (!route.Succeeded)
        {
            await CloseOpenedHandleBestEffortAsync(
                guide.OpenResult.Handle,
                "template-stack-guide-route-rollback",
                cancellationToken);
            await _templateFlow.OpenHomeAsync(cancellationToken);
            return RouteRejectedAsNavigationFailure(
                route,
                FrameworkHomeBinding.UiKey,
                FrameworkGuideBinding.UiKey);
        }

        EmitNavigationCompleted(
            "gf.ui.fairygui.template_stack.home_to_guide_completed",
            "FairyGUI Home routed to Guide through UIForm stack",
            "Project Default routed the Home learn button to Guide through the UIForm stack and screen router.",
            HomeRouteId,
            GuideRouteId);
        return guide;
    }

    /// <summary>Routes Guide back to Home through the screen router, then performs the UI lifecycle and generated binding work.</summary>
    public async Task<FairyGuiTemplateUiFormNavigationResult> NavigateGuideToHomeAsync(CancellationToken cancellationToken)
    {
        var home = await _templateFlow.OpenHomeAsync(cancellationToken);
        if (!home.Succeeded || home.Handle is null)
        {
            if (home.Handle is not null)
            {
                await CloseOpenedHandleBestEffortAsync(
                    home.Handle,
                    "template-stack-back-home-binding-rollback",
                    cancellationToken);
            }

            return home.Handle is null && home.Succeeded
                ? MissingNavigationHandleFailure(
                    FrameworkGuideBinding.UiKey,
                    FrameworkHomeBinding.UiKey)
                : new FairyGuiTemplateUiFormNavigationResult(
                    FairyGuiTemplateUiFormNavigationStatus.BindingFailed,
                    FrameworkGuideBinding.UiKey,
                    FrameworkHomeBinding.UiKey,
                    home.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_binding_failed",
                    home.Message,
                    home.OpenResult,
                    closeResult: null,
                    bindingResults: [home]);
        }

        var guideClose = await _uiService
            .CloseByKeyAsync(
                FrameworkGuideBinding.UiKey,
                new UiCloseOptions(immediate: true, reason: "guide-to-home"),
                cancellationToken)
            ;
        if (IsBlockingCloseFailure(guideClose))
        {
            await CloseOpenedHandleBestEffortAsync(
                home.Handle,
                "template-stack-back-guide-close-rollback",
                cancellationToken);
            return new FairyGuiTemplateUiFormNavigationResult(
                FairyGuiTemplateUiFormNavigationStatus.CloseFailed,
                FrameworkGuideBinding.UiKey,
                FrameworkHomeBinding.UiKey,
                guideClose.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_close_failed",
                guideClose.Message,
                home.OpenResult,
                guideClose,
                [home]);
        }

        var route = _router.BackToOpened(home.Handle);
        if (!route.Succeeded)
        {
            await CloseOpenedHandleBestEffortAsync(
                home.Handle,
                "template-stack-back-route-rollback",
                cancellationToken);
            return RouteRejectedAsNavigationFailure(
                route,
                FrameworkGuideBinding.UiKey,
                FrameworkHomeBinding.UiKey);
        }

        EmitNavigationCompleted(
            "gf.ui.fairygui.template_stack.guide_to_home_completed",
            "FairyGUI Guide routed back to Home through UIForm stack",
            "Project Default routed the Guide back button to Home through the UIForm stack and screen router.",
            GuideRouteId,
            HomeRouteId);
        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.Completed,
            FrameworkGuideBinding.UiKey,
            FrameworkHomeBinding.UiKey,
            errorCode: null,
            "FairyGUI Guide back navigation opened Home.",
            home.OpenResult,
            guideClose,
            [home]);
    }

    private static FairyGuiUiFormTemplateStackIntegrationResult Failure(
        FairyGuiUiFormTemplateStackIntegrationStatus status,
        string stage,
        string? errorCode,
        string message,
        IReadOnlyList<string> visualPath)
    {
        return FairyGuiUiFormTemplateStackIntegrationResult.Failed(
            status,
            stage,
            errorCode ?? "gf.ui.fairygui.template_stack.unknown_failure",
            message,
            visualPath);
    }

    private static FairyGuiTemplateUiFormBindingResult StackRejectedAsBindingFailure(
        FairyGuiUiFormStackOperationResult stackResult,
        string fallbackCode,
        string fallbackMessage)
    {
        var diagnostic = stackResult.Diagnostics.FirstOrDefault();
        return FairyGuiTemplateUiFormBindingResult.Failed(
            diagnostic?.Code ?? fallbackCode,
            diagnostic?.Message ?? fallbackMessage);
    }

    private static FairyGuiTemplateUiFormBindingResult RouteRejectedAsBindingFailure(
        FairyGuiUiFormScreenRouteResult route)
    {
        var diagnostic = route.Diagnostics.FirstOrDefault();
        return FairyGuiTemplateUiFormBindingResult.OpenFailed(
            diagnostic?.Code ?? "gf.ui.fairygui.template_stack.route_failed",
            route.Message);
    }

    private static FairyGuiTemplateUiFormNavigationResult RouteRejectedAsNavigationFailure(
        FairyGuiUiFormScreenRouteResult route,
        string sourceUiKey,
        string targetUiKey)
    {
        var diagnostic = route.Diagnostics.FirstOrDefault();
        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.OpenFailed,
            sourceUiKey,
            targetUiKey,
            diagnostic?.Code ?? "gf.ui.fairygui.template_stack.route_failed",
            route.Message);
    }

    private async Task CloseOpenedHandleBestEffortAsync(
        UiHandle handle,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await _uiService
            .CloseAsync(handle, new UiCloseOptions(immediate: true, reason), cancellationToken)
            ;
        _ = result;
    }

    private static FairyGuiTemplateUiFormNavigationResult MissingNavigationHandleFailure(
        string sourceUiKey,
        string targetUiKey)
    {
        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.OpenFailed,
            sourceUiKey,
            targetUiKey,
            "gf.ui.fairygui.template_stack.opened_handle_missing",
            "FairyGUI navigation target opened without a trackable UI handle.");
    }

    private static bool IsBlockingCloseFailure(UiCloseResult result)
    {
        return !result.Succeeded && result.Status != UiCloseStatus.NotOpen;
    }

    private void EmitNavigationCompleted(
        string code,
        string title,
        string message,
        string sourceRouteId,
        string targetRouteId)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Info,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["route"] = "fairygui-uiform",
                ["source_route_id"] = sourceRouteId,
                ["target_route_id"] = targetRouteId,
                ["active_route_id"] = _router.ActiveScreen?.RouteId ?? "none",
                ["back_stack_count"] = _router.BackStack.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["stack_top_ui_key"] = Stack.Top?.UiKey ?? "none"
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Verify FairyGUI UIForm navigation",
                    "Use GameFrameworkRoot.CaptureRuntimeProbeLine() or Godot Output diagnostics to confirm Home -> Guide -> Home route diagnostics after manual clicks.",
                    command: null,
                    documentPath: "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-navigation.md")
            ],
            relatedAdrIds: ["ADR-0007", "ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-game-concept-005", "TR-systems-index-013", "TR-systems-index-021"]);

        _probeSink(
            "GF_UIFORM_NAV:" +
            $"code={code};" +
            $"source={sourceRouteId};" +
            $"target={targetRouteId};" +
            $"active_route={_router.ActiveScreen?.RouteId ?? "none"};" +
            $"back_stack_count={_router.BackStack.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)};" +
            $"stack_top_ui_key={Stack.Top?.UiKey ?? "none"}");
    }
}
