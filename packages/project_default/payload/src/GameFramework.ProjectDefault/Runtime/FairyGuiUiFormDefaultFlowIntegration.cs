using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default resource catalog entries needed by the FairyGUI UIForm route.
/// </summary>
public static class FairyGuiUiFormResourceCatalog
{
    /// <summary>Creates a fallback-safe catalog that combines Project Default resources with FairyGUI package bytes.</summary>
    public static ResourceCatalog CreateDefaultCatalog(bool includeDefaultLoadingAlias = false)
    {
        var defaultEntries = ProjectDefaultRuntimeCatalog.CreateResourceCatalog().Entries
            .Where(entry => !includeDefaultLoadingAlias ||
                !string.Equals(entry.ResourceKey, DefaultStartupSettingsKeys.DefaultLoadingUiKey, StringComparison.Ordinal));
        return new ResourceCatalog(defaultEntries.Concat(CreatePackageEntries(includeDefaultLoadingAlias)));
    }

    /// <summary>Creates the explicit UIForm route catalog that aliases the generated default Loading key to FairyGUI package bytes.</summary>
    public static ResourceCatalog CreateUiFormRouteCatalog()
    {
        return CreateDefaultCatalog(includeDefaultLoadingAlias: true);
    }

    /// <summary>Creates Project Default FairyGUI package-byte catalog entries.</summary>
    public static IReadOnlyList<ResourceCatalogEntry> CreatePackageEntries(bool includeDefaultLoadingAlias = false)
    {
        var entries = new List<ResourceCatalogEntry>
        {
            CreatePackageEntry(
                FrameworkLoadingBinding.UiKey,
                FrameworkLoadingBinding.PackageName,
                "fairygui-loading-package",
                "FairyGUI Loading Package"),
            CreatePackageEntry(
                FrameworkHomeBinding.UiKey,
                FrameworkHomeBinding.PackageName,
                "fairygui-home-package",
                "FairyGUI Home Package"),
            CreatePackageEntry(
                FrameworkGuideBinding.UiKey,
                FrameworkGuideBinding.PackageName,
                "fairygui-guide-package",
                "FairyGUI Guide Package")
        };

        if (includeDefaultLoadingAlias)
        {
            entries.Add(CreatePackageEntry(
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                FrameworkLoadingBinding.PackageName,
                "fairygui-default-loading-alias",
                "FairyGUI Loading Package Alias"));
        }

        return Array.AsReadOnly(entries.ToArray());
    }

    /// <summary>Creates fallback-safe UIForm descriptors for the generated FairyGUI package keys.</summary>
    public static IReadOnlyList<FairyGuiUiFormDescriptor> CreateDefaultDescriptors(bool includeDefaultLoadingAlias = false)
    {
        var descriptors = FairyGuiTemplateUiFormFlow.CreateDefaultDescriptors().ToList();
        if (includeDefaultLoadingAlias)
        {
            descriptors.Add(new FairyGuiUiFormDescriptor(
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                UiLayer.Loading,
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                FrameworkLoadingBinding.PackageName,
                FrameworkLoadingBinding.ComponentName,
                nameof(FrameworkLoadingBinding)));
        }

        return Array.AsReadOnly(descriptors.ToArray());
    }

    /// <summary>Creates explicit UIForm route descriptors, including the generated default Loading UI key alias.</summary>
    public static IReadOnlyList<FairyGuiUiFormDescriptor> CreateUiFormRouteDescriptors()
    {
        return CreateDefaultDescriptors(includeDefaultLoadingAlias: true);
    }

    /// <summary>Returns the local Godot resource path for a migrated FairyGUI package.</summary>
    public static string PackageBytesPath(string packageName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        var normalized = packageName.Trim();
        return "res:/" + "/addons/game_framework_project_default/fairygui/" + normalized + "/" + normalized + "_fui.bytes";
    }

    private static ResourceCatalogEntry CreatePackageEntry(
        string uiKey,
        string packageName,
        string diagnosticName,
        string displayName)
    {
        return new ResourceCatalogEntry(
            uiKey,
            ResourceCatalogCategory.Ui,
            PackageBytesPath(packageName),
            ResourceCatalogEntry.BytesExpectedType,
            ResourceLoadMode.DeferredSynchronous,
            ResourceCachePolicy.Session,
            ResourceCatalogSource.EditorAuthored,
            diagnosticName,
            displayName);
    }
}

