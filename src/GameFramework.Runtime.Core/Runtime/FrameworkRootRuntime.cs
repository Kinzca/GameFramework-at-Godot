using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# runtime owned by <see cref="GameFrameworkRoot"/> for Core boot and shutdown.
/// </summary>
public sealed class FrameworkRootRuntime
{
    private readonly IFrameworkContext _context;
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly IFrameworkDiagnostics _diagnosticsCompatibilityFacade;
    private readonly IEventBus _eventBus;
    private ISceneKeyResolver _sceneKeyResolver;
    private readonly ISceneService _sceneService;
    private IConfigService _configService;
    private ISettingsService _settingsService;
    private ILocalizationService _localizationService;
    private ISaveService _saveService;
    private IEntityRuntimeAdapter _entityRuntimeAdapter;
    private readonly IEntityService _entityService;
    private readonly IActorService _actorService;
    private readonly IVersionService _versionService;
    private IResourceLoadAdapter _resourceLoadAdapter;
    private IResourceService _resourceService;
    private ISceneTransitionAdapter? _sceneTransitionAdapter;
    private IUiService _uiService;
    private IAudioService _audioService;
    private IInputService _inputService;
    private IInputFrameUpdater? _inputFrameUpdater;
    private bool _inputFrameUpdateExceptionReported;
    private long _lastInputSnapshotVersion;
    private Action<InputFrameUpdateResult>? _inputFrameResultObserver;
    private bool _inputFrameResultObserverExceptionReported;
    private INetworkRequestService _networkRequestService;
    private IDownloadService _downloadService;
    private IRealtimeConnectionService _realtimeConnectionService;
    private readonly INetworkHealthService _networkHealthService;
    private ICameraService _cameraService;
    private ITimerService _timerService;
    private readonly IRuntimeProfilerService _runtimeProfilerService;
    private IObjectPoolService _objectPoolService;
    private bool _timerTicksEnabled;
    private readonly IProcedureService _procedureService;
    private readonly Func<IProcedureService, FrameworkExtensionRegistrationResult?>? _configureStartupProcedures;
    private readonly IReadOnlyList<IFrameworkStartupExtension> _startupExtensions;
    private readonly FrameworkBootController _bootController;

