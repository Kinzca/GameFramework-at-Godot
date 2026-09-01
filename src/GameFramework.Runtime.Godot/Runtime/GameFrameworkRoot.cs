using System.Diagnostics.CodeAnalysis;
using Godot;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Mandatory runtime entry point for the reusable framework core.
/// </summary>
public partial class GameFrameworkRoot : Node
{
    /// <summary>Project setting that enables automatic Project Default startup-extension discovery.</summary>
    public const string ProjectDefaultEnabledSetting = "game_framework/project_default_enabled";

    /// <summary>Environment override that starts the reusable template without Project Default extensions.</summary>
    public const string CoreOnlyEnvironmentVariable = "GF_CORE_ONLY";

    /// <summary>Command-line override that starts the reusable template without Project Default extensions.</summary>
    public const string CoreOnlyCommandLineArgument = "--gf-core-only";

    private readonly FrameworkRootRuntime _runtime;
    private Task? _runtimeBootTask;
    private bool _processTimerTickInFlight;
    private bool _physicsTimerTickInFlight;
    private bool _invalidProcessDeltaWarned;
    private bool _invalidPhysicsDeltaWarned;
    private long _processFrameId;

    /// <summary>Creates the framework root with the default Core runtime.</summary>
    public GameFrameworkRoot()
        : this(new FrameworkRootRuntime(CreateStartupExtensions()))
    {
    }

    /// <summary>Creates the framework root with an explicit context for tests and future setup tooling.</summary>
    public GameFrameworkRoot(IFrameworkContext context)
        : this(new FrameworkRootRuntime(context))
    {
    }

    /// <summary>Creates the framework root with explicit startup extensions for default or optional packages.</summary>
    public GameFrameworkRoot(
        IFrameworkContext context,
        IEnumerable<IFrameworkStartupExtension> startupExtensions)
        : this(new FrameworkRootRuntime(context, startupExtensions: startupExtensions))
    {
    }

    private GameFrameworkRoot(FrameworkRootRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    }

    private static IReadOnlyList<IFrameworkStartupExtension> CreateStartupExtensions()
    {
        var projectDefaultEnabled = ProjectSettings
            .GetSetting(ProjectDefaultEnabledSetting, false)
            .AsBool();
        var coreOnlyOverride = OS.GetEnvironment(CoreOnlyEnvironmentVariable);
        if (string.Equals(coreOnlyOverride, "1", StringComparison.Ordinal) ||
            string.Equals(coreOnlyOverride, "true", StringComparison.OrdinalIgnoreCase) ||
            OS.GetCmdlineUserArgs().Contains(CoreOnlyCommandLineArgument, StringComparer.Ordinal))
        {
            projectDefaultEnabled = false;
        }

        return FrameworkStartupExtensionDiscovery.Discover(type =>
            ShouldInstantiateStartupExtension(type, projectDefaultEnabled));
    }

    /// <summary>Checks package metadata before a discovered startup extension is instantiated.</summary>
    public static bool ShouldInstantiateStartupExtension(Type extensionType, bool projectDefaultEnabled)
    {
        ArgumentNullException.ThrowIfNull(extensionType);
        if (projectDefaultEnabled)
        {
            return true;
        }

        return FrameworkStartupExtensionDiscovery.TryGetDeclaredCategory(extensionType, out var category) &&
               category != FrameworkPackageCategory.ProjectDefault;
    }

