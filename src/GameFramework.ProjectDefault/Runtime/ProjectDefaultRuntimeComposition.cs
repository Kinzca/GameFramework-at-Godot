using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Identifies a capability owned by the Project Default runtime composition.</summary>
public enum ProjectDefaultRuntimeCapability
{
    /// <summary>The existing default Procedure flow and startup settings state.</summary>
    Flow,

    /// <summary>The default UI adapter.</summary>
    Ui,

    /// <summary>The default audio service and playback adapter.</summary>
    Audio,

    /// <summary>The default input adapter.</summary>
    Input
}

/// <summary>Describes the selected implementation source for a Project Default capability.</summary>
public enum ProjectDefaultRuntimeSelection
{
    /// <summary>No usable Project Default implementation was selected.</summary>
    Unavailable,

    /// <summary>The Project Default factory selected an existing default implementation.</summary>
    ProjectDefault,

    /// <summary>An explicit non-Core replacement was already registered and was preserved.</summary>
    ExplicitReplacement
}

/// <summary>Describes wiring and lifecycle readiness without claiming runtime content consumption.</summary>
public enum ProjectDefaultRuntimeCapabilityState
{
    /// <summary>The capability has not completed lifecycle validation.</summary>
    Pending,

    /// <summary>The selected service descriptor reached Ready.</summary>
    Ready,

    /// <summary>The capability is unavailable or its selected service failed validation or initialization.</summary>
    Failed
}

/// <summary>Plain snapshot for one Project Default runtime capability.</summary>
public sealed record ProjectDefaultRuntimeCapabilityDescriptor
{
    internal ProjectDefaultRuntimeCapabilityDescriptor(
        ProjectDefaultRuntimeCapability capability,
        Type contractType)
    {
        Capability = capability;
        ContractType = contractType;
    }

    /// <summary>Gets the capability id.</summary>
    public ProjectDefaultRuntimeCapability Capability { get; }

    /// <summary>Gets the Core contract type used by the capability.</summary>
    public Type ContractType { get; }

    /// <summary>Gets the selected implementation source.</summary>
    public ProjectDefaultRuntimeSelection Selection { get; internal set; }

    /// <summary>Gets the wiring/lifecycle state.</summary>
    public ProjectDefaultRuntimeCapabilityState State { get; internal set; }

    /// <summary>Gets the selected implementation type name when available.</summary>
    public string? ImplementationTypeName { get; internal set; }

    /// <summary>Gets the stable failure code when the capability is unavailable.</summary>
    public string? DiagnosticCode { get; internal set; }

    /// <summary>Gets the sanitized capability status message.</summary>
    public string Message { get; internal set; } = "Project Default capability has not been composed.";
}

/// <summary>
/// Single Project Default composition entry for the existing Flow, UI, Audio, and Input implementations.
/// It selects adapters only during the Core extension-registration window.
/// </summary>
public sealed class ProjectDefaultRuntimeComposition : IFrameworkService
{
    private const string CapabilityRepairAction =
        "Install or repair the default adapter, or register an approved explicit replacement during extension composition.";

    /// <summary>Stable composition service name.</summary>
    public const string CompositionServiceName = "GF-PROJECT-DEFAULT-COMPOSITION";

    private readonly Func<IDefaultStartupSettingsState?> _flowFactory;
    private readonly Func<IUiService?> _uiFactory;
    private readonly Func<IAudioService?> _audioFactory;
    private readonly Func<IInputService?> _inputFactory;
    private readonly Func<IDefaultStartupSettingsState, bool> _flowValidator;
    private readonly Func<IUiService, bool> _uiValidator;
    private readonly Func<IAudioService, bool> _audioValidator;
    private readonly Func<IInputService, bool> _inputValidator;
    private readonly Dictionary<ProjectDefaultRuntimeCapability, ProjectDefaultRuntimeCapabilityDescriptor> _capabilities;
    private readonly Dictionary<ProjectDefaultRuntimeCapability, object> _projectDefaultInstances = [];
    private readonly HashSet<Type> _selectedContractTypes = [];
    private IServiceRegistry? _services;
    private bool _diagnosticsReporterRegistered;

