using GameFrameworkAtGodot.Core;
using Godot;
namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default startup extension that registers the default Procedure graph through Core contracts.
/// </summary>
[FrameworkStartupExtensionMetadata(FrameworkPackageCategory.ProjectDefault)]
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

    /// <summary>Diagnostic emitted when Project Default composition is not ready to register or drive the default flow.</summary>
    public const string CompositionNotReadyCode = "gf.project_default.composition.default_flow_not_ready";

    /// <summary>Diagnostic emitted when a display-backed runtime cannot capture the Godot UI synchronization context.</summary>
    public const string UiThreadDispatcherUnavailableCode = "gf.project_default.ui_thread_dispatcher.unavailable";

    private readonly DefaultLoadingUiObservabilityOptions _loadingUiObservability;
    private readonly IDefaultLoadingVisibilityDelay _loadingVisibilityDelay;
    private ProjectDefaultRuntimeComposition? _runtimeComposition;
    private DefaultFlowUiFormRouteController? _uiFormRouteController;
    private IProjectDefaultRuntimeState? _runtimeState;
    private bool _saveProviderRegistered;
    private IDefaultUiThreadDispatcher? _uiThreadDispatcher;
    private readonly ProjectDefaultCapabilityOperationStore _capabilityOperations = new();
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
        DefaultFlowUiFormRouteController? uiFormRouteController = null,
        ProjectDefaultRuntimeComposition? runtimeComposition = null)
    {
        _loadingUiObservability = loadingUiObservability ?? new DefaultLoadingUiObservabilityOptions();
        _loadingVisibilityDelay = loadingVisibilityDelay ?? new DefaultLoadingVisibilityDelay();
        _uiFormRouteController = uiFormRouteController;
        _runtimeComposition = runtimeComposition;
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

        runtime.ConfigureRuntimeDataServices(
            new SettingsService(LocalJsonSettingsStore.CreateForGodotUserData(ProjectSettings.GlobalizePath)),
            new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            new SaveService(LocalJsonSaveStore.CreateForGodotUserData(ProjectSettings.GlobalizePath)),
            new ConfigService(new GeneratedConfigTablesLoader(
                ProjectDefaultGeneratedConfig.CreateLoadOptions(ProjectSettings.GlobalizePath("res:/" + "/")))));
        runtime.ConfigureInputFrameResultObserver(result =>
        {
            if (runtime.Context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var store))
            {
                store.Record(ProjectDefaultCapabilityOperationResult.FromInputFrame(result));
            }
        });

        if (IsHeadlessDisplayServer())
        {
            return;
        }

        var synchronizationContext = SynchronizationContext.Current;
        if (_uiThreadDispatcher is null && synchronizationContext is null)
        {
            _runtimeComposition ??= CreateHeadlessDegradedComposition();
            runtime.Diagnostics.Error(
                UiThreadDispatcherUnavailableCode,
                "Project Default disabled display-backed FairyGUI composition because the Godot UI synchronization context was unavailable.");
            return;
        }

        _uiThreadDispatcher ??= new SynchronizationContextDefaultUiThreadDispatcher(synchronizationContext!);

        var surfaceHost = new GodotFairyGuiUiFormSurfaceHost(rootNode);
        var resourceService = new ResourceService(
            ProjectDefaultAudioCatalog.AddTo(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog()),
            new GodotResourceLoadAdapter());
        var uiService = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            surfaceHost);
        var audioService = new ResourceBackedAudioService(
            ProjectDefaultAudioCatalog.CreateAudioCatalog(),
            new GodotNativeAudioPlaybackAdapter(
                resourceService,
                new GodotNativeAudioPlaybackHost(rootNode)));
        var inputService = new GodotNativeInputAdapter(
            GodotNativeInputActionMap.CreateDefault(),
            new GodotNativeInputHost());
        var runAutomatedNavigation = IsUiFormAutoWalkthroughRequested();
        _uiFormRouteController ??= new DefaultFlowUiFormRouteController(
            surfaceHost,
            new DefaultFlowUiFormRouteOptions(
                DefaultFlowUiFormRouteMode.FairyGuiUiForm,
                runAutomatedNavigation: runAutomatedNavigation),
            message => PrintProbe(message, printToGodotOutput: true),
            _uiThreadDispatcher);
        _printUiFormRouteProbeToGodotOutput = true;

        _runtimeComposition ??= CreateRuntimeComposition(uiService, audioService, inputService);

        runtime.ConfigureRuntimeAdapters(
            resourceService: resourceService,
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()),
            objectPoolService: new ObjectPoolService());
    }

    /// <inheritdoc />
    public void RegisterStartupServices(IServiceRegistry services)
    {
        _runtimeComposition ??= CreateHeadlessDegradedComposition();
        _runtimeComposition.Compose(services);
        if (!services.TryGet<IProjectDefaultCapabilityOperationStore>(out _))
        {
            services.Register<IProjectDefaultCapabilityOperationStore>(
                _capabilityOperations,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false));
        }
        if (_uiFormRouteController is not null &&
            services.TryGet<DefaultFlowUiFormRouteController>(out var existingRouteController))
        {
            _uiFormRouteController = existingRouteController;
        }
        else if (_uiFormRouteController is not null)
        {
            services.Register(
                _uiFormRouteController,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false));
        }
        RegisterPersistence(services);
    }

    private void RegisterPersistence(IServiceRegistry services)
    {
        if (services.TryGet<IProjectDefaultRuntimeState>(out var existingState))
        {
            _runtimeState = existingState;
        }
        else
        {
            _runtimeState ??= new ProjectDefaultRuntimeState();
            services.Register<IProjectDefaultRuntimeState>(
                _runtimeState,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false));
        }

        if (!_saveProviderRegistered && services.TryGet<ISaveService>(out var saveService))
        {
            saveService.RegisterProvider(new ProjectDefaultRuntimeSaveDataProvider(_runtimeState));
            _saveProviderRegistered = true;
        }
    }

    private static ProjectDefaultRuntimeComposition CreateRuntimeComposition(
        IUiService uiService,
        IAudioService audioService,
        IInputService inputService)
    {
        return new ProjectDefaultRuntimeComposition(
            () => new DefaultStartupSettingsState(),
            () => uiService,
            () => audioService,
            () => inputService,
            flowValidator: state => state is DefaultStartupSettingsState,
            uiValidator: service =>
                service is FairyGuiUiFormAdapter &&
                service.RequiredServices.Contains(typeof(IResourceService)),
            audioValidator: service => service is ResourceBackedAudioService,
            inputValidator: ValidateDefaultInputWiring);
    }

    private static ProjectDefaultRuntimeComposition CreateHeadlessDegradedComposition()
    {
        return new ProjectDefaultRuntimeComposition(
            () => new DefaultStartupSettingsState(),
            () => null,
            () => null,
            () => null,
            flowValidator: state => state is DefaultStartupSettingsState);
    }

    private static bool ValidateDefaultInputWiring(IInputService service)
    {
        if (service is not GodotNativeInputAdapter adapter ||
            !InputProfileValidation.Validate(adapter.ActionMap.Profile).Succeeded)
        {
            return false;
        }

        var mappings = adapter.ActionMap.GodotActionNamesByActionKey;
        return adapter.ActionMap.Profile.RequiredActionKeys.All(actionKey =>
                mappings.TryGetValue(actionKey, out var actionName) &&
                !string.IsNullOrWhiteSpace(actionName)) &&
            mappings.Values.Distinct(StringComparer.Ordinal).Count() == mappings.Count &&
            adapter.HasAllMappedActions();
    }

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        if (_runtimeComposition is null || !_runtimeComposition.IsReady)
        {
            return FrameworkExtensionRegistrationResult.Failure(
                ExtensionId,
                DefaultFlowProcedureGraph.CreateDefault().ProcedureIds,
                CompositionNotReadyCode,
                "Project Default procedure registration was skipped because Flow, UI, Audio, or Input composition is not Ready.");
        }

        return DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
    }

    /// <inheritdoc />
    public async Task RunAfterBootAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (_runtimeComposition is null || !_runtimeComposition.IsReady)
        {
            context.Diagnostics.Warn(
                CompositionNotReadyCode,
                "Project Default runtime driver skipped because runtime composition is not Ready.");
            return;
        }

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

        var loadingStagesCompleted = false;
        try
        {
            await BindLoadingProgressIfOpenAsync(
                context,
                loadingHandle,
                DefaultLoadingStatusPhase.SceneLoading,
                progressPercent: 0,
                cancellationToken);

            if (settings.UseLoadingScene)
            {
                await RequestSceneOrThrowAsync(
                    context,
                    settings.LoadingSceneKey,
                    DefaultFlowProcedureIds.Loading,
                    "default-flow-loading-scene",
                    "loading_scene",
                    cancellationToken);
            }

            await BindLoadingProgressIfOpenAsync(
                context,
                loadingHandle,
                DefaultLoadingStatusPhase.SceneLoading,
                progressPercent: 65,
                cancellationToken);
            await EnforceLoadingObservabilityAsync(context, loadingHandle is not null, cancellationToken)
                ;

            await RequestSceneOrThrowAsync(
                context,
                settings.MainSceneKey,
                DefaultFlowProcedureIds.Loading,
                "default-flow-main-scene",
                "main_scene",
                cancellationToken);

            await BindLoadingProgressIfOpenAsync(
                context,
                loadingHandle,
                DefaultLoadingStatusPhase.EnteringMain,
                progressPercent: 100,
                cancellationToken);
            loadingStagesCompleted = true;
        }
        finally
        {
            var loadingClosed = await CloseLoadingUiIfOpenAsync(
                context,
                loadingHandle,
                CancellationToken.None);
            if (loadingStagesCompleted && !loadingClosed)
            {
                throw new InvalidOperationException(
                    "Project Default cannot enter main because the Loading UI did not close successfully.");
            }
        }

        await ChangeProcedureOrThrowAsync(
            procedureService,
            DefaultFlowProcedureIds.EnterMain,
            "default-flow-enter-main",
            cancellationToken);

        if (_uiFormRouteController is not null)
        {
            var routeResult = await _uiFormRouteController
                .RunAsync(context, settings, cancellationToken, loadingAlreadyCompleted: true)
                ;
            PrintUiFormRouteProbe(routeResult, _printUiFormRouteProbeToGodotOutput);
            RecordUiRouteOperation(context, routeResult);
            if (routeResult.Status == DefaultFlowUiFormRouteStatus.Completed)
            {
                await TryPlayUiReadyAudioAsync(context, cancellationToken);
            }
        }

        if (context.Services.TryGet<IProjectDefaultRuntimeState>(out var runtimeState))
        {
            runtimeState.Update(procedureService.CurrentProcedureId, settings.MainSceneKey);
        }

        context.Diagnostics.Info(
            "gf.default_flow.runtime_driver.completed",
            $"Project Default runtime driver reached {DefaultFlowProcedureIds.EnterMain} with main scene key {settings.MainSceneKey}.");
    }

    private static async Task TryPlayUiReadyAudioAsync(
        IFrameworkContext context,
        CancellationToken cancellationToken)
    {
        if (!context.Services.TryGet<IAudioService>(out var audioService))
        {
            RecordCapabilityOperation(
                context,
                ProjectDefaultCapabilityOperationResult.Failed(
                    "Audio",
                    "play_ui",
                    "ServiceMissing",
                    "gf.audio.default_flow.service_missing",
                    "Project Default reached Home without a resolved IAudioService."));
            context.Diagnostics.Warn(
                "gf.audio.default_flow.service_missing",
                "Project Default reached Home without a resolved IAudioService; UI and input remain usable.");
            return;
        }

        AudioPlaybackResult result;
        try
        {
            result = await audioService
                .PlayUiAsync(ProjectDefaultAudioCatalog.UiReadyAudioKey, new AudioPlayOptions(), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            RecordCapabilityOperation(
                context,
                ProjectDefaultCapabilityOperationResult.Failed(
                    "Audio",
                    "play_ui",
                    "Exception",
                    "gf.audio.default_flow.play_exception",
                    "Project Default UI-ready audio threw " + exception.GetType().Name + "."));
            context.Diagnostics.Warn(
                "gf.audio.default_flow.play_exception",
                "Project Default UI-ready audio threw " + exception.GetType().Name +
                "; UI and input remain usable.");
            return;
        }

        RecordCapabilityOperation(
            context,
            ProjectDefaultCapabilityOperationResult.FromAudioPlayback(result));

        if (!result.Succeeded)
        {
            context.Diagnostics.Warn(
                result.ErrorCode ?? "gf.audio.default_flow.play_failed",
                "Project Default UI-ready audio did not play; UI and input remain usable. " + result.Message);
        }
    }

    private static void RecordUiRouteOperation(
        IFrameworkContext context,
        DefaultFlowUiFormRouteResult result)
    {
        var normalized = result.Status == DefaultFlowUiFormRouteStatus.Completed
            ? ProjectDefaultCapabilityOperationResult.Completed(
                "UI",
                "open_home_route",
                result.Status.ToString(),
                result.Message)
            : ProjectDefaultCapabilityOperationResult.Failed(
                "UI",
                "open_home_route",
                result.Status.ToString(),
                result.Status == DefaultFlowUiFormRouteStatus.Disabled
                    ? "gf.ui.default_flow.route_disabled"
                    : "gf.ui.default_flow.route_not_completed",
                result.Message);
        RecordCapabilityOperation(context, normalized);
    }

    private static void RecordCapabilityOperation(
        IFrameworkContext context,
        ProjectDefaultCapabilityOperationResult result)
    {
        if (context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var store))
        {
            store.Record(result);
        }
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
        string failureStage,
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
            EmitSceneFailureDiagnostic(context, sceneKey, failureStage, result);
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

    private static async Task BindLoadingProgressIfOpenAsync(
        IFrameworkContext context,
        UiHandle? loadingHandle,
        DefaultLoadingStatusPhase phase,
        int progressPercent,
        CancellationToken cancellationToken)
    {
        if (loadingHandle is null)
        {
            return;
        }

        if (!context.Services.TryGet<IUiService>(out var uiService) ||
            uiService is not IDefaultLoadingStatusSink loadingStatusSink)
        {
            EmitLoadingUiObservationUnavailable(
                context,
                loadingHandle.UiKey,
                "gf.ui.loading.status_sink_missing",
                "The selected IUiService does not implement the Project Default Loading status sink.");
            return;
        }

        var result = await loadingStatusSink
            .BindLoadingStatusAsync(
                loadingHandle,
                DefaultLoadingStatusPresenter.PresentProgress(phase, progressPercent),
                cancellationToken)
            ;
        if (!result.Succeeded)
        {
            EmitLoadingUiObservationUnavailable(
                context,
                loadingHandle.UiKey,
                result.ErrorCode ?? "gf.ui.loading.status_bind_failed",
                result.Message);
        }
    }

    private static void EmitSceneFailureDiagnostic(
        IFrameworkContext context,
        string sceneKey,
        string failureStage,
        SceneRequestResult result)
    {
        var errorCode = result.ErrorCode ?? "gf.scene.request.failed";
        var systemId = SystemIdForSceneFailure(errorCode);
        var diagnostic = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Error,
            $"gf.default_flow.{failureStage}.failed",
            systemId,
            "Project Default scene request failed",
            result.Message,
            [
                new FrameworkDiagnosticAction(
                    "Verify Project Default scene key",
                    "Verify generated startup config and the GF-RESOURCE scene catalog entry, then rerun the targeted startup-chain integration test.",
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0007-resource-and-scene-loading-strategy.md")
            ],
            new Dictionary<string, string>
            {
                ["stable_key"] = SafeStableKey(sceneKey),
                ["failure_stage"] = failureStage,
                ["source_error_code"] = errorCode,
                ["requester_procedure_id"] = DefaultFlowProcedureIds.Loading
            },
            ["ADR-0004", "ADR-0007", "ADR-0016"],
            ["TR-systems-index-007", "TR-systems-index-008", "TR-systems-index-021"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
        EmitStructuredDiagnostic(context.Diagnostics, diagnostic);
    }

    private static string SafeStableKey(string? stableKey)
    {
        if (string.IsNullOrWhiteSpace(stableKey))
        {
            return "<empty>";
        }

        var normalized = stableKey.Trim();
        return SceneKeyValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }

    private static string SystemIdForSceneFailure(string errorCode)
    {
        return errorCode.StartsWith("gf.resource.", StringComparison.Ordinal) ||
            errorCode.StartsWith("gf.scene.resource.", StringComparison.Ordinal) ||
            string.Equals(errorCode, "gf.scene.transition.resource_load_failed", StringComparison.Ordinal)
            ? "GF-RESOURCE"
            : "GF-SCENE";
    }

    private static void EmitStructuredDiagnostic(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticRecord record)
    {
        switch (diagnostics)
        {
            case IDiagnosticsService service:
                service.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                diagnostics.Error(record.Code, record.Message);
                break;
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

    private static async Task<bool> CloseLoadingUiIfOpenAsync(
        IFrameworkContext context,
        UiHandle? loadingHandle,
        CancellationToken cancellationToken)
    {
        if (loadingHandle is null)
        {
            return true;
        }

        if (!context.Services.TryGet<IUiService>(out var uiService))
        {
            EmitLoadingCloseFailure(
                context,
                loadingHandle.UiKey,
                "gf.ui.service_missing",
                "Loading UI close could not resolve IUiService.");
            return false;
        }

        UiCloseResult closed;
        try
        {
            closed = await uiService
                .CloseAsync(loadingHandle, new UiCloseOptions(immediate: true, reason: "default-flow-enter-main"), cancellationToken)
                ;
        }
        catch (Exception ex)
        {
            EmitLoadingCloseFailure(
                context,
                loadingHandle.UiKey,
                "gf.default_flow.loading_ui.close_exception",
                $"Loading UI close threw {ex.GetType().Name}.");
            return false;
        }

        if (closed.Succeeded)
        {
            return true;
        }

        EmitLoadingCloseFailure(
            context,
            closed.UiKey,
            closed.ErrorCode ?? "gf.ui.close.failed",
            closed.Message);
        return false;
    }

    private static void EmitLoadingCloseFailure(
        IFrameworkContext context,
        string uiKey,
        string errorCode,
        string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            errorCode,
            "Loading UI close did not complete during default flow handoff",
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = uiKey,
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