/// <summary>
/// Runtime route modes for Project Default UI during startup.
/// </summary>
public enum DefaultFlowUiFormRouteMode
{
    /// <summary>Do not run the FairyGUI UIForm route.</summary>
    Disabled,

    /// <summary>Run FairyGUI UIForm only when generated startup config selects the FairyGUI adapter profile.</summary>
    FromStartupConfig,

    /// <summary>Run FairyGUI UIForm regardless of the generated adapter profile.</summary>
    FairyGuiUiForm
}

/// <summary>
/// Result status for the FairyGUI UIForm Default Flow route.
/// </summary>
public enum DefaultFlowUiFormRouteStatus
{
    /// <summary>The route was disabled and the Godot-native fallback path remains selected.</summary>
    Disabled,

    /// <summary>The route completed the requested Loading/Home/Guide/Home flow.</summary>
    Completed,

    /// <summary>The route did not run because a prerequisite was absent and fallback remains available.</summary>
    Fallback,

    /// <summary>The route started but degraded at a concrete failure point.</summary>
    Degraded
}

/// <summary>
/// Options for selecting and exercising the FairyGUI UIForm route.
/// </summary>
public sealed record DefaultFlowUiFormRouteOptions
{
    /// <summary>Generated startup adapter profile that selects FairyGUI UIForm.</summary>
    public const string FairyGuiAdapterProfile = "adapter.fairygui_uiform";

    /// <summary>Creates route options.</summary>
    public DefaultFlowUiFormRouteOptions(
        DefaultFlowUiFormRouteMode mode = DefaultFlowUiFormRouteMode.Disabled,
        bool runAutomatedNavigation = false)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported UIForm route mode.");
        }

        Mode = mode;
        RunAutomatedNavigation = runAutomatedNavigation;
    }

    /// <summary>Gets the selection mode.</summary>
    public DefaultFlowUiFormRouteMode Mode { get; }

    /// <summary>Gets whether the route should invoke Home -> Guide -> Home navigation automatically.</summary>
    public bool RunAutomatedNavigation { get; }

    /// <summary>Returns whether the route should run for the generated startup settings.</summary>
    public bool ShouldRun(DefaultStartupSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Mode == DefaultFlowUiFormRouteMode.FairyGuiUiForm ||
            (Mode == DefaultFlowUiFormRouteMode.FromStartupConfig &&
                string.Equals(settings.AdapterProfile, FairyGuiAdapterProfile, StringComparison.Ordinal));
    }
}

/// <summary>
/// Plain result for Default Flow FairyGUI UIForm route execution.
/// </summary>
public sealed record DefaultFlowUiFormRouteResult
{
    /// <summary>Creates a route result.</summary>
    public DefaultFlowUiFormRouteResult(
        DefaultFlowUiFormRouteStatus status,
        string routeId,
        string message,
        IReadOnlyList<string> visualPath,
        string fallbackDecision,
        string? firstFailureCode = null,
        string? firstFailureStage = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported UIForm route status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(routeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(visualPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackDecision);
        if (status is DefaultFlowUiFormRouteStatus.Fallback or DefaultFlowUiFormRouteStatus.Degraded &&
            string.IsNullOrWhiteSpace(firstFailureCode))
        {
            throw new ArgumentException("Fallback or degraded UIForm route results require a first failure code.", nameof(firstFailureCode));
        }

        Status = status;
        RouteId = routeId.Trim();
        Message = message.Trim();
        VisualPath = Array.AsReadOnly(visualPath.ToArray());
        FallbackDecision = fallbackDecision.Trim();
        FirstFailureCode = string.IsNullOrWhiteSpace(firstFailureCode) ? null : firstFailureCode.Trim();
        FirstFailureStage = string.IsNullOrWhiteSpace(firstFailureStage) ? null : firstFailureStage.Trim();
    }

    /// <summary>Gets whether the route completed.</summary>
    public bool Succeeded => Status == DefaultFlowUiFormRouteStatus.Completed;

    /// <summary>Gets the route status.</summary>
    public DefaultFlowUiFormRouteStatus Status { get; }

    /// <summary>Gets the stable route id.</summary>
    public string RouteId { get; }

    /// <summary>Gets the readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the observed or automated visual path stages.</summary>
    public IReadOnlyList<string> VisualPath { get; }

    /// <summary>Gets the explicit fallback/degraded decision.</summary>
    public string FallbackDecision { get; }

    /// <summary>Gets the first failure diagnostic code, when any.</summary>
    public string? FirstFailureCode { get; }

    /// <summary>Gets the first failure stage, when any.</summary>
    public string? FirstFailureStage { get; }
}

/// <summary>
/// Project Default controller that can run the FairyGUI UIForm route after Default Flow reaches EnterMain.
/// </summary>
public sealed class DefaultFlowUiFormRouteController : IFrameworkService
{
    /// <summary>Diagnostic emitted when the UIForm route is selected.</summary>
    public const string RouteSelectedCode = "gf.default_flow.uiform.route_selected";