    /// <summary>Creates an injectable Project Default composition for runtime wiring and deterministic tests.</summary>
    public ProjectDefaultRuntimeComposition(
        Func<IDefaultStartupSettingsState?> flowFactory,
        Func<IUiService?> uiFactory,
        Func<IAudioService?> audioFactory,
        Func<IInputService?> inputFactory,
        Func<IDefaultStartupSettingsState, bool>? flowValidator = null,
        Func<IUiService, bool>? uiValidator = null,
        Func<IAudioService, bool>? audioValidator = null,
        Func<IInputService, bool>? inputValidator = null)
    {
        _flowFactory = flowFactory ?? throw new ArgumentNullException(nameof(flowFactory));
        _uiFactory = uiFactory ?? throw new ArgumentNullException(nameof(uiFactory));
        _audioFactory = audioFactory ?? throw new ArgumentNullException(nameof(audioFactory));
        _inputFactory = inputFactory ?? throw new ArgumentNullException(nameof(inputFactory));
        _flowValidator = flowValidator ?? (_ => true);
        _uiValidator = uiValidator ?? (_ => true);
        _audioValidator = audioValidator ?? (_ => true);
        _inputValidator = inputValidator ?? (_ => true);
        _capabilities = new Dictionary<ProjectDefaultRuntimeCapability, ProjectDefaultRuntimeCapabilityDescriptor>
        {
            [ProjectDefaultRuntimeCapability.Flow] = NewDescriptor<IDefaultStartupSettingsState>(ProjectDefaultRuntimeCapability.Flow),
            [ProjectDefaultRuntimeCapability.Ui] = NewDescriptor<IUiService>(ProjectDefaultRuntimeCapability.Ui),
            [ProjectDefaultRuntimeCapability.Audio] = NewDescriptor<IAudioService>(ProjectDefaultRuntimeCapability.Audio),
            [ProjectDefaultRuntimeCapability.Input] = NewDescriptor<IInputService>(ProjectDefaultRuntimeCapability.Input)
        };
    }

    /// <inheritdoc />
    public string ServiceName => CompositionServiceName;

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices =>
        _selectedContractTypes.OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();

    /// <summary>Gets how many successful composition-window invocations occurred.</summary>
    public int CompositionInvocationCount { get; private set; }

    /// <summary>Gets whether all four wiring descriptors reached Ready.</summary>
    public bool IsReady => _capabilities.Values.All(capability => capability.State == ProjectDefaultRuntimeCapabilityState.Ready);

    /// <summary>Gets a deterministic snapshot containing only Flow, UI, Audio, and Input.</summary>
    public IReadOnlyList<ProjectDefaultRuntimeCapabilityDescriptor> Capabilities =>
        _capabilities.Values.OrderBy(capability => capability.Capability).ToArray();

    /// <summary>
    /// Selects and registers default implementations. Required Core services must already be Ready.
    /// An explicit non-Core replacement is preserved instead of being overwritten.
    /// </summary>
    public void Compose(IServiceRegistry services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (CompositionInvocationCount != 0)
        {
            return;
        }

        var requiredCore = services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot).ToArray();
        if (requiredCore.Length == 0 || requiredCore.Any(descriptor => descriptor.State != ServiceLifecycleState.Ready))
        {
            throw new InvalidOperationException(
                "Project Default composition requires the Required Core dependency closure to be Ready.");
        }

        _services = services;
        Select(ProjectDefaultRuntimeCapability.Flow, services, _flowFactory, _flowValidator, replaceableAdapterSlot: true);
        Select(ProjectDefaultRuntimeCapability.Ui, services, _uiFactory, _uiValidator, replaceableAdapterSlot: true);
        Select(ProjectDefaultRuntimeCapability.Audio, services, _audioFactory, _audioValidator, replaceableAdapterSlot: true);
        Select(ProjectDefaultRuntimeCapability.Input, services, _inputFactory, _inputValidator, replaceableAdapterSlot: true);