    /// <summary>Selects discovered extensions for the configured Core-only or Project Default startup mode.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> SelectStartupExtensions(
        IEnumerable<IFrameworkStartupExtension> extensions,
        bool projectDefaultEnabled)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        return extensions
            .Where(extension => projectDefaultEnabled || extension.Category != FrameworkPackageCategory.ProjectDefault)
            .ToArray();
    }

    /// <summary>Gets the active root instance for bootstrap and diagnostics convenience.</summary>
    public static GameFrameworkRoot? Instance { get; private set; }

    /// <summary>Gets the framework context owned by this root.</summary>
    public IFrameworkContext Context => _runtime.Context;

    /// <summary>Gets the diagnostics facade used by bootstrap code.</summary>
    public IFrameworkDiagnostics Diagnostics => _runtime.Diagnostics;

    /// <summary>Gets the current bootstrap state.</summary>
    public FrameworkBootState BootState => _runtime.BootState;

    /// <summary>Gets the boot task started by the Godot runtime entry point.</summary>
    public Task RuntimeBootTask => _runtimeBootTask ?? Task.CompletedTask;

    /// <inheritdoc />
    public override void _Ready()
    {
        if (Instance is not null && !ReferenceEquals(Instance, this))
        {
            Diagnostics.Warn(
                "gf.boot.duplicate_root",
                "A GameFrameworkRoot instance is already active; the duplicate root will not start another framework boot.");
            _runtimeBootTask = Task.CompletedTask;
            return;
        }

        Instance = this;
        ConfigurePauseSafeProcessing();
        ConfigureGodotRuntimeAdapters();
        _runtimeBootTask ??= BootRuntimeEntryAsync();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        _processFrameId++;
        _runtime.UpdateInputFrame(_processFrameId);

        if (_processTimerTickInFlight ||
            !TryCreateTimerTickDelta(delta, "process", ref _invalidProcessDeltaWarned, out var tickDelta))
        {
            return;
        }

        _processTimerTickInFlight = true;
        _ = CompleteProcessTimerTickAsync(tickDelta);
    }

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (_physicsTimerTickInFlight ||
            !TryCreateTimerTickDelta(delta, "physics", ref _invalidPhysicsDeltaWarned, out var tickDelta))
        {
            return;
        }

        _physicsTimerTickInFlight = true;
        _ = CompletePhysicsTimerTickAsync(tickDelta);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (!ReferenceEquals(Instance, this))
        {
            return;
        }

        try
        {
            ShutdownFrameworkAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Diagnostics.Error(
                "gf.boot.exit_tree_shutdown_failed",
                $"GameFrameworkRoot failed to shut down during _ExitTree: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Instance = null;
        }
    }

    /// <summary>Starts the framework bootstrap contract surface.</summary>
    public Task BootAsync(CancellationToken cancellationToken = default)
    {
        return _runtime.BootAsync(cancellationToken);
    }

    private async Task BootRuntimeEntryAsync(CancellationToken cancellationToken = default)
    {
        await BootAsync(cancellationToken);
        await _runtime.RunPostBootRuntimeDriversAsync(cancellationToken);
    }

    private void ConfigurePauseSafeProcessing()
    {
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        SetPhysicsProcess(true);
    }

    private void ConfigureGodotRuntimeAdapters()
    {
        var tree = GetTree();
        if (tree is null)
        {
            Diagnostics.Warn(
                "gf.boot.godot_tree_unavailable",
                "GameFrameworkRoot could not configure Godot runtime adapters because SceneTree is unavailable.");
            return;
        }

        _runtime.ConfigureRuntimeAdapters(
            resourceLoadAdapter: new GodotResourceLoadAdapter(),
            sceneTransitionAdapter: new GodotSceneTransitionAdapter(tree));

        foreach (var configurator in _runtime.StartupExtensions.OfType<IFrameworkGodotRuntimeAdapterConfigurator>())
        {
            configurator.ConfigureGodotRuntimeAdapters(this, _runtime);
        }
    }

    private async Task CompleteProcessTimerTickAsync(TimeSpan delta)
    {
        try
        {
            await _runtime.TickProcessTimersAsync(delta);
        }
        catch (Exception ex)
        {
            Diagnostics.Error(
                "gf.timer.process_tick_failed",
                $"GameFrameworkRoot process timer tick failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _processTimerTickInFlight = false;
        }
    }

    private async Task CompletePhysicsTimerTickAsync(TimeSpan delta)
    {
        try
        {
            await _runtime.TickPhysicsTimersAsync(delta);
        }
        catch (Exception ex)
        {
            Diagnostics.Error(
                "gf.timer.physics_tick_failed",
                $"GameFrameworkRoot physics timer tick failed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _physicsTimerTickInFlight = false;
        }
    }

    private bool TryCreateTimerTickDelta(
        double delta,
        string callbackName,
        ref bool warningEmitted,
        out TimeSpan tickDelta)
    {
        tickDelta = TimeSpan.Zero;
        if (!double.IsFinite(delta) || delta < 0d)
        {
            if (!warningEmitted)
            {
                Diagnostics.Warn(
                    "gf.timer.invalid_godot_delta",
                    $"GameFrameworkRoot ignored an invalid Godot {callbackName} delta: {delta}.");
                warningEmitted = true;
            }

            return false;
        }

        tickDelta = TimeSpan.FromSeconds(delta);
        return true;
    }

    /// <summary>Shuts down framework services without removing the root node.</summary>
    public Task ShutdownFrameworkAsync(CancellationToken cancellationToken = default)
    {
        return _runtime.ShutdownFrameworkAsync(cancellationToken);
    }

    /// <summary>Attempts to resolve a service from the framework context.</summary>
    public bool TryGetService<T>([MaybeNullWhen(false)] out T service) where T : class
    {
        return _runtime.TryGetService(out service);
    }

    /// <summary>Resolves a required service from the framework context.</summary>
    public T GetService<T>() where T : class
    {
        return _runtime.GetService<T>();
    }

    /// <summary>Captures a sanitized plain-value snapshot for headless runtime smoke evidence.</summary>
    public FrameworkRuntimeProbeSnapshot CaptureRuntimeProbeSnapshot()
    {
        var descriptors = Context.Services.Descriptors;
        var procedureAvailable = TryGetService<IProcedureService>(out var procedure);
        var configAvailable = TryGetService<IConfigService>(out var config);
        var resourceAvailable = TryGetService<IResourceService>(out _);
        var uiAvailable = TryGetService<IUiService>(out _);
        var diagnostics = TryGetService<IDiagnosticsService>(out var diagnosticsService)
            ? diagnosticsService!.Recent().TakeLast(12).ToArray()
            : [];

        return new FrameworkRuntimeProbeSnapshot(
            RootInstantiated: ReferenceEquals(Instance, this),
            BootState: BootState.ToString(),
            ServiceDescriptorCount: descriptors.Count,
            RequiredCoreServiceDescriptorCount: descriptors.Count(descriptor => descriptor.RequiredForCoreBoot),
            ProjectDefaultServiceDescriptorCount: descriptors.Count(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            ProcedureServiceAvailable: procedureAvailable,
            CurrentProcedureId: procedureAvailable ? procedure!.CurrentProcedureId : string.Empty,
            ProjectDefaultProcedureCount: procedureAvailable
                ? procedure!.Procedures.Count(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault)
                : 0,
            ConfigServiceAvailable: configAvailable,
            ConfigLoaded: configAvailable && config!.IsLoaded,
            ResourceServiceAvailable: resourceAvailable,
            UiServiceAvailable: uiAvailable,
            RecentDiagnosticCodes: JoinDiagnosticValues(diagnostics, static record => record.Code),
            RecentDiagnosticStages: JoinDiagnosticContextValues(diagnostics, "stage"),
            RecentDiagnosticRoutes: JoinDiagnosticContextValues(diagnostics, "route"),
            RecentDiagnosticVisualPaths: JoinDiagnosticContextValues(diagnostics, "visual_path"));
    }

    /// <summary>Captures a deterministic key/value probe line for Godot headless script output.</summary>
    public string CaptureRuntimeProbeLine()
    {
        return CaptureRuntimeProbeSnapshot().ToEvidenceLine();
    }

    private static string JoinDiagnosticValues(
        IReadOnlyList<FrameworkDiagnosticRecord> diagnostics,
        Func<FrameworkDiagnosticRecord, string> selector)
    {
        return JoinDistinct(diagnostics.Select(selector));
    }

    private static string JoinDiagnosticContextValues(
        IReadOnlyList<FrameworkDiagnosticRecord> diagnostics,
        string key)
    {
        return JoinDistinct(diagnostics
            .Select(record => record.Context.TryGetValue(key, out var value) ? value : string.Empty));
    }

    private static string JoinDistinct(IEnumerable<string> values)
    {
        var stableValues = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return stableValues.Length == 0 ? string.Empty : string.Join(",", stableValues);
    }
}
