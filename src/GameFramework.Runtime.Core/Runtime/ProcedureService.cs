namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned Procedure/FSM service for registration and startup selection.
/// </summary>
public sealed class ProcedureService : IProcedureService
{
    private readonly object _sync = new();
    private readonly Dictionary<string, ProcedureRegistration> _registrations = new(StringComparer.Ordinal);
    private readonly IProcedure _idleProcedure;
    private IFrameworkContext? _context;
    private ProcedureTransitionState _transitionState = ProcedureTransitionState.None;

    /// <summary>Creates a Procedure service with the built-in idle fallback.</summary>
    public ProcedureService()
        : this(configuredStartProcedureId: null)
    {
    }

    /// <summary>Creates a Procedure service with an optional configured startup Procedure id.</summary>
    public ProcedureService(string? configuredStartProcedureId, IProcedure? idleProcedure = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredStartProcedureId))
        {
            ConfiguredStartProcedureId = ProcedureDescriptor.RequireProcedureId(configuredStartProcedureId);
        }

        _idleProcedure = idleProcedure ?? new FrameworkIdleProcedure();
    }

    /// <inheritdoc />
    public string ServiceName => "GF-PROCEDURE";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus), typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public string CurrentProcedureId { get; private set; } = "";

    /// <summary>Gets the configured startup Procedure id, if a Project Default layer provides one.</summary>
    public string? ConfiguredStartProcedureId { get; private set; }

    /// <inheritdoc />
    public ProcedureServiceState State { get; private set; } = ProcedureServiceState.NotInitialized;

    /// <inheritdoc />
    public IReadOnlyList<ProcedureDescriptor> Procedures
    {
        get
        {
            lock (_sync)
            {
                return _registrations.Values
                    .Select(registration => registration.Descriptor)
                    .ToArray();
            }
        }
    }

    /// <summary>Configures the startup Procedure before the service starts.</summary>
    public void ConfigureStartProcedure(string procedureId)
    {
        var validatedProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);

        lock (_sync)
        {
            EnsureCanChangeRegistration();
            ConfiguredStartProcedureId = validatedProcedureId;
        }
    }

    /// <inheritdoc />
    public void RegisterProcedure(ProcedureDescriptor descriptor, IProcedure procedure)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(procedure);

        if (!string.Equals(descriptor.ProcedureId, procedure.ProcedureId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Procedure descriptor id {descriptor.ProcedureId} does not match implementation id {procedure.ProcedureId}.");
        }

        ValidatePackageBoundary(descriptor);

        var capturedDescriptor = new ProcedureDescriptor(
            descriptor.ProcedureId,
            procedure.GetType(),
            descriptor.Category,
            descriptor.RequiredForCoreBoot,
            descriptor.RequiredServices,
            descriptor.OptionalServices);

        lock (_sync)
        {
            EnsureCanChangeRegistration();

            if (_registrations.ContainsKey(capturedDescriptor.ProcedureId))
            {
                throw new InvalidOperationException(
                    $"Procedure id is already registered: {capturedDescriptor.ProcedureId}");
            }

            _registrations.Add(capturedDescriptor.ProcedureId, new ProcedureRegistration(capturedDescriptor, procedure));
        }
    }

    /// <summary>Attempts to resolve a registered Procedure instance by stable id.</summary>
    public bool TryGetProcedure(string procedureId, out IProcedure? procedure)
    {
        var validatedProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);

        lock (_sync)
        {
            if (_registrations.TryGetValue(validatedProcedureId, out var registration))
            {
                procedure = registration.Procedure;
                return true;
            }
        }

        procedure = null;
        return false;
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            if (State is not ProcedureServiceState.NotInitialized and not ProcedureServiceState.ShutDown)
            {
                throw new InvalidOperationException($"Procedure service cannot initialize from state {State}.");
            }

            _context = context;
            RegisterIdleProcedureIfMissing();
            State = ProcedureServiceState.Ready;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IFrameworkContext context;
        StartupSelection selection;

        lock (_sync)
        {
            context = RequireStartupContext();
            selection = SelectStartupProcedure(context);
        }

        var target = selection.Target;

        if (selection.Diagnostics is { } diagnostic)
        {
            Emit(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                diagnostic.Code,
                diagnostic.Title,
                diagnostic.Message,
                blocksBoot: false,
                diagnostic.ProcedureId);
        }

        var result = await ChangeToAsync(
                target.Descriptor.ProcedureId,
                new ProcedureTransitionOptions(reason: "startup"),
                cancellationToken)
            .ConfigureAwait(false);

        if (result.Succeeded)
        {
            return;
        }

        if (result.DiagnosticCode is not "gf.procedure.transition_busy" and not "gf.procedure.same_rejected")
        {
            Emit(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.procedure.start_failed",
                "Startup Procedure transition failed",
                result.Message,
                blocksBoot: true,
                target.Descriptor.ProcedureId);
        }

        throw new InvalidOperationException($"Startup Procedure transition failed: {result.Message}");
    }

    /// <inheritdoc />
    public Task<ProcedureTransitionResult> ChangeToAsync(string procedureId, CancellationToken cancellationToken)
    {
        return ChangeToAsync(procedureId, ProcedureTransitionOptions.Default, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ProcedureTransitionResult> ChangeToAsync(
        string procedureId,
        ProcedureTransitionOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validatedProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);
        var effectiveOptions = options ?? ProcedureTransitionOptions.Default;

        IFrameworkContext context;
        ProcedureRegistration? current = null;
        ProcedureRegistration? target = null;
        ProcedureTransitionResult? rejected = null;
        ProcedureTransitionState rejectionPhase;
        string? fromProcedureId;

        lock (_sync)
        {
            context = RequireTransitionContext();
            fromProcedureId = string.IsNullOrWhiteSpace(CurrentProcedureId) ? null : CurrentProcedureId;
            rejectionPhase = _transitionState;

            if (State == ProcedureServiceState.Transitioning)
            {
                rejected = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.transition_busy",
                    $"Procedure transition to {validatedProcedureId} was rejected because another transition is running.");
            }
            else if (State != ProcedureServiceState.Ready)
            {
                rejected = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.transition_unavailable",
                    $"Procedure transition to {validatedProcedureId} was rejected because service state is {State}.");
            }
            else if (!_registrations.TryGetValue(validatedProcedureId, out target))
            {
                rejected = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.target_missing",
                    $"Procedure transition target is not registered: {validatedProcedureId}.");
            }
            else if (string.Equals(fromProcedureId, validatedProcedureId, StringComparison.Ordinal) &&
                !effectiveOptions.AllowSameProcedureRestart)
            {
                rejected = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.same_rejected",
                    $"Procedure {validatedProcedureId} is already active and restart was not requested.");
            }
            else
            {
                if (fromProcedureId is not null &&
                    !_registrations.TryGetValue(fromProcedureId, out current))
                {
                    rejected = CreateResult(
                        succeeded: false,
                        fromProcedureId,
                        validatedProcedureId,
                        "gf.procedure.current_missing",
                        $"Current Procedure is not registered: {fromProcedureId}.");
                    State = ProcedureServiceState.Failed;
                    _transitionState = ProcedureTransitionState.Failed;
                }
                else
                {
                    State = ProcedureServiceState.Transitioning;
                    _transitionState = current is null
                        ? ProcedureTransitionState.ValidatingEnter
                        : ProcedureTransitionState.ValidatingExit;
                    rejectionPhase = _transitionState;
                }
            }
        }

        if (rejected is not null)
        {
            EmitTransitionDiagnostic(
                context.Diagnostics,
                rejected.DiagnosticCode == "gf.procedure.transition_busy" ||
                    rejected.DiagnosticCode == "gf.procedure.same_rejected"
                    ? FrameworkDiagnosticSeverity.Warning
                    : FrameworkDiagnosticSeverity.Error,
                rejected.DiagnosticCode,
                "Procedure transition rejected",
                rejected.Message,
                fromProcedureId,
                validatedProcedureId,
                rejectionPhase,
                effectiveOptions.Reason);
            return rejected;
        }

        var transition = new ProcedureTransitionContext(fromProcedureId, validatedProcedureId, effectiveOptions.Reason);

        if (current is not null)
        {
            SetTransitionState(ProcedureTransitionState.ValidatingExit);
            bool canExit;
            try
            {
                canExit = await current.Procedure.CanExitAsync(context, transition, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                SetReadyAfterRejectedTransition();
                var result = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.exit_validation_failed",
                    $"Current Procedure {fromProcedureId} failed during exit validation.");
                EmitTransitionDiagnostic(
                    context.Diagnostics,
                    FrameworkDiagnosticSeverity.Error,
                    result.DiagnosticCode,
                    "Procedure exit validation failed",
                    result.Message,
                    fromProcedureId,
                    validatedProcedureId,
                    ProcedureTransitionState.ValidatingExit,
                    effectiveOptions.Reason,
                    ex);
                return result;
            }

            if (!canExit)
            {
                SetReadyAfterRejectedTransition();
                var result = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.exit_rejected",
                    $"Current Procedure {fromProcedureId} rejected exit.");
                EmitTransitionDiagnostic(
                    context.Diagnostics,
                    FrameworkDiagnosticSeverity.Warning,
                    result.DiagnosticCode,
                    "Procedure exit rejected",
                    result.Message,
                    fromProcedureId,
                    validatedProcedureId,
                    ProcedureTransitionState.ValidatingExit,
                    effectiveOptions.Reason);
                return result;
            }

            SetTransitionState(ProcedureTransitionState.ExitingCurrent);
            try
            {
                await current.Procedure.ExitAsync(context, transition, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                SetFailedTransition();
                var result = CreateResult(
                    succeeded: false,
                    fromProcedureId,
                    validatedProcedureId,
                    "gf.procedure.exit_failed",
                    $"Current Procedure {fromProcedureId} failed during exit.");
                EmitTransitionDiagnostic(
                    context.Diagnostics,
                    FrameworkDiagnosticSeverity.Error,
                    result.DiagnosticCode,
                    "Procedure exit failed",
                    result.Message,
                    fromProcedureId,
                    validatedProcedureId,
                    ProcedureTransitionState.ExitingCurrent,
                    effectiveOptions.Reason,
                    ex);
                return result;
            }

            ClearCurrentProcedure(fromProcedureId);
        }

        SetTransitionState(ProcedureTransitionState.ValidatingEnter);
        bool canEnter;
        try
        {
            canEnter = await target!.Procedure.CanEnterAsync(context, transition, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SetFailedTransition();
            var result = CreateResult(
                succeeded: false,
                fromProcedureId,
                validatedProcedureId,
                "gf.procedure.enter_validation_failed",
                $"Target Procedure {validatedProcedureId} failed during enter validation.");
            EmitTransitionDiagnostic(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Error,
                result.DiagnosticCode,
                "Procedure enter validation failed",
                result.Message,
                fromProcedureId,
                validatedProcedureId,
                ProcedureTransitionState.ValidatingEnter,
                effectiveOptions.Reason,
                ex);
            return result;
        }

        if (!canEnter)
        {
            SetFailedTransition();
            var result = CreateResult(
                succeeded: false,
                fromProcedureId,
                validatedProcedureId,
                "gf.procedure.enter_rejected",
                $"Target Procedure {validatedProcedureId} rejected entry.");
            EmitTransitionDiagnostic(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Error,
                result.DiagnosticCode,
                "Procedure enter rejected",
                result.Message,
                fromProcedureId,
                validatedProcedureId,
                ProcedureTransitionState.ValidatingEnter,
                effectiveOptions.Reason);
            return result;
        }

        SetTransitionState(ProcedureTransitionState.EnteringNext);
        try
        {
            await target.Procedure.EnterAsync(context, transition, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SetFailedTransition();
            var result = CreateResult(
                succeeded: false,
                fromProcedureId,
                validatedProcedureId,
                "gf.procedure.enter_failed",
                $"Target Procedure {validatedProcedureId} failed during entry.");
            EmitTransitionDiagnostic(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Error,
                result.DiagnosticCode,
                "Procedure enter failed",
                result.Message,
                fromProcedureId,
                validatedProcedureId,
                ProcedureTransitionState.EnteringNext,
                effectiveOptions.Reason,
                ex);
            return result;
        }

        var success = CreateResult(
            succeeded: true,
            fromProcedureId,
            validatedProcedureId,
            "gf.procedure.transition_completed",
            $"Procedure transition completed from {fromProcedureId ?? "<none>"} to {validatedProcedureId}.");

        CompleteTransition(validatedProcedureId);
        PublishProcedureChanged(context, success, effectiveOptions.Reason);
        return success;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        State = ProcedureServiceState.ShuttingDown;
        CurrentProcedureId = "";
        State = ProcedureServiceState.ShutDown;
        return Task.CompletedTask;
    }

    private static void ValidatePackageBoundary(ProcedureDescriptor descriptor)
    {
        if (descriptor.RequiredForCoreBoot && descriptor.Category != FrameworkPackageCategory.Core)
        {
            throw new InvalidOperationException(
                $"Procedure {descriptor.ProcedureId} cannot be required for Core boot from category {descriptor.Category}.");
        }
    }

    private void EnsureCanChangeRegistration()
    {
        if (State is ProcedureServiceState.Transitioning or ProcedureServiceState.ShuttingDown)
        {
            throw new InvalidOperationException($"Procedure registrations cannot change while service state is {State}.");
        }

        if (!string.IsNullOrWhiteSpace(CurrentProcedureId))
        {
            throw new InvalidOperationException("Procedure registrations cannot change after startup selection has completed.");
        }
    }

    private void RegisterIdleProcedureIfMissing()
    {
        if (_registrations.ContainsKey(FrameworkProcedureIds.Idle))
        {
            return;
        }

        _registrations.Add(
            FrameworkProcedureIds.Idle,
            new ProcedureRegistration(
                new ProcedureDescriptor(
                    FrameworkProcedureIds.Idle,
                    _idleProcedure.GetType(),
                    FrameworkPackageCategory.Core,
                    requiredForCoreBoot: true,
                    requiredServices: [],
                    optionalServices: []),
                _idleProcedure));
    }

    private IFrameworkContext RequireStartupContext()
    {
        if (_context is null || State is ProcedureServiceState.NotInitialized)
        {
            throw new InvalidOperationException("Procedure service must be initialized before startup.");
        }

        if (State is ProcedureServiceState.Transitioning or ProcedureServiceState.ShuttingDown or ProcedureServiceState.ShutDown)
        {
            throw new InvalidOperationException($"Procedure service cannot start from state {State}.");
        }

        if (!string.IsNullOrWhiteSpace(CurrentProcedureId))
        {
            throw new InvalidOperationException($"Procedure service has already started: {CurrentProcedureId}");
        }

        return _context;
    }

    private IFrameworkContext RequireTransitionContext()
    {
        if (_context is null || State is ProcedureServiceState.NotInitialized)
        {
            throw new InvalidOperationException("Procedure service must be initialized before transitions.");
        }

        if (State is ProcedureServiceState.ShuttingDown or ProcedureServiceState.ShutDown)
        {
            throw new InvalidOperationException($"Procedure service cannot transition from state {State}.");
        }

        return _context;
    }

    private StartupSelection SelectStartupProcedure(IFrameworkContext context)
    {
        if (!string.IsNullOrWhiteSpace(ConfiguredStartProcedureId) &&
            _registrations.TryGetValue(ConfiguredStartProcedureId, out var configured))
        {
            var missingRequiredServices = FindMissingRequiredServices(configured.Descriptor, context.Services);
            if (missingRequiredServices.Count == 0)
            {
                return new StartupSelection(configured, Diagnostics: null);
            }

            return new StartupSelection(
                _registrations[FrameworkProcedureIds.Idle],
                new StartupDiagnostic(
                    "gf.procedure.default_start_invalid",
                    "Default startup Procedure is invalid",
                    "Configured startup Procedure is registered but has missing required services; Core startup enters framework.idle.",
                    configured.Descriptor.ProcedureId));
        }

        return new StartupSelection(
            _registrations[FrameworkProcedureIds.Idle],
            new StartupDiagnostic(
                "gf.procedure.default_start_absent",
                "Default startup Procedure is absent",
                "No valid configured startup Procedure is registered; Core startup enters framework.idle.",
                FrameworkProcedureIds.Idle));
    }

    private static IReadOnlyList<Type> FindMissingRequiredServices(
        ProcedureDescriptor descriptor,
        IServiceRegistry services)
    {
        if (descriptor.RequiredServices.Count == 0)
        {
            return [];
        }

        var registeredServices = services.Descriptors
            .Select(service => service.ServiceType)
            .ToHashSet();

        return descriptor.RequiredServices
            .Where(requiredService => !registeredServices.Contains(requiredService))
            .ToArray();
    }

    private void SetState(ProcedureServiceState state)
    {
        lock (_sync)
        {
            State = state;
        }
    }

    private void SetTransitionState(ProcedureTransitionState state)
    {
        lock (_sync)
        {
            _transitionState = state;
        }
    }

    private void SetReadyAfterRejectedTransition()
    {
        lock (_sync)
        {
            State = ProcedureServiceState.Ready;
            _transitionState = ProcedureTransitionState.Failed;
        }
    }

    private void SetFailedTransition()
    {
        lock (_sync)
        {
            State = ProcedureServiceState.Failed;
            _transitionState = ProcedureTransitionState.Failed;
        }
    }

    private void ClearCurrentProcedure(string? expectedProcedureId)
    {
        lock (_sync)
        {
            if (expectedProcedureId is null ||
                string.Equals(CurrentProcedureId, expectedProcedureId, StringComparison.Ordinal))
            {
                CurrentProcedureId = "";
            }
        }
    }

    private void CompleteTransition(string procedureId)
    {
        lock (_sync)
        {
            CurrentProcedureId = procedureId;
            State = ProcedureServiceState.Ready;
            _transitionState = ProcedureTransitionState.Completed;
        }
    }

    private static ProcedureTransitionResult CreateResult(
        bool succeeded,
        string? fromProcedureId,
        string toProcedureId,
        string diagnosticCode,
        string message)
    {
        return new ProcedureTransitionResult(
            succeeded,
            fromProcedureId,
            toProcedureId,
            diagnosticCode,
            message);
    }

    private static void PublishProcedureChanged(
        IFrameworkContext context,
        ProcedureTransitionResult result,
        string? reason)
    {
        if (context.Services.TryGet<IEventBus>(out var eventBus))
        {
            eventBus.Publish(new ProcedureChangedEvent(
                result.FromProcedureId,
                result.ToProcedureId,
                reason,
                result.DiagnosticCode,
                result.Message));
        }
    }

    private static void Emit(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        bool blocksBoot,
        string procedureId)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot,
            context: new Dictionary<string, string>
            {
                ["procedure_id"] = procedureId
            },
            relatedAdrIds: ["ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-004", "TR-systems-index-021", "TR-game-concept-008"]);
    }

    private static void EmitTransitionDiagnostic(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        string? fromProcedureId,
        string toProcedureId,
        ProcedureTransitionState phase,
        string? reason,
        Exception? exception = null)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context: BuildTransitionContext(fromProcedureId, toProcedureId, phase, reason, exception),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect Procedure transition",
                    "Inspect the from/to Procedure ids, transition phase, and callback diagnostics; keep scene, UI, audio, input, and middleware work behind Core contracts.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0004-procedure-fsm-startup-flow.md")
            ],
            relatedAdrIds: ["ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-004", "TR-game-concept-008"]);
    }

    private static Dictionary<string, string> BuildTransitionContext(
        string? fromProcedureId,
        string toProcedureId,
        ProcedureTransitionState phase,
        string? reason,
        Exception? exception)
    {
        var context = new Dictionary<string, string>
        {
            ["from_procedure_id"] = fromProcedureId ?? "",
            ["to_procedure_id"] = toProcedureId,
            ["phase"] = phase.ToString()
        };

        if (!string.IsNullOrWhiteSpace(reason))
        {
            context["reason"] = reason;
        }

        if (exception is not null)
        {
            context["exception_type"] = exception.GetType().FullName ?? exception.GetType().Name;
            context["exception_message"] = exception.Message;
        }

        return context;
    }

    private sealed record ProcedureRegistration(ProcedureDescriptor Descriptor, IProcedure Procedure);

    private sealed record StartupSelection(ProcedureRegistration Target, StartupDiagnostic? Diagnostics);

    private sealed record StartupDiagnostic(string Code, string Title, string Message, string ProcedureId);
}