    /// <summary>Creates a runtime with the default Core registry and diagnostics context.</summary>
    public FrameworkRootRuntime()
        : this(new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()))
    {
    }

    /// <summary>Creates a runtime with default Core services and explicit startup extensions.</summary>
    public FrameworkRootRuntime(IEnumerable<IFrameworkStartupExtension> startupExtensions)
        : this(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: startupExtensions)
    {
    }

    /// <summary>Creates a runtime with an explicit context for tests and setup tooling.</summary>
    public FrameworkRootRuntime(
        IFrameworkContext context,
        ISettingsService? settingsService = null,
        ILocalizationService? localizationService = null,
        ISaveService? saveService = null,
        IEntityService? entityService = null,
        IActorService? actorService = null,
        IEntityRuntimeAdapter? entityRuntimeAdapter = null,
        Func<IProcedureService, FrameworkExtensionRegistrationResult?>? configureStartupProcedures = null,
        IEnumerable<IFrameworkStartupExtension>? startupExtensions = null,
        IConfigService? configService = null,
        IVersionService? versionService = null,
        IResourceService? resourceService = null,
        IResourceLoadAdapter? resourceLoadAdapter = null,
        ISceneTransitionAdapter? sceneTransitionAdapter = null,
        IUiService? uiService = null,
        IAudioService? audioService = null,
        IInputService? inputService = null,
        INetworkRequestService? networkRequestService = null,
        IDownloadService? downloadService = null,
        IRealtimeConnectionService? realtimeConnectionService = null,
        INetworkHealthService? networkHealthService = null,
        ICameraService? cameraService = null,
        ITimerService? timerService = null,
        IObjectPoolService? objectPoolService = null,
        IRuntimeProfilerService? runtimeProfilerService = null,
        ISceneKeyResolver? sceneKeyResolver = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        _diagnosticsService = context.Diagnostics as IDiagnosticsService
            ?? new DiagnosticsService(
                DiagnosticsService.DefaultCapacity,
                () => DateTimeOffset.UtcNow,
                context.Diagnostics);
        _diagnosticsCompatibilityFacade = new FrameworkDiagnosticsCompatibilityFacade(_diagnosticsService);
        _eventBus = new EventBus();
        _sceneKeyResolver = sceneKeyResolver ?? new SceneKeyResolver(SceneCatalog.CreateDefault());
        _sceneService = new SceneService();
        _configService = configService ?? CreateDefaultConfigService();
        _settingsService = settingsService ?? new SettingsService();
        _localizationService = localizationService ?? new LocalizationService();
        _saveService = saveService ?? new SaveService();
        _entityRuntimeAdapter = entityRuntimeAdapter ?? new InMemoryEntityRuntimeAdapter();
        _entityService = entityService ?? new EntityService();
        _actorService = actorService ?? new ActorService();
        _versionService = versionService ?? CreateDefaultVersionService();
        _resourceLoadAdapter = resourceLoadAdapter ?? new LocalResourceLoadAdapter();
        _resourceService = resourceService ?? new ResourceService(ResourceCatalog.CreateDefault());
        _sceneTransitionAdapter = sceneTransitionAdapter;
        _uiService = uiService ?? new FallbackUiService();
        _audioService = audioService ?? new FallbackAudioService();
        _inputService = inputService ?? new FallbackInputService();
        _networkRequestService = networkRequestService ?? new FallbackNetworkRequestService();
        _downloadService = downloadService ?? new FallbackDownloadService();
        _realtimeConnectionService = realtimeConnectionService ?? new FallbackRealtimeConnectionService();
        _networkHealthService = networkHealthService ?? new NetworkHealthService();
        _cameraService = cameraService ?? new FallbackCameraService();
        _timerService = timerService ?? new TimerService();
        _runtimeProfilerService = runtimeProfilerService ?? new RuntimeProfilerService();
        _objectPoolService = objectPoolService ?? new FallbackObjectPoolService();
        _procedureService = new ProcedureService();
        _configureStartupProcedures = configureStartupProcedures;
        _startupExtensions = (startupExtensions ?? []).ToArray();
        _context = ReferenceEquals(context.Diagnostics, _diagnosticsService)
            ? context
            : new FrameworkContext(context.Services, _diagnosticsService);
        _bootController = new FrameworkBootController(
            _context.Diagnostics,
            BootCoreServicesAsync,
            ShutdownCoreServicesAsync);
    }

    /// <summary>Gets the framework context owned by this runtime.</summary>
    public IFrameworkContext Context => _context;

    /// <summary>Gets the diagnostics facade used by bootstrap code.</summary>
    public IFrameworkDiagnostics Diagnostics => _context.Diagnostics;

    /// <summary>Gets the current bootstrap state.</summary>
    public FrameworkBootState BootState => _bootController.BootState;

    /// <summary>Gets startup extensions compiled into this runtime instance.</summary>
    public IReadOnlyList<IFrameworkStartupExtension> StartupExtensions => _startupExtensions;

    /// <summary>Starts Core service registration, validation, and initialization.</summary>
    public Task BootAsync(CancellationToken cancellationToken = default)
    {
        return _bootController.BootAsync(cancellationToken);
    }

    /// <summary>Configures Godot-facing runtime adapters before Core boot registers services.</summary>
    public void ConfigureRuntimeAdapters(
        IResourceLoadAdapter? resourceLoadAdapter = null,
        ISceneKeyResolver? sceneKeyResolver = null,
        ISceneTransitionAdapter? sceneTransitionAdapter = null,
        IUiService? uiService = null,
        IResourceService? resourceService = null,
        IAudioService? audioService = null,
        IInputService? inputService = null,
        INetworkRequestService? networkRequestService = null,
        IDownloadService? downloadService = null,
        IRealtimeConnectionService? realtimeConnectionService = null,
        ICameraService? cameraService = null,
        ITimerService? timerService = null,
        IObjectPoolService? objectPoolService = null,
        IEntityRuntimeAdapter? entityRuntimeAdapter = null)
    {
        if (BootState != FrameworkBootState.NotBooted)
        {
            throw new InvalidOperationException("Runtime adapters must be configured before Core boot starts.");
        }

        if (resourceLoadAdapter is not null)
        {
            _resourceLoadAdapter = resourceLoadAdapter;
        }

        if (sceneKeyResolver is not null)
        {
            _sceneKeyResolver = sceneKeyResolver;
        }

        if (resourceService is not null)
        {
            _resourceService = resourceService;
        }

        if (sceneTransitionAdapter is not null)
        {
            _sceneTransitionAdapter = sceneTransitionAdapter;
        }

        if (uiService is not null)
        {
            _uiService = uiService;
        }

        if (audioService is not null)
        {
            _audioService = audioService;
        }

        if (inputService is not null)
        {
            _inputService = inputService;
        }

        if (networkRequestService is not null)
        {
            _networkRequestService = networkRequestService;
        }

        if (downloadService is not null)
        {
            _downloadService = downloadService;
        }

        if (realtimeConnectionService is not null)
        {
            _realtimeConnectionService = realtimeConnectionService;
        }

        if (cameraService is not null)
        {
            _cameraService = cameraService;
        }

        if (timerService is not null)
        {
            _timerService = timerService;
        }

        if (objectPoolService is not null)
        {
            _objectPoolService = objectPoolService;
        }

        if (entityRuntimeAdapter is not null)
        {
            _entityRuntimeAdapter = entityRuntimeAdapter;
        }
    }

    /// <summary>
    /// Configures the Core-owned persistence and localization implementations before boot.
    /// Project packages may select approved adapters, while the registered contracts remain Core-owned.
    /// </summary>
    public void ConfigureRuntimeDataServices(
        ISettingsService settingsService,
        ILocalizationService localizationService,
        ISaveService saveService,
        IConfigService? configService = null)
    {
        if (BootState != FrameworkBootState.NotBooted)
        {
            throw new InvalidOperationException("Runtime data services must be configured before Core boot starts.");
        }

        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        _saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
        if (configService is not null)
        {
            _configService = configService;
        }
    }

    /// <summary>Configures an optional plain-result observer for the selected input frame updater.</summary>
    public void ConfigureInputFrameResultObserver(Action<InputFrameUpdateResult> observer)
    {
        if (BootState != FrameworkBootState.NotBooted)
        {
            throw new InvalidOperationException("The input frame result observer must be configured before Core boot starts.");
        }

        _inputFrameResultObserver = observer ?? throw new ArgumentNullException(nameof(observer));
    }

    /// <summary>Runs optional startup-extension drivers after Core boot.</summary>
    public async Task RunPostBootRuntimeDriversAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (BootState != FrameworkBootState.Booted)
        {
            throw new InvalidOperationException("Post-boot runtime drivers require Core boot to complete first.");
        }

        foreach (var driver in _startupExtensions.OfType<IFrameworkPostBootRuntimeDriver>())
        {
            try
            {
                await driver.RunAfterBootAsync(_context, cancellationToken);
            }
            catch (Exception ex)
            {
                _context.Diagnostics.Error(
                    "gf.boot.post_boot_driver_failed",
                    $"Post-boot runtime driver {driver.DriverId} failed: {ex.GetType().Name}: {ex.Message}");
                throw;
            }
        }
    }

    /// <summary>Shuts down registered services without removing the Godot root node.</summary>
    public Task ShutdownFrameworkAsync(CancellationToken cancellationToken = default)
    {
        return _bootController.ShutdownFrameworkAsync(cancellationToken);
    }

    /// <summary>Advances timer clocks driven by Godot process callbacks.</summary>
    public async ValueTask TickProcessTimersAsync(
        TimeSpan delta,
        CancellationToken cancellationToken = default)
    {
        if (!CanDispatchRuntimeTimerTicks())
        {
            return;
        }

        _runtimeProfilerService.RecordFrame(delta);
        await _timerService.TickAsync(FrameworkClock.RealtimeUnscaled, delta, cancellationToken).ConfigureAwait(false);
        await _timerService.TickAsync(FrameworkClock.GameplayScaled, delta, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Updates the cached input snapshot once for an engine process frame.</summary>
    public InputFrameUpdateResult? UpdateInputFrame(long frameId)
    {
        if (BootState != FrameworkBootState.Booted || _inputFrameUpdater is null)
        {
            return null;
        }

        try
        {
            var result = _inputFrameUpdater.UpdateFrame(frameId);
            _lastInputSnapshotVersion = result.SnapshotVersion;
            _inputFrameUpdateExceptionReported = false;
            ObserveInputFrameResult(result);
            return result;
        }
        catch (Exception exception)
        {
            if (!_inputFrameUpdateExceptionReported)
            {
                _diagnosticsCompatibilityFacade.Warn(
                    "gf.input.frame.update_exception",
                    "The optional input frame updater threw " + exception.GetType().Name +
                    "; Core remains Booted and the previous input snapshot is preserved.");
                _inputFrameUpdateExceptionReported = true;
            }

            var rejected = InputFrameUpdateResult.Rejected(
                frameId,
                _lastInputSnapshotVersion,
                "gf.input.frame.update_exception",
                "Input frame update failed and preserved the previous snapshot.");
            ObserveInputFrameResult(rejected);
            return rejected;
        }
    }

    private void ObserveInputFrameResult(InputFrameUpdateResult result)
    {
        if (_inputFrameResultObserver is null)
        {
            return;
        }

        try
        {
            _inputFrameResultObserver(result);
            _inputFrameResultObserverExceptionReported = false;
        }
        catch (Exception exception)
        {
            if (_inputFrameResultObserverExceptionReported)
            {
                return;
            }

            _diagnosticsCompatibilityFacade.Warn(
                "gf.input.frame.result_observer_exception",
                "The optional input frame result observer threw " + exception.GetType().Name +
                "; input and Core runtime state remain usable.");
            _inputFrameResultObserverExceptionReported = true;
        }
    }

    /// <summary>Advances timer clocks driven by Godot physics callbacks.</summary>
    public ValueTask<TimerTickResult> TickPhysicsTimersAsync(
        TimeSpan delta,
        CancellationToken cancellationToken = default)
    {
        return CanDispatchRuntimeTimerTicks()
            ? _timerService.TickAsync(FrameworkClock.PhysicsScaled, delta, cancellationToken)
            : ValueTask.FromResult(NoDispatchTimerTick(FrameworkClock.PhysicsScaled, delta));
    }

    /// <summary>Attempts to resolve a service from the framework context.</summary>
    public bool TryGetService<T>([MaybeNullWhen(false)] out T service) where T : class
    {
        return _context.Services.TryGet(out service);
    }

    /// <summary>Resolves a required service from the framework context.</summary>
    public T GetService<T>() where T : class
    {
        return _context.Services.Get<T>();
    }

    private async Task BootCoreServicesAsync(CancellationToken cancellationToken)
    {
        RegisterRequiredCoreService<IDiagnosticsService>(_diagnosticsService);
        RegisterRequiredCoreService<IFrameworkDiagnostics>(_diagnosticsCompatibilityFacade);
        RegisterRequiredCoreService<IServiceRegistry>(_context.Services);
        RegisterRequiredCoreService<IFrameworkContext>(_context);
        RegisterRequiredCoreService<IEventBus>(_eventBus);
        RegisterOptionalCoreService<ISceneKeyResolver>(_sceneKeyResolver);
        RegisterOptionalCoreService<ISceneService>(_sceneService);
        RegisterRequiredCoreService<IConfigService>(_configService);
        RegisterRequiredCoreService<ISettingsService>(_settingsService);
        RegisterRequiredCoreService<ILocalizationService>(_localizationService);
        RegisterRequiredCoreService<ISaveService>(_saveService);
        RegisterRequiredCoreService<IVersionService>(_versionService);
        RegisterOptionalCoreAdapterSlot<INetworkRequestService>(_networkRequestService);
        RegisterOptionalCoreAdapterSlot<IDownloadService>(_downloadService);
        RegisterOptionalCoreAdapterSlot<IRealtimeConnectionService>(_realtimeConnectionService);
        RegisterOptionalCoreService<INetworkHealthService>(_networkHealthService);
        RegisterOptionalCoreAdapterSlot<IResourceLoadAdapter>(_resourceLoadAdapter);
        RegisterRequiredCoreService<IResourceService>(_resourceService);
        RegisterOptionalCoreAdapterSlot<IInputService>(_inputService);
        RegisterOptionalCoreAdapterSlot<ICameraService>(_cameraService);
        RegisterOptionalCoreAdapterSlot<ITimerService>(_timerService);
        RegisterRequiredCoreService<IRuntimeProfilerService>(_runtimeProfilerService);
        RegisterOptionalCoreAdapterSlot<IObjectPoolService>(_objectPoolService);
        RegisterOptionalCoreAdapterSlot<IEntityRuntimeAdapter>(_entityRuntimeAdapter);
        RegisterRequiredCoreService<IEntityService>(_entityService);
        RegisterRequiredCoreService<IActorService>(_actorService);
        if (_sceneTransitionAdapter is not null)
        {
            RegisterOptionalCoreAdapterSlot<ISceneTransitionAdapter>(_sceneTransitionAdapter);
        }

        RegisterOptionalCoreAdapterSlot<IUiService>(_uiService);
        RegisterOptionalCoreAdapterSlot<IAudioService>(_audioService);
        RegisterRequiredCoreService<IProcedureService>(_procedureService);

        await _context.Services.InitializeRequiredCoreAsync(_context, cancellationToken);

        foreach (var startupExtension in _startupExtensions)
        {
            RegisterStartupExtensionServices(startupExtension);
        }

        await _context.Services.InitializeRemainingAsync(
                _context,
                continueOnNonRequiredFailure: true,
                cancellationToken);
        _timerService = _context.Services.Get<ITimerService>();
        _objectPoolService = _context.Services.Get<IObjectPoolService>();
        _inputService = _context.Services.Get<IInputService>();
        _inputFrameUpdater = _inputService as IInputFrameUpdater;
        var extensionRegistration = _configureStartupProcedures?.Invoke(_procedureService);
        if (extensionRegistration is { Succeeded: false })
        {
            EmitStartupExtensionRegistrationFailure(extensionRegistration);
        }

        foreach (var startupExtension in _startupExtensions)
        {
            RegisterStartupExtension(startupExtension);
        }

        await _procedureService.StartAsync(cancellationToken);
        _timerTicksEnabled = true;
    }

    private async Task ShutdownCoreServicesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.Services.ShutdownAsync(_context.Diagnostics, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _timerTicksEnabled = false;
        }
    }

    private bool CanDispatchRuntimeTimerTicks()
    {
        return BootState == FrameworkBootState.Booted && _timerTicksEnabled;
    }

    private static TimerTickResult NoDispatchTimerTick(FrameworkClock clock, TimeSpan delta)
    {
        return new TimerTickResult(
            clock,
            delta,
            TimeSpan.Zero,
            dispatchCount: 0,
            activeTimerCount: 0,
            overdueTimerCount: 0,
            callbackBudgetExhausted: false);
    }

    private void RegisterRequiredCoreService<TService>(TService service) where TService : class
    {
        if (_context.Services.TryGet<TService>(out var registeredService))
        {
            EnsureRequiredCoreServiceRegistration(service, registeredService);
            return;
        }

        _context.Services.Register(
            service,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));
    }

    private void RegisterOptionalCoreService<TService>(TService service) where TService : class
    {
        if (_context.Services.TryGet<TService>(out _))
        {
            return;
        }

        _context.Services.Register(
            service,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false));
    }

    private void RegisterOptionalCoreAdapterSlot<TService>(TService service) where TService : class
    {
        if (_context.Services.TryGet<TService>(out _))
        {
            return;
        }

        _context.Services.Register(
            service,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
    }

    private void EnsureRequiredCoreServiceRegistration<TService>(
        TService expectedService,
        TService registeredService)
        where TService : class
    {
        var serviceType = typeof(TService);
        var descriptor = _context.Services.Descriptors.SingleOrDefault(
            descriptor => descriptor.ServiceType == serviceType);

        if (descriptor is not null &&
            ReferenceEquals(expectedService, registeredService) &&
            descriptor.Category == FrameworkPackageCategory.Core &&
            descriptor.RequiredForCoreBoot &&
            !descriptor.EditorOnly)
        {
            return;
        }

        var metadata = descriptor is null
            ? "descriptor=missing"
            : $"category={descriptor.Category}, requiredForCoreBoot={descriptor.RequiredForCoreBoot}, editorOnly={descriptor.EditorOnly}";
        var message =
            $"Required Core service {FormatType(serviceType)} was pre-registered with invalid bootstrap ownership or metadata: " +
            $"{metadata}, matchesRootOwnedInstance={ReferenceEquals(expectedService, registeredService)}.";

        _context.Diagnostics.Error("gf.boot.invalid_required_core_service", message);
        throw new InvalidOperationException(message);
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }

    private static IConfigService CreateDefaultConfigService()
    {
        return new ConfigService(new GeneratedConfigTablesLoader(new ConfigGeneratedTablesLoadOptions(FindProjectRootPathOrCurrentDirectory())));
    }

    private static IVersionService CreateDefaultVersionService()
    {
        return new VersionService(new FileVersionBuildInfoSource(FindProjectRootPathOrCurrentDirectory()));
    }

    private static string FindProjectRootPathOrCurrentDirectory()
    {
        foreach (var seed in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = Path.GetFullPath(seed);
            while (!string.IsNullOrWhiteSpace(current))
            {
                if (File.Exists(Path.Combine(current, "project" + ".g" + "odot")))
                {
                    return current;
                }

                current = Directory.GetParent(current)?.FullName ?? string.Empty;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    private void EmitStartupExtensionRegistrationFailure(
        FrameworkExtensionRegistrationResult result)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.DiagnosticCode ?? "gf.boot.extension_registration_failed",
            "Startup extension registration failed",
            result.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["extension_id"] = result.ExtensionId,
                ["related_ids"] = string.Join(",", result.RelatedIds)
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect startup extension",
                    "Inspect the Project Default or Optional startup extension registration result and verify that it only registers through Core contracts before Procedure startup.",
                    command: null,
                    documentPath: null)
            ],
            relatedAdrIds: ["ADR-0002", "ADR-0003", "ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-004", "TR-systems-index-021"]);
    }

    private void RegisterStartupExtension(IFrameworkStartupExtension startupExtension)
    {
        ArgumentNullException.ThrowIfNull(startupExtension);

        FrameworkExtensionRegistrationResult result;
        try
        {
            result = startupExtension.RegisterStartupProcedures(_procedureService);
        }
        catch (Exception ex)
        {
            EmitStartupExtensionRegistrationException(startupExtension, ex);
            return;
        }

        if (!result.Succeeded)
        {
            EmitStartupExtensionRegistrationFailure(result);
        }
    }

    private void RegisterStartupExtensionServices(IFrameworkStartupExtension startupExtension)
    {
        ArgumentNullException.ThrowIfNull(startupExtension);

        try
        {
            startupExtension.RegisterStartupServices(_context.Services);
        }
        catch (Exception ex)
        {
            EmitStartupExtensionRegistrationException(startupExtension, ex);
        }
    }

    private void EmitStartupExtensionRegistrationException(
        IFrameworkStartupExtension startupExtension,
        Exception exception)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.boot.extension_registration_exception",
            "Startup extension registration threw an exception",
            $"Startup extension {startupExtension.ExtensionId} failed during registration: {exception.GetType().Name}: {exception.Message}",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["extension_id"] = startupExtension.ExtensionId,
                ["category"] = startupExtension.Category.ToString(),
                ["exception_type"] = exception.GetType().Name
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect startup extension exception",
                    "Verify that the startup extension registers only through Core contracts and returns a diagnostic result instead of throwing.",
                    command: null,
                    documentPath: null)
            ],
            relatedAdrIds: ["ADR-0002", "ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-004", "TR-systems-index-021"]);
    }

    private sealed class FrameworkDiagnosticsCompatibilityFacade : IFrameworkDiagnostics
    {
        private readonly IFrameworkDiagnostics _diagnostics;

        public FrameworkDiagnosticsCompatibilityFacade(IFrameworkDiagnostics diagnostics)
        {
            _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        }

        public void Info(string code, string message)
        {
            _diagnostics.Info(code, message);
        }

        public void Warn(string code, string message)
        {
            _diagnostics.Warn(code, message);
        }

        public void Error(string code, string message)
        {
            _diagnostics.Error(code, message);
        }
    }
}