    /// <summary>Diagnostic emitted when the UIForm route completes.</summary>
    public const string RouteCompletedCode = "gf.default_flow.uiform.route_completed";

    /// <summary>Diagnostic emitted when the UIForm route falls back before opening UI.</summary>
    public const string RouteFallbackCode = "gf.default_flow.uiform.route_fallback";

    /// <summary>Diagnostic emitted when the UIForm route degrades after a concrete failure point.</summary>
    public const string RouteDegradedCode = "gf.default_flow.uiform.route_degraded";

    /// <summary>Stable failure code used when locale events lack a UI-thread dispatcher.</summary>
    public const string UiThreadDispatcherMissingCode = "gf.default_flow.uiform.ui_thread_dispatcher_missing";

    private const string RouteId = "fairygui-uiform";
    private readonly IFairyGuiTemplateUiFormBindingHost _bindingHost;
    private readonly DefaultFlowUiFormRouteOptions _options;
    private readonly Action<string> _probeSink;
    private readonly IDefaultUiThreadDispatcher? _uiThreadDispatcher;
    private DefaultFlowUiFormTimerIntegration? _timerIntegration;
    private DefaultFlowInputNavigationRuntimeConsumer? _inputNavigationConsumer;

    /// <summary>Creates a UIForm route controller.</summary>
    public DefaultFlowUiFormRouteController(
        IFairyGuiTemplateUiFormBindingHost bindingHost,
        DefaultFlowUiFormRouteOptions? options = null,
        Action<string>? probeSink = null,
        IDefaultUiThreadDispatcher? uiThreadDispatcher = null)
    {
        _bindingHost = bindingHost ?? throw new ArgumentNullException(nameof(bindingHost));
        _options = options ?? new DefaultFlowUiFormRouteOptions();
        _probeSink = probeSink ?? Console.WriteLine;
        _uiThreadDispatcher = uiThreadDispatcher;
    }

    /// <summary>Gets the latest Default Flow object-pool consumer report, when GF-POOL was available.</summary>
    public DefaultFlowObjectPoolConsumerReport? LastObjectPoolConsumerReport { get; private set; }