        services.Register(
            this,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false));
        CompositionInvocationCount++;
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var services = _services ?? context.Services;

        foreach (var capability in _capabilities.Values)
        {
            if (capability.DiagnosticCode is not null)
            {
                EmitUnavailable(context, capability);
                continue;
            }

            var selected = services.Descriptors.SingleOrDefault(descriptor => descriptor.ServiceType == capability.ContractType);
            if (selected is null || selected.Category == FrameworkPackageCategory.Core)
            {
                Fail(
                    capability,
                    "gf.project_default.composition.fallback_selected",
                    "No Project Default or explicit replacement implementation was selected; the Core fallback is not Project Default readiness.");
                EmitUnavailable(context, capability);
                continue;
            }

            if (!IsLegalReplacementDescriptor(selected))
            {
                Fail(
                    capability,
                    "gf.project_default.composition.illegal_replacement",
                    "Selected implementation metadata is not legal for a replaceable runtime capability.");
                EmitUnavailable(context, capability);
                continue;
            }

            if (selected.State != ServiceLifecycleState.Ready)
            {
                Fail(
                    capability,
                    "gf.project_default.composition.lifecycle_not_ready",
                    $"Selected implementation did not reach Ready (state={selected.State}).");
                EmitUnavailable(context, capability);
                continue;
            }

            if (!ValidateSelectedImplementation(services, capability))
            {
                EmitUnavailable(context, capability);
                continue;
            }

            capability.State = ProjectDefaultRuntimeCapabilityState.Ready;
            capability.ImplementationTypeName = selected.ImplementationType.FullName;
            capability.Message = "Project Default wiring and service lifecycle are Ready; runtime content consumption is verified by later stories.";
        }

        if (!_diagnosticsReporterRegistered &&
            context.Services.TryGet<IDiagnosticsService>(out var diagnostics))
        {
            diagnostics.RegisterReporter(new ProjectDefaultRuntimeDiagnosticsReporter(services));
            _diagnosticsReporterRegistered = true;
        }

        return Task.CompletedTask;
    }

    private bool ValidateSelectedImplementation(
        IServiceRegistry services,
        ProjectDefaultRuntimeCapabilityDescriptor capability)
    {
        return capability.Capability switch
        {
            ProjectDefaultRuntimeCapability.Flow =>
                ValidateSelected(services, _flowValidator, capability),
            ProjectDefaultRuntimeCapability.Ui =>
                ValidateSelected(services, _uiValidator, capability),
            ProjectDefaultRuntimeCapability.Audio =>
                ValidateSelected(services, _audioValidator, capability),
            ProjectDefaultRuntimeCapability.Input =>
                ValidateSelected(services, _inputValidator, capability),
            _ => false
        };
    }

    private bool ValidateSelected<TService>(
        IServiceRegistry services,
        Func<TService, bool> validator,
        ProjectDefaultRuntimeCapabilityDescriptor capability)
        where TService : class
    {
        if (!services.TryGet<TService>(out var selected))
        {
            Fail(
                capability,
                "gf.project_default.composition.selected_instance_missing",
                "The selected service descriptor has no matching runtime instance.");
            return false;
        }

        if (!_projectDefaultInstances.TryGetValue(capability.Capability, out var projectDefaultInstance) ||
            !ReferenceEquals(projectDefaultInstance, selected))
        {
            capability.Selection = ProjectDefaultRuntimeSelection.ExplicitReplacement;
            return true;
        }

        try
        {
            if (validator(selected))
            {
                return true;
            }

            Fail(
                capability,
                "gf.project_default.composition.selected_validation_failed",
                "The selected runtime implementation failed final wiring validation.");
        }
        catch (Exception ex)
        {
            Fail(
                capability,
                "gf.project_default.composition.selected_validation_exception",
                $"Selected runtime implementation validation threw {ex.GetType().Name}.");
        }

        return false;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private void Select<TService>(
        ProjectDefaultRuntimeCapability capabilityId,
        IServiceRegistry services,
        Func<TService?> factory,
        Func<TService, bool> validator,
        bool replaceableAdapterSlot)
        where TService : class
    {
        var capability = _capabilities[capabilityId];
        var existing = services.Descriptors.SingleOrDefault(descriptor => descriptor.ServiceType == typeof(TService));
        if (existing is not null && existing.Category != FrameworkPackageCategory.Core)
        {
            if (!IsLegalReplacementDescriptor(existing) ||
                !services.TryGet<TService>(out _))
            {
                Fail(
                    capability,
                    "gf.project_default.composition.illegal_replacement",
                    "The pre-registered implementation is not a legal runtime replacement.");
                return;
            }

            capability.Selection = ProjectDefaultRuntimeSelection.ExplicitReplacement;
            capability.ImplementationTypeName = existing.ImplementationType.FullName;
            capability.Message = "A legal explicit replacement was preserved.";
            _selectedContractTypes.Add(typeof(TService));
            return;
        }

        TService? service;
        try
        {
            service = factory();
        }
        catch (Exception ex)
        {
            Fail(
                capability,
                "gf.project_default.composition.factory_exception",
                $"Project Default factory threw {ex.GetType().Name}; the Core fallback was not accepted as Project Default readiness.");
            return;
        }

        if (service is null)
        {
            Fail(
                capability,
                "gf.project_default.composition.factory_null",
                "Project Default factory returned no implementation; the Core fallback was not accepted as Project Default readiness.");
            return;
        }

        bool valid;
        try
        {
            valid = validator(service);
        }
        catch (Exception ex)
        {
            Fail(
                capability,
                "gf.project_default.composition.validation_exception",
                $"Project Default prevalidation threw {ex.GetType().Name}.");
            return;
        }

        if (!valid)
        {
            Fail(
                capability,
                "gf.project_default.composition.validation_failed",
                "Project Default implementation failed wiring prevalidation.");
            return;
        }

        try
        {
            services.Register<TService>(
                service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot));
            capability.Selection = ProjectDefaultRuntimeSelection.ProjectDefault;
            capability.ImplementationTypeName = service.GetType().FullName;
            capability.Message = "Project Default implementation selected; lifecycle validation is pending.";
            _projectDefaultInstances[capabilityId] = service;
            _selectedContractTypes.Add(typeof(TService));
        }
        catch (Exception ex)
        {
            Fail(
                capability,
                "gf.project_default.composition.registration_failed",
                $"Project Default implementation registration failed with {ex.GetType().Name}.");
        }
    }

    private static bool IsLegalReplacementDescriptor(ServiceDescriptor descriptor)
    {
        return descriptor.Category != FrameworkPackageCategory.Core &&
            !descriptor.RequiredForCoreBoot &&
            descriptor.ReplaceableAdapterSlot &&
            !descriptor.EditorOnly;
    }

    private static ProjectDefaultRuntimeCapabilityDescriptor NewDescriptor<TService>(
        ProjectDefaultRuntimeCapability capability)
        where TService : class
    {
        return new ProjectDefaultRuntimeCapabilityDescriptor(capability, typeof(TService));
    }

    private static void Fail(
        ProjectDefaultRuntimeCapabilityDescriptor capability,
        string diagnosticCode,
        string message)
    {
        capability.Selection = ProjectDefaultRuntimeSelection.Unavailable;
        capability.State = ProjectDefaultRuntimeCapabilityState.Failed;
        capability.DiagnosticCode = diagnosticCode;
        capability.Message = message;
    }

    private static void EmitUnavailable(
        IFrameworkContext context,
        ProjectDefaultRuntimeCapabilityDescriptor capability)
    {
        if (!context.Services.TryGet<IDiagnosticsService>(out var diagnostics))
        {
            context.Diagnostics.Warn(capability.DiagnosticCode!, capability.Message);
            return;
        }

        diagnostics.Emit(new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Warning,
            capability.DiagnosticCode!,
            "GF-PROJECT-DEFAULT",
            "Project Default capability is not Ready",
            capability.Message,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect Project Default composition",
                    CapabilityRepairAction,
                    documentPath: "ccgs-data/production/epics/gf-project-default-runtime-wiring-closure/story-001-project-default-runtime-composition-and-adapter-selection.md")
            ],
            context: new Dictionary<string, string>
            {
                ["owner"] = "GF-PROJECT-DEFAULT",
                ["expected"] = "Selected Project Default capability lifecycle is Ready.",
                ["actual"] = $"selection={capability.Selection}; state={capability.State}",
                ["nextAction"] = CapabilityRepairAction,
                ["scope"] = ProjectDefaultDiagnosticBlockerScope.ProjectDefaultPath.ToString(),
                ["capability"] = capability.Capability.ToString(),
                ["contract_type"] = capability.ContractType.FullName ?? capability.ContractType.Name,
                ["selection"] = capability.Selection.ToString()
            },
            relatedAdrIds: ["ADR-0002", "ADR-0003", "ADR-0009", "ADR-0011"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer));
    }
}
