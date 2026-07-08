using GameFrameworkAtGodot.Core;
using Godot;
namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default startup extension that registers the default Procedure graph through Core contracts.
/// </summary>
public sealed class DefaultFlowStartupExtension :
    IFrameworkStartupExtension,
    IFrameworkGodotRuntimeAdapterConfigurator,
    IFrameworkPostBootRuntimeDriver
{
    /// <summary>Diagnostic emitted when the Loading UI minimum visible duration is disabled by accepted risk.</summary>
    public const string MinimumVisibleDurationAcceptedRiskCode = "gf.default_flow.loading_ui.minimum_duration_accepted_risk";

    /// <summary>Diagnostic emitted when the Loading UI is not opened and cannot be observed.</summary>
    public const string LoadingUiObservationUnavailableCode = "gf.default_flow.loading_ui.observation_unavailable";

    /// <summary>Diagnostic emitted after the runtime driver applies the minimum visible duration.</summary>
    public const string MinimumVisibleDurationAppliedCode = "gf.default_flow.loading_ui.minimum_duration_applied";

    private readonly DefaultLoadingUiObservabilityOptions _loadingUiObservability;
    private readonly IDefaultLoadingVisibilityDelay _loadingVisibilityDelay;
    private DefaultFlowUiFormRouteController? _uiFormRouteController;
    private bool _printUiFormRouteProbeToGodotOutput;
    private const string AutoUiFormWalkthroughArgument = "--gf-uiform-auto-walkthrough";
    private const string AutoUiFormWalkthroughEnvironmentVariable = "GF_UIFORM_AUTO_WALKTHROUGH";

    /// <summary>Creates the default Project Default startup extension.</summary>
    public DefaultFlowStartupExtension()
        : this(null, null)
    {
    }

    /// <summary>Creates a Project Default startup extension with explicit Loading UI observability boundaries.</summary>
    public DefaultFlowStartupExtension(
        DefaultLoadingUiObservabilityOptions? loadingUiObservability,
        IDefaultLoadingVisibilityDelay? loadingVisibilityDelay,
        DefaultFlowUiFormRouteController? uiFormRouteController = null)
    {
        _loadingUiObservability = loadingUiObservability ?? new DefaultLoadingUiObservabilityOptions();
        _loadingVisibilityDelay = loadingVisibilityDelay ?? new DefaultLoadingVisibilityDelay();
        _uiFormRouteController = uiFormRouteController;
    }

    /// <inheritdoc />
    public string ExtensionId => DefaultFlowProcedureRegistrar.ExtensionId;

    /// <inheritdoc />
    public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

    /// <inheritdoc />
    public string DriverId => "gf.project_default.default_flow_runtime_driver";

    /// <inheritdoc />
    public void ConfigureGodotRuntimeAdapters(Node rootNode, FrameworkRootRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(rootNode);
        ArgumentNullException.ThrowIfNull(runtime);

        if (IsHeadlessDisplayServer())
        {
            return;
        }

        var surfaceHost = new GodotFairyGuiUiFormSurfaceHost(rootNode);
        var runAutomatedNavigation = IsUiFormAutoWalkthroughRequested();
        _uiFormRouteController ??= new DefaultFlowUiFormRouteController(
            surfaceHost,
            new DefaultFlowUiFormRouteOptions(
                DefaultFlowUiFormRouteMode.FairyGuiUiForm,
                runAutomatedNavigation: runAutomatedNavigation),
            message => PrintProbe(message, printToGodotOutput: true));
        _printUiFormRouteProbeToGodotOutput = true;

        runtime.ConfigureRuntimeAdapters(
            resourceService: new ResourceService(
                FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(),
                new GodotResourceLoadAdapter()),
            uiService: new FairyGuiUiFormAdapter(
                FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
                surfaceHost),
            objectPoolService: new ObjectPoolService());
    }

    /// <inheritdoc />
    public void RegisterStartupServices(IServiceRegistry services)
    {
        DefaultFlowProcedureRegistrar.EnsureStartupStateService(services);
    }

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        return DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
    }

    /// <inheritdoc />
    public async Task RunAfterBootAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Services.TryGet<IProcedureService>(out var procedureService))
        {
            context.Diagnostics.Error(
                "gf.default_flow.runtime_driver.procedure_missing",
                "Project Default runtime driver could not run because IProcedureService is unavailable.");
            return;
        }

        if (!string.Equals(procedureService.CurrentProcedureId, DefaultFlowProcedureIds.Bootstrap, StringComparison.Ordinal))
        {
            context.Diagnostics.Info(
                "gf.default_flow.runtime_driver.skipped",
                $"Project Default runtime driver skipped because the active Procedure is {procedureService.CurrentProcedureId}.");
            return;
        }

        await ChangeProcedureOrThrowAsync(
            procedureService,
            DefaultFlowProcedureIds.ConfigSettings,
            "default-flow-config",
            cancellationToken);

        if (!context.Services.TryGet<IDefaultStartupSettingsState>(out var startupState) ||
            startupState.Current is not { } settings)
        {
            context.Diagnostics.Error(
                "gf.default_flow.runtime_driver.startup_settings_missing",
                "Project Default runtime driver could not continue because ConfigSettings did not record startup settings.");
            throw new InvalidOperationException("Project Default startup settings were not recorded.");
        }

        await ChangeProcedureOrThrowAsync(
            procedureService,
            DefaultFlowProcedureIds.Loading,
            "default-flow-loading",
            cancellationToken);

        var loadingHandle = await TryOpenLoadingUiAsync(context, settings.LoadingUiKey, cancellationToken)
            ;

        try
        {
            if (settings.UseLoadingScene)
            {
                await RequestSceneOrThrowAsync(
                    context,
                    settings.LoadingSceneKey,
                    DefaultFlowProcedureIds.Loading,
                    "default-flow-loading-scene",
                    cancellationToken);
            }

            await BindLoadingStatusIfOpenAsync(context, loadingHandle, cancellationToken);
            await EnforceLoadingObservabilityAsync(context, loadingHandle is not null, cancellationToken)
                ;

            await RequestSceneOrThrowAsync(
                context,
                settings.MainSceneKey,
                DefaultFlowProcedureIds.Loading,
                "default-flow-main-scene",
                cancellationToken);

            await ChangeProcedureOrThrowAsync(
                procedureService,
                DefaultFlowProcedureIds.EnterMain,
                "default-flow-enter-main",
                cancellationToken);

            if (_uiFormRouteController is not null)
            {
                var routeResult = await _uiFormRouteController
                    .RunAsync(context, settings, cancellationToken)
                    ;
                PrintUiFormRouteProbe(routeResult, _printUiFormRouteProbeToGodotOutput);
            }
        }
        finally
        {
            await CloseLoadingUiIfOpenAsync(context, loadingHandle, cancellationToken);
        }

        context.Diagnostics.Info(
            "gf.default_flow.runtime_driver.completed",
            $"Project Default runtime driver reached {DefaultFlowProcedureIds.EnterMain} with main scene key {settings.MainSceneKey}.");
    }

    private static async Task ChangeProcedureOrThrowAsync(
        IProcedureService procedureService,
        string procedureId,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await procedureService.ChangeToAsync(
            procedureId,
            new ProcedureTransitionOptions(reason: reason),
            cancellationToken);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(result.Message);
        }
    }

    private static async Task RequestSceneOrThrowAsync(
        IFrameworkContext context,
        string sceneKey,
        string requesterProcedureId,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await ProcedureSceneRequestBoundary.RequestSceneAsync(
            context,
            sceneKey,
            requesterProcedureId,
            reason,
            cancellationToken);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(result.Message);
        }
    }

    private static async Task<UiHandle?> TryOpenLoadingUiAsync(
        IFrameworkContext context,
        string loadingUiKey,
        CancellationToken cancellationToken)
    {
        if (!context.Services.TryGet<IUiService>(out var uiService))
        {
            EmitLoadingUiObservationUnavailable(
                context,
                loadingUiKey,
                "gf.ui.service_missing",
                "Project Default runtime driver could not resolve IUiService.");
            return null;
        }

        var opened = await uiService
            .OpenAsync(loadingUiKey, new UiOpenOptions(UiLayer.Loading), cancellationToken)
            ;
        if (opened.Succeeded)
        {
            return opened.Handle;
        }

        EmitLoadingUiObservationUnavailable(
            context,
            opened.UiKey,
            opened.ErrorCode ?? "gf.ui.open.failed",
            opened.Message);
        return null;
    }

    private static async Task BindLoadingStatusIfOpenAsync(
        IFrameworkContext context,
        UiHandle? loadingHandle,
        CancellationToken cancellationToken)
    {
        if (loadingHandle is null)
        {
            return;
        }

        if (context.Services.TryGet<IUiService>(out var uiService) &&
            uiService is GodotLoadingUiAdapter loadingAdapter)
        {
            await loadingAdapter
                .BindStatusAsync(
                    loadingHandle,
                    DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.SceneLoading),
                    cancellationToken)
                ;
        }
    }

    private async Task EnforceLoadingObservabilityAsync(
        IFrameworkContext context,
        bool loadingUiOpened,
        CancellationToken cancellationToken)
    {
        if (_loadingUiObservability.IsAcceptedRiskDisabled)
        {
            FrameworkDiagnosticsEmitter.Emit(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                MinimumVisibleDurationAcceptedRiskCode,
                "Loading UI minimum visible duration disabled by accepted risk",
                "Project Default startup is configured with a zero Loading UI visible duration.",
                blocksBoot: false,
                context: new Dictionary<string, string>
                {
                    ["minimum_visible_duration_ms"] = "0",
                    ["accepted_risk_recorded"] = "true"
                },
                actions: LoadingUiDiagnosticActions(),
                relatedAdrIds: ["ADR-0009", "ADR-0016"],
                relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
            return;
        }

        if (!loadingUiOpened)
        {
            return;
        }

        await _loadingVisibilityDelay
            .DelayAsync(_loadingUiObservability.MinimumVisibleDuration, cancellationToken)
            ;

        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Info,
            MinimumVisibleDurationAppliedCode,
            "Loading UI minimum visible duration applied",
            "Project Default kept Loading UI observable before entering the main scene.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["minimum_visible_duration_ms"] = ((int)_loadingUiObservability.MinimumVisibleDuration.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["maximum_default_budget_ms"] = ((int)DefaultLoadingUiObservabilityOptions.DefaultMaximumVisibleDuration.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture)
            },
            actions: LoadingUiDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static async Task CloseLoadingUiIfOpenAsync(
        IFrameworkContext context,
        UiHandle? loadingHandle,
        CancellationToken cancellationToken)
    {
        if (loadingHandle is null || !context.Services.TryGet<IUiService>(out var uiService))
        {
            return;
        }

        var closed = await uiService
            .CloseAsync(loadingHandle, new UiCloseOptions(immediate: true, reason: "default-flow-enter-main"), cancellationToken)
            ;
        if (closed.Succeeded)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            closed.ErrorCode ?? "gf.ui.close.failed",
            "Loading UI close did not complete during default flow handoff",
            closed.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = closed.UiKey,
                ["phase"] = DefaultFlowProcedureIds.EnterMain
            },
            actions: LoadingUiDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-021"]);
    }

    private static void EmitLoadingUiObservationUnavailable(
        IFrameworkContext context,
        string loadingUiKey,
        string errorCode,
        string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            LoadingUiObservationUnavailableCode,
            "Loading UI observation is unavailable",
            "Project Default could not open Loading UI, so minimum visible duration cannot prove visual observability.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = loadingUiKey,
                ["open_error_code"] = errorCode,
                ["open_message"] = message
            },
            actions: LoadingUiDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> LoadingUiDiagnosticActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Verify Loading UI evidence",
                "Record Loading visibility, minimum visible duration, MainMenu reachability, screenshot state, and Core-only boot separately.",
                command: null,
                documentPath: "ccgs-data/production/qa/evidence/s4-fix-02-loading-ui-observability.md")
        ];
    }

    private static bool IsHeadlessDisplayServer()
    {
        return string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUiFormAutoWalkthroughRequested()
    {
        if (OS.GetCmdlineUserArgs().Any(arg => string.Equals(arg, AutoUiFormWalkthroughArgument, StringComparison.Ordinal)))
        {
            return true;
        }

        var environmentValue = OS.GetEnvironment(AutoUiFormWalkthroughEnvironmentVariable);
        return string.Equals(environmentValue, "1", StringComparison.Ordinal) ||
            string.Equals(environmentValue, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static void PrintUiFormRouteProbe(DefaultFlowUiFormRouteResult routeResult, bool printToGodotOutput)
    {
        ArgumentNullException.ThrowIfNull(routeResult);
        PrintProbe(
            "GF_UIFORM_ROUTE:" +
            $"status={routeResult.Status};" +
            $"route={routeResult.RouteId};" +
            $"visual_path={(routeResult.VisualPath.Count == 0 ? "none" : string.Join(" -> ", routeResult.VisualPath))};" +
            $"fallback={routeResult.FallbackDecision};" +
            $"first_failure_code={routeResult.FirstFailureCode ?? "none"};" +
            $"first_failure_stage={routeResult.FirstFailureStage ?? "none"}",
            printToGodotOutput);
    }

    private static void PrintProbe(string message, bool printToGodotOutput)
    {
        Console.WriteLine(message);
        if (printToGodotOutput)
        {
            GD.Print(message);
        }
    }
}