    /// <inheritdoc />
    public string ServiceName => "GF-PROJECT-DEFAULT-UI-ROUTE";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus), typeof(IUiService), typeof(IResourceService)];

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_inputNavigationConsumer is not null)
        {
            await _inputNavigationConsumer.StopAsync();
            _inputNavigationConsumer = null;
        }

        _timerIntegration?.DisposeLifecycleSubscriptions();
        _timerIntegration = null;
    }

    /// <summary>Runs the selected route or returns a fallback decision.</summary>
    public async Task<DefaultFlowUiFormRouteResult> RunAsync(
        IFrameworkContext context,
        DefaultStartupSettings settings,
        CancellationToken cancellationToken,
        bool loadingAlreadyCompleted = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(settings);
        cancellationToken.ThrowIfCancellationRequested();

        await ShutdownAsync(CancellationToken.None);
        LastObjectPoolConsumerReport = null;

        if (!_options.ShouldRun(settings))
        {
            return new DefaultFlowUiFormRouteResult(
                DefaultFlowUiFormRouteStatus.Disabled,
                RouteId,
                "FairyGUI UIForm route is disabled; Godot-native fallback remains selected.",
                [],
                "GODOT_NATIVE_FALLBACK_SELECTED");
        }

        EmitRouteDiagnostic(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Info,
            RouteSelectedCode,
            "FairyGUI UIForm route selected",
            "Project Default selected the FairyGUI UIForm route after Default Flow reached EnterMain.",
            settings,
            stage: "selected",
            fallbackDecision: "NONE");

        if (!context.Services.TryGet<IUiService>(out var uiService))
        {
            return Fallback(
                context.Diagnostics,
                settings,
                "service-resolution",
                "gf.ui.service_missing",
                "Project Default could not resolve IUiService; Godot-native fallback remains the usable route.");
        }

        if (!context.Services.TryGet<IResourceService>(out var resourceService))
        {
            return Fallback(
                context.Diagnostics,
                settings,
                "service-resolution",
                "gf.resource.service_missing",
                "Project Default could not resolve IResourceService; FairyGUI UIForm route cannot validate package keys.");
        }

        DefaultTemplateLocalizationCatalog localizationCatalog;
        if (!context.Services.TryGet<ILocalizationService>(out var localizationService))
        {
            context.Diagnostics.Warn(
                "gf.localization.service_missing_degraded",
                "Project Default is using explicit built-in localization degradation because ILocalizationService is absent; production Core boot always supplies the canonical service.");
            localizationCatalog = new DefaultTemplateLocalizationCatalog(configService: null, settings.LocaleKey);
        }
        else
        {
            localizationCatalog = new DefaultTemplateLocalizationCatalog(localizationService);
        }

        if (_uiThreadDispatcher is null && context.Services.TryGet<IEventBus>(out _))
        {
            return Fallback(
                context.Diagnostics,
                settings,
                "ui-thread-dispatcher",
                UiThreadDispatcherMissingCode,
                "FairyGUI locale refresh requires an explicit UI-thread dispatcher; Godot-native fallback remains selected.");
        }

        DefaultFlowUiFormTimerIntegration? timerIntegration = null;
        FairyGuiUiFormTemplateStackIntegration? flow = null;
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? guideBackNavigationOverride = null;
        if (context.Services.TryGet<ITimerService>(out var timerService) &&
            timerService.FallbackStatus == TimerFallbackStatus.ConcreteScheduler)
        {
            timerIntegration = new DefaultFlowUiFormTimerIntegration(timerService, context.Diagnostics, _probeSink);
            if (context.Services.TryGet<IEventBus>(out var eventBus))
            {
                timerIntegration.ObserveGuideUiClosed(eventBus);
            }

            _timerIntegration = timerIntegration;
            guideBackNavigationOverride = cancellationToken =>
            {
                if (flow is null)
                {
                    throw new InvalidOperationException("FairyGUI UIForm stack integration has not been created.");
                }

                return timerIntegration.ScheduleGuideBackNavigationAsCallbackAsync(
                    flow.NavigateGuideToHomeAsync,
                    DefaultFlowUiFormTimerIntegration.DefaultGuideBackDelay,
                    cancellationToken);
            };
        }

        flow = FairyGuiUiFormTemplateStackIntegration.CreateDefault(
            uiService,
            _bindingHost,
            resourceService,
            context.Diagnostics,
            navigationProbeSink: _probeSink,
            localizationCatalog: localizationCatalog,
            guideBackNavigationOverride: guideBackNavigationOverride,
            eventBus: context.Services.TryGet<IEventBus>(out var localizationEventBus) ? localizationEventBus : null,
            uiThreadDispatcher: _uiThreadDispatcher);
        var stackResult = await flow
            .RunAsync(_options.RunAutomatedNavigation, cancellationToken, loadingAlreadyCompleted)
            ;
        if (!stackResult.Succeeded)
        {
            return Degraded(
                context.Diagnostics,
                settings,
                stackResult.FirstFailureStage ?? "unknown",
                stackResult.FirstFailureCode,
                stackResult.Message,
                stackResult.VisualPath);
        }

        if (context.Services.TryGet<IEventBus>(out var inputEventBus) &&
            _uiThreadDispatcher is not null)
        {
            context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var operationStore);
            _inputNavigationConsumer = new DefaultFlowInputNavigationRuntimeConsumer(
                flow,
                inputEventBus,
                _uiThreadDispatcher,
                context.Diagnostics,
                operationStore);
        }

        LastObjectPoolConsumerReport = await TryRunObjectPoolConsumerAsync(
            context,
            stackResult.VisualPath,
            cancellationToken)
            ;

        var result = new DefaultFlowUiFormRouteResult(
            DefaultFlowUiFormRouteStatus.Completed,
            RouteId,
            "FairyGUI UIForm route completed.",
            stackResult.VisualPath,
            "NONE");
        EmitRouteDiagnostic(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Info,
            RouteCompletedCode,
            "FairyGUI UIForm route completed",
            "Project Default completed the FairyGUI UIForm route without blocking Core boot or deleting the Godot-native fallback.",
            settings,
            stage: "completed",
            fallbackDecision: result.FallbackDecision,
            result.VisualPath);
        return result;
    }

    private async Task<DefaultFlowObjectPoolConsumerReport?> TryRunObjectPoolConsumerAsync(
        IFrameworkContext context,
        IReadOnlyList<string> visualPath,
        CancellationToken cancellationToken)
    {
        if (!context.Services.TryGet<IObjectPoolService>(out var objectPoolService))
        {
            return null;
        }

        var consumer = new DefaultFlowObjectPoolConsumer(
            objectPoolService,
            context.Diagnostics,
            _probeSink);
        return await consumer.RunAsync(visualPath, cancellationToken);
    }

    private static DefaultFlowUiFormRouteResult Fallback(
        IFrameworkDiagnostics diagnostics,
        DefaultStartupSettings settings,
        string stage,
        string errorCode,
        string message)
    {
        var result = new DefaultFlowUiFormRouteResult(
            DefaultFlowUiFormRouteStatus.Fallback,
            RouteId,
            message,
            [],
            "USE_GODOT_NATIVE_FALLBACK",
            errorCode,
            stage);
        EmitRouteDiagnostic(
            diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            RouteFallbackCode,
            "FairyGUI UIForm route fallback selected",
            message,
            settings,
            stage,
            result.FallbackDecision,
            result.VisualPath,
            errorCode);
        return result;
    }

    private static DefaultFlowUiFormRouteResult Degraded(
        IFrameworkDiagnostics diagnostics,
        DefaultStartupSettings settings,
        string stage,
        string? errorCode,
        string message,
        IReadOnlyList<string> visualPath)
    {
        var result = new DefaultFlowUiFormRouteResult(
            DefaultFlowUiFormRouteStatus.Degraded,
            RouteId,
            message,
            visualPath,
            "DEGRADED_KEEP_MAIN_SCENE_AND_KEEP_GODOT_NATIVE_FALLBACK_AVAILABLE",
            errorCode ?? "gf.default_flow.uiform.unknown_failure",
            stage);
        EmitRouteDiagnostic(
            diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            RouteDegradedCode,
            "FairyGUI UIForm route degraded",
            message,
            settings,
            stage,
            result.FallbackDecision,
            result.VisualPath,
            result.FirstFailureCode);
        return result;
    }

    private static void EmitRouteDiagnostic(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        DefaultStartupSettings settings,
        string stage,
        string fallbackDecision,
        IReadOnlyList<string>? visualPath = null,
        string? firstFailureCode = null)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["route"] = RouteId,
                ["stage"] = stage,
                ["adapter_profile"] = settings.AdapterProfile,
                ["fallback_decision"] = fallbackDecision,
                ["visual_path"] = visualPath is null || visualPath.Count == 0 ? "none" : string.Join(" -> ", visualPath),
                ["first_failure_code"] = firstFailureCode ?? "none"
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Verify FairyGUI UIForm route evidence",
                    "Check Story 005 evidence for automated checks, user-assisted Godot visual walkthrough status, fallback decision, and plugin installer boundary.",
                    command: null,
                    documentPath: "ccgs-data/production/qa/evidence/fairygui-uiform-default-flow.md")
            ],
            relatedAdrIds: ["ADR-0007", "ADR-0009", "ADR-0010", "ADR-0016"],
            relatedTraceabilityIds:
            [
                "TR-game-concept-004",
                "TR-game-concept-005",
                "TR-game-concept-008",
                "TR-systems-index-013",
                "TR-systems-index-017",
                "TR-systems-index-021"
            ]);
    }
}
