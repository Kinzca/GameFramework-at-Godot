using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ProcedureServiceTests
{
    public static void ProcedureServiceContractExposesApprovedSurface()
    {
        RequireProperty(typeof(IProcedureService), nameof(IProcedureService.CurrentProcedureId), typeof(string));
        RequireProperty(typeof(IProcedureService), nameof(IProcedureService.State), typeof(ProcedureServiceState));
        RequireProperty(typeof(IProcedureService), nameof(IProcedureService.Procedures), typeof(IReadOnlyList<ProcedureDescriptor>));

        var register = RequireMethod(
            typeof(IProcedureService),
            nameof(IProcedureService.RegisterProcedure),
            typeof(void),
            typeof(ProcedureDescriptor),
            typeof(IProcedure));
        TestAssert.Equal(2, register.GetParameters().Length);
        TestAssert.Equal(typeof(ProcedureDescriptor), register.GetParameters()[0].ParameterType);
        TestAssert.Equal(typeof(IProcedure), register.GetParameters()[1].ParameterType);

        var start = RequireMethod(
            typeof(IProcedureService),
            nameof(IProcedureService.StartAsync),
            typeof(Task),
            typeof(CancellationToken));
        TestAssert.Equal(1, start.GetParameters().Length);
        TestAssert.Equal(typeof(CancellationToken), start.GetParameters()[0].ParameterType);

        var changeWithOptions = RequireMethod(
            typeof(IProcedureService),
            nameof(IProcedureService.ChangeToAsync),
            typeof(Task<ProcedureTransitionResult>),
            typeof(string),
            typeof(ProcedureTransitionOptions),
            typeof(CancellationToken));
        TestAssert.Equal("options", changeWithOptions.GetParameters()[1].Name);

        RequireMethod(
            typeof(IProcedureService),
            nameof(IProcedureService.ChangeToAsync),
            typeof(Task<ProcedureTransitionResult>),
            typeof(string),
            typeof(CancellationToken));
    }

    public static void ProcedureLifecycleContractUsesFrameworkContextAndTransitionContext()
    {
        RequireProperty(typeof(IProcedure), nameof(IProcedure.ProcedureId), typeof(string));

        RequireMethod(
            typeof(IProcedure),
            nameof(IProcedure.CanEnterAsync),
            typeof(Task<bool>),
            typeof(IFrameworkContext),
            typeof(ProcedureTransitionContext),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IProcedure),
            nameof(IProcedure.EnterAsync),
            typeof(Task),
            typeof(IFrameworkContext),
            typeof(ProcedureTransitionContext),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IProcedure),
            nameof(IProcedure.CanExitAsync),
            typeof(Task<bool>),
            typeof(IFrameworkContext),
            typeof(ProcedureTransitionContext),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IProcedure),
            nameof(IProcedure.ExitAsync),
            typeof(Task),
            typeof(IFrameworkContext),
            typeof(ProcedureTransitionContext),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IProcedure),
            nameof(IProcedure.TickAsync),
            typeof(Task),
            typeof(IFrameworkContext),
            typeof(TimeSpan),
            typeof(CancellationToken));
    }

    public static void ProcedureDataModelsRemainPlainValues()
    {
        var descriptor = new ProcedureDescriptor(
            FrameworkProcedureIds.Idle,
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: true,
            [typeof(IEventBus)],
            [typeof(IDiagnosticsService)]);
        var options = new ProcedureTransitionOptions(allowSameProcedureRestart: true, reason: "unit-test");
        var context = new ProcedureTransitionContext(null, FrameworkProcedureIds.Idle, options.Reason);
        var result = new ProcedureTransitionResult(
            succeeded: true,
            fromProcedureId: null,
            toProcedureId: FrameworkProcedureIds.Idle,
            diagnosticCode: "gf.procedure.transition_completed",
            message: "Transition completed.");
        var changedEvent = new ProcedureChangedEvent(
            null,
            FrameworkProcedureIds.Idle,
            "unit-test",
            result.DiagnosticCode,
            result.Message);

        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.ProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.ImplementationType), typeof(Type));
        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.Category), typeof(FrameworkPackageCategory));
        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.RequiredForCoreBoot), typeof(bool));
        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.RequiredServices), typeof(IReadOnlyList<Type>));
        RequireProperty(typeof(ProcedureDescriptor), nameof(ProcedureDescriptor.OptionalServices), typeof(IReadOnlyList<Type>));
        RequireProperty(typeof(ProcedureTransitionOptions), nameof(ProcedureTransitionOptions.AllowSameProcedureRestart), typeof(bool));
        RequireProperty(typeof(ProcedureTransitionOptions), nameof(ProcedureTransitionOptions.Reason), typeof(string));
        RequireProperty(typeof(ProcedureTransitionContext), nameof(ProcedureTransitionContext.FromProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureTransitionContext), nameof(ProcedureTransitionContext.ToProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureTransitionContext), nameof(ProcedureTransitionContext.Reason), typeof(string));
        RequireProperty(typeof(ProcedureTransitionResult), nameof(ProcedureTransitionResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ProcedureTransitionResult), nameof(ProcedureTransitionResult.FromProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureTransitionResult), nameof(ProcedureTransitionResult.ToProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureTransitionResult), nameof(ProcedureTransitionResult.DiagnosticCode), typeof(string));
        RequireProperty(typeof(ProcedureTransitionResult), nameof(ProcedureTransitionResult.Message), typeof(string));
        RequireProperty(typeof(ProcedureChangedEvent), nameof(ProcedureChangedEvent.FromProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureChangedEvent), nameof(ProcedureChangedEvent.ToProcedureId), typeof(string));
        RequireProperty(typeof(ProcedureChangedEvent), nameof(ProcedureChangedEvent.Reason), typeof(string));
        RequireProperty(typeof(ProcedureChangedEvent), nameof(ProcedureChangedEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(ProcedureChangedEvent), nameof(ProcedureChangedEvent.Message), typeof(string));

        TestAssert.Equal(FrameworkProcedureIds.Idle, descriptor.ProcedureId);
        TestAssert.Equal(typeof(IProcedure), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "Idle descriptor should preserve required Core metadata.");
        TestAssert.Equal(typeof(IEventBus), descriptor.RequiredServices.Single());
        TestAssert.Equal(typeof(IDiagnosticsService), descriptor.OptionalServices.Single());
        TestAssert.True(options.AllowSameProcedureRestart, "Transition options should preserve restart metadata.");
        TestAssert.Equal("unit-test", context.Reason);
        TestAssert.True(result.Succeeded, "Transition result should preserve success state.");
        TestAssert.Equal("unit-test", changedEvent.Reason);

        foreach (var type in ProcedurePublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void FrameworkIdleProcedureLifecycleIsSafeAndStable()
    {
        var idle = new FrameworkIdleProcedure();
        var context = CreateContext();
        var transition = new ProcedureTransitionContext(null, FrameworkProcedureIds.Idle, "core-only");

        TestAssert.Equal(FrameworkProcedureIds.Idle, idle.ProcedureId);
        TestAssert.True(
            idle.CanEnterAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult(),
            "Idle procedure should always be enterable.");

        idle.EnterAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();
        idle.TickAsync(context, TimeSpan.FromMilliseconds(16), CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(
            idle.CanExitAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult(),
            "Idle procedure should always be exitable.");

        idle.ExitAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();
        idle.EnterAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();
        idle.ExitAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void ProcedureContractsWorkWithoutGodotSceneState()
    {
        var registry = new ServiceRegistry();
        var diagnostics = new BufferedFrameworkDiagnostics();
        var context = new FrameworkContext(registry, diagnostics);
        var idle = new FrameworkIdleProcedure();
        var transition = new ProcedureTransitionContext(null, idle.ProcedureId, null);

        idle.EnterAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();
        idle.TickAsync(context, TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();
        idle.ExitAsync(context, transition, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(0, registry.Descriptors.Count);
        TestAssert.Equal(0, diagnostics.Records.Count);
    }

    public static void ProcedurePublicApiDoesNotLeakForbiddenRuntimeObjects()
    {
        foreach (var type in ProcedurePublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }

        TestAssert.Equal("framework.idle", FrameworkProcedureIds.Idle);
        TestAssert.True(
            !typeof(FrameworkIdleProcedure)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Any(method => method.Name is "_Process" or "_PhysicsProcess"),
            "Idle procedure should not own Godot process callbacks.");
    }

    public static void ProcedureServiceRegistersDescriptorAndInstanceByStableId()
    {
        var service = new ProcedureService();
        var procedure = new RecordingProcedure("project.start");
        var descriptor = new ProcedureDescriptor(
            procedure.ProcedureId,
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            requiredServices: [typeof(IEventBus)],
            optionalServices: [typeof(IDiagnosticsService)]);

        service.RegisterProcedure(descriptor, procedure);

        TestAssert.Equal(1, service.Procedures.Count);
        TestAssert.Equal("project.start", service.Procedures.Single().ProcedureId);
        TestAssert.True(
            service.TryGetProcedure("project.start", out var resolved),
            "Procedure service should resolve registered instances by stable id.");
        TestAssert.True(ReferenceEquals(procedure, resolved), "Resolved Procedure should be the registered instance.");
    }

    public static void ProcedureServiceRejectsDuplicateIdsAndKeepsOriginal()
    {
        var service = new ProcedureService();
        var original = new RecordingProcedure("project.start");
        var replacement = new RecordingProcedure("project.start");
        var descriptor = CreateDescriptor(original.ProcedureId, FrameworkPackageCategory.ProjectDefault);

        service.RegisterProcedure(descriptor, original);

        TestAssert.Throws<InvalidOperationException>(() => service.RegisterProcedure(descriptor, replacement));

        TestAssert.Equal(1, service.Procedures.Count);
        TestAssert.True(
            service.TryGetProcedure("project.start", out var resolved),
            "Original Procedure should remain registered after duplicate rejection.");
        TestAssert.True(ReferenceEquals(original, resolved), "Duplicate rejection should leave the original instance intact.");
    }

    public static void ProcedureDescriptorMetadataIncludesImplementationTypeAndBoundary()
    {
        var service = new ProcedureService();
        var procedure = new RecordingProcedure("project.start");

        service.RegisterProcedure(
            new ProcedureDescriptor(
                procedure.ProcedureId,
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                requiredServices: [typeof(IEventBus)],
                optionalServices: [typeof(IDiagnosticsService)]),
            procedure);

        var descriptor = service.Procedures.Single();
        TestAssert.Equal(typeof(RecordingProcedure), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default Procedure must remain removable from Core boot.");
        TestAssert.Equal(typeof(IEventBus), descriptor.RequiredServices.Single());
        TestAssert.Equal(typeof(IDiagnosticsService), descriptor.OptionalServices.Single());

        TestAssert.Throws<InvalidOperationException>(() =>
            service.RegisterProcedure(
                new ProcedureDescriptor(
                    "project.required",
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: true,
                    requiredServices: [],
                    optionalServices: []),
                new RecordingProcedure("project.required")));
    }

    public static void ProcedureDescriptorRejectsNonProcedureImplementationType()
    {
        TestAssert.Throws<ArgumentException>(() =>
            new ProcedureDescriptor(
                "project.invalid",
                typeof(object),
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                requiredServices: [],
                optionalServices: []));
    }

    public static void ProcedureServiceStartUsesConfiguredStartProcedure()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.start");
        var procedure = new RecordingProcedure("project.start");

        service.RegisterProcedure(CreateDescriptor(procedure.ProcedureId, FrameworkPackageCategory.ProjectDefault), procedure);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal("project.start", service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        TestAssert.Equal(1, procedure.EnterCount);
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Configured startup Procedure should avoid the idle fallback diagnostic.");
    }

    public static void ProcedureServiceFallsBackWhenConfiguredStartIsMissingRequiredServices()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.start");
        var procedure = new RecordingProcedure("project.start");

        service.RegisterProcedure(
            new ProcedureDescriptor(
                procedure.ProcedureId,
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                requiredServices: [typeof(IEventBus)],
                optionalServices: []),
            procedure);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkProcedureIds.Idle, service.CurrentProcedureId);
        TestAssert.Equal(0, procedure.EnterCount);
        var diagnostic = diagnostics.Records.Single(record => record.Code == "gf.procedure.default_start_invalid");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Invalid Project Default startup Procedure should not block Core boot.");
        TestAssert.Equal("project.start", diagnostic.Context["procedure_id"]);
    }

    public static void ProcedureServiceStartFallsBackToIdleAndWarnsWhenDefaultMissing()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService();

        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkProcedureIds.Idle, service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        var diagnostic = diagnostics.Records.Single(record => record.Code == "gf.procedure.default_start_absent");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing Project Default startup Procedure should not block Core boot.");
        TestAssert.Equal(FrameworkProcedureIds.Idle, diagnostic.Context["procedure_id"]);
    }

    public static void ProcedureServiceStartupDoesNotRequireDefaultOrPresentationPackages()
    {
        var registry = new ServiceRegistry();
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService();

        TestAssert.Equal("GF-PROCEDURE", service.ServiceName);
        TestAssert.Equal(0, service.RequiredServices.Count);
        TestAssert.True(
            service.OptionalServices.All(type => type == typeof(IEventBus) || type == typeof(IDiagnosticsService)),
            "Procedure service optional dependencies should remain Core-only.");

        service.InitializeAsync(new FrameworkContext(registry, diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkProcedureIds.Idle, service.CurrentProcedureId);
        TestAssert.True(
            service.Procedures.All(procedure => procedure.Category == FrameworkPackageCategory.Core),
            "Core-only startup should not auto-register Project Default, scene, UI, audio, input, or platform Procedures.");
        TestAssert.Equal(0, registry.Descriptors.Count);
    }

    public static void ProcedureServiceRejectsConcurrentStartRequests()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.blocking");
        var procedure = new BlockingEnterProcedure("project.blocking");

        service.RegisterProcedure(CreateDescriptor(procedure.ProcedureId, FrameworkPackageCategory.ProjectDefault), procedure);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();

        var firstStart = service.StartAsync(CancellationToken.None);
        procedure.WaitUntilEnterStarted();

        TestAssert.Throws<InvalidOperationException>(() =>
            service.StartAsync(CancellationToken.None).GetAwaiter().GetResult());

        procedure.ReleaseEnter();
        firstStart.GetAwaiter().GetResult();

        TestAssert.Equal("project.blocking", service.CurrentProcedureId);
        TestAssert.Equal(1, procedure.EnterCount);
    }

    public static void ProcedureServiceStartUsesTransitionPipelineAndPublishesChangedEvent()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var eventBus = new EventBus();
        registry.Register<IEventBus>(eventBus);
        var context = new FrameworkContext(registry, diagnostics);
        eventBus.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var service = new ProcedureService("project.start");
        var procedure = new RecordingProcedure("project.start");
        ProcedureChangedEvent? received = null;

        eventBus.Subscribe<ProcedureChangedEvent>(
            new object(),
            evt => received = evt,
            new EventSubscriptionOptions(diagnosticName: "startup-procedure-changed"));
        service.RegisterProcedure(CreateDescriptor(procedure.ProcedureId, FrameworkPackageCategory.ProjectDefault), procedure);
        service.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal("project.start", service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        TestAssert.True(received is not null, "Startup should publish ProcedureChangedEvent through the transition pipeline.");
        TestAssert.True(received!.FromProcedureId is null, "Startup transition should start without a previous Procedure.");
        TestAssert.Equal("project.start", received.ToProcedureId);
        TestAssert.Equal("startup", received.Reason);
        TestAssert.Equal("gf.procedure.transition_completed", received.DiagnosticCode);
        TestAssert.Equal(1, eventBus.LastDispatchReport!.HandlerCount);
    }

    public static void ProcedureServiceChangeToRunsTransitionPhasesInOrder()
    {
        var order = new List<string>();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current", order);
        var next = new RecordingProcedure("project.next", order);

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(next.ProcedureId, FrameworkPackageCategory.ProjectDefault), next);
        service.InitializeAsync(CreateContext(), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        order.Clear();

        var result = service.ChangeToAsync(
                "project.next",
                new ProcedureTransitionOptions(reason: "ordered-transition"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, "Transition should complete successfully.");
        TestAssert.Equal("project.current", result.FromProcedureId);
        TestAssert.Equal("project.next", result.ToProcedureId);
        TestAssert.Equal("project.next", service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        AssertSequence(
            order,
            "project.current.CanExit:project.current->project.next:ordered-transition",
            "project.current.Exit:project.current->project.next:ordered-transition",
            "project.next.CanEnter:project.current->project.next:ordered-transition",
            "project.next.Enter:project.current->project.next:ordered-transition");
    }

    public static void ProcedureServiceRejectsSameProcedureUnlessRestartIsAllowed()
    {
        var order = new List<string>();
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current", order);

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        order.Clear();

        var rejected = service.ChangeToAsync("project.current", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!rejected.Succeeded, "Same Procedure transition should be rejected by default.");
        TestAssert.Equal("gf.procedure.same_rejected", rejected.DiagnosticCode);
        TestAssert.Equal("project.current", service.CurrentProcedureId);
        TestAssert.Equal(0, order.Count);
        SingleDiagnostic(diagnostics, "gf.procedure.same_rejected");

        var restarted = service.ChangeToAsync(
                "project.current",
                new ProcedureTransitionOptions(allowSameProcedureRestart: true, reason: "restart"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(restarted.Succeeded, "Explicit restart should run the normal transition path.");
        TestAssert.Equal(2, current.EnterCount);
        TestAssert.Equal(1, current.ExitCount);
    }

    public static void ProcedureServiceRejectsConcurrentTransitionsWithDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current");
        var blocking = new BlockingEnterProcedure("project.blocking");
        var other = new RecordingProcedure("project.other");

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(blocking.ProcedureId, FrameworkPackageCategory.ProjectDefault), blocking);
        service.RegisterProcedure(CreateDescriptor(other.ProcedureId, FrameworkPackageCategory.ProjectDefault), other);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var first = service.ChangeToAsync("project.blocking", CancellationToken.None);
        blocking.WaitUntilEnterStarted();

        var second = service.ChangeToAsync("project.other", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!second.Succeeded, "Concurrent transition should be rejected deterministically.");
        TestAssert.Equal("gf.procedure.transition_busy", second.DiagnosticCode);
        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.transition_busy");
        TestAssert.Equal("project.other", diagnostic.Context["to_procedure_id"]);
        TestAssert.Equal(ProcedureTransitionState.EnteringNext.ToString(), diagnostic.Context["phase"]);

        blocking.ReleaseEnter();
        var firstResult = first.GetAwaiter().GetResult();
        TestAssert.True(firstResult.Succeeded, "Original transition should still complete cleanly.");
        TestAssert.Equal("project.blocking", service.CurrentProcedureId);
    }

    public static void ProcedureServiceExitValidationFailureKeepsCurrentProcedureActive()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current")
        {
            CanExitResult = false
        };
        var next = new RecordingProcedure("project.next");

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(next.ProcedureId, FrameworkPackageCategory.ProjectDefault), next);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = service.ChangeToAsync("project.next", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Exit validation failure should reject the transition.");
        TestAssert.Equal("gf.procedure.exit_rejected", result.DiagnosticCode);
        TestAssert.Equal("project.current", service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        TestAssert.Equal(0, current.ExitCount);
        TestAssert.Equal(0, next.EnterCount);
        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.exit_rejected");
        TestAssert.Equal("project.current", diagnostic.Context["from_procedure_id"]);
        TestAssert.Equal("project.next", diagnostic.Context["to_procedure_id"]);
        TestAssert.Equal(ProcedureTransitionState.ValidatingExit.ToString(), diagnostic.Context["phase"]);
    }

    public static void ProcedureServiceExitValidationExceptionKeepsCurrentAndEmitsDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current")
        {
            ThrowOnCanExit = true
        };
        var next = new RecordingProcedure("project.next");

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(next.ProcedureId, FrameworkPackageCategory.ProjectDefault), next);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = service.ChangeToAsync("project.next", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Exit validation exception should fail the transition.");
        TestAssert.Equal("gf.procedure.exit_validation_failed", result.DiagnosticCode);
        TestAssert.Equal("project.current", service.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, service.State);
        TestAssert.Equal(0, current.ExitCount);
        TestAssert.Equal(0, next.EnterCount);
        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.exit_validation_failed");
        TestAssert.Equal("project.current", diagnostic.Context["from_procedure_id"]);
        TestAssert.Equal("project.next", diagnostic.Context["to_procedure_id"]);
        TestAssert.Equal(ProcedureTransitionState.ValidatingExit.ToString(), diagnostic.Context["phase"]);
        TestAssert.Equal(typeof(InvalidOperationException).FullName, diagnostic.Context["exception_type"]);
    }

    public static void ProcedureServiceEnterFailureMovesToFailedStateWithDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current");
        var next = new RecordingProcedure("project.next")
        {
            ThrowOnEnter = true
        };

        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(next.ProcedureId, FrameworkPackageCategory.ProjectDefault), next);
        service.InitializeAsync(CreateContext(diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = service.ChangeToAsync("project.next", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Enter failure should fail the transition.");
        TestAssert.Equal("gf.procedure.enter_failed", result.DiagnosticCode);
        TestAssert.Equal(ProcedureServiceState.Failed, service.State);
        TestAssert.Equal("", service.CurrentProcedureId);
        TestAssert.Equal(1, current.ExitCount);
        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.enter_failed");
        TestAssert.Equal("project.current", diagnostic.Context["from_procedure_id"]);
        TestAssert.Equal("project.next", diagnostic.Context["to_procedure_id"]);
        TestAssert.Equal(ProcedureTransitionState.EnteringNext.ToString(), diagnostic.Context["phase"]);
        TestAssert.Equal(typeof(InvalidOperationException).FullName, diagnostic.Context["exception_type"]);
    }

    public static void ProcedureServiceSuccessfulTransitionPublishesPlainChangedEvent()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var eventBus = new EventBus();
        registry.Register<IEventBus>(eventBus);
        var context = new FrameworkContext(registry, diagnostics);
        eventBus.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var service = new ProcedureService("project.current");
        var current = new RecordingProcedure("project.current");
        var next = new RecordingProcedure("project.next");
        ProcedureChangedEvent? received = null;

        eventBus.Subscribe<ProcedureChangedEvent>(
            new object(),
            evt => received = evt,
            new EventSubscriptionOptions(diagnosticName: "procedure-changed"));
        service.RegisterProcedure(CreateDescriptor(current.ProcedureId, FrameworkPackageCategory.ProjectDefault), current);
        service.RegisterProcedure(CreateDescriptor(next.ProcedureId, FrameworkPackageCategory.ProjectDefault), next);
        service.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        service.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = service.ChangeToAsync(
                "project.next",
                new ProcedureTransitionOptions(reason: "event-test"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, "Transition should succeed before publishing the event.");
        TestAssert.True(received is not null, "Successful transition should publish ProcedureChangedEvent.");
        TestAssert.Equal("project.current", received!.FromProcedureId);
        TestAssert.Equal("project.next", received.ToProcedureId);
        TestAssert.Equal("event-test", received.Reason);
        TestAssert.Equal("gf.procedure.transition_completed", received.DiagnosticCode);
        TestAssert.Equal(typeof(ProcedureChangedEvent).FullName, eventBus.LastDispatchReport!.EventType);
        TestAssert.Equal(1, eventBus.LastDispatchReport.HandlerCount);
        TestAssert.Equal(0, eventBus.LastDispatchReport.FailureCount);
        AssertPublicApiIsPlain(typeof(ProcedureChangedEvent));
    }

    private static IFrameworkContext CreateContext(
        BufferedFrameworkDiagnostics? diagnostics = null,
        IServiceRegistry? registry = null)
    {
        return new FrameworkContext(registry ?? new ServiceRegistry(), diagnostics ?? new BufferedFrameworkDiagnostics());
    }

    private static ProcedureDescriptor CreateDescriptor(string procedureId, FrameworkPackageCategory category)
    {
        return new ProcedureDescriptor(
            procedureId,
            category,
            requiredForCoreBoot: false,
            requiredServices: [],
            optionalServices: []);
    }

    private static Type[] ProcedurePublicTypes()
    {
        return
        [
            typeof(ProcedureService),
            typeof(IProcedureService),
            typeof(IProcedure),
            typeof(ProcedureServiceState),
            typeof(ProcedureTransitionState),
            typeof(ProcedureDescriptor),
            typeof(ProcedureTransitionOptions),
            typeof(ProcedureTransitionContext),
            typeof(ProcedureTransitionResult),
            typeof(ProcedureChangedEvent),
            typeof(FrameworkProcedureIds),
            typeof(FrameworkIdleProcedure)
        ];
    }

    private static FrameworkDiagnosticRecord SingleDiagnostic(
        BufferedFrameworkDiagnostics diagnostics,
        string code)
    {
        var matches = diagnostics.Records.Where(record => record.Code == code).ToArray();
        TestAssert.Equal(1, matches.Length);
        return matches[0];
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, property!.PropertyType);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var methods = owner.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.Name == name && method.ReturnType == returnType)
            .Where(method => ParametersMatch(method, parameterTypes))
            .ToArray();

        TestAssert.Equal(1, methods.Length);
        return methods[0];
    }

    private static bool ParametersMatch(MethodInfo method, IReadOnlyList<Type> parameterTypes)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != parameterTypes.Count)
        {
            return false;
        }

        for (var index = 0; index < parameters.Length; index++)
        {
            var parameterType = parameters[index].ParameterType;
            var expectedType = parameterTypes[index];
            if (Nullable.GetUnderlyingType(parameterType) is { } nullableType)
            {
                parameterType = nullableType;
            }

            if (parameterType != expectedType)
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertPublicApiIsPlain(Type owner)
    {
        TestAssert.True(!IsForbiddenPayloadType(owner), $"{owner.FullName} should not be a forbidden runtime type.");

        foreach (var property in owner.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            AssertAllowedType(property.PropertyType, $"{owner.Name}.{property.Name}");
        }

        foreach (var method in owner.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            AssertAllowedType(method.ReturnType, $"{owner.Name}.{method.Name} return type");

            foreach (var parameter in method.GetParameters())
            {
                AssertAllowedType(parameter.ParameterType, $"{owner.Name}.{method.Name} parameter {parameter.Name}");
            }
        }
    }

    private static void AssertAllowedType(Type type, string memberName)
    {
        foreach (var inspectedType in Flatten(type))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(inspectedType),
                $"{memberName} should not expose forbidden runtime object type {inspectedType.FullName}.");
        }
    }

    private static IEnumerable<Type> Flatten(Type type)
    {
        if (type.IsByRef)
        {
            type = type.GetElementType()!;
        }

        yield return type;

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                foreach (var nested in Flatten(argument))
                {
                    yield return nested;
                }
            }
        }

        if (type.IsArray)
        {
            foreach (var nested in Flatten(type.GetElementType()!))
            {
                yield return nested;
            }
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        var name = type.FullName ?? type.Name;
        return typeof(Godot.GodotObject).IsAssignableFrom(type) ||
            name.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("PlatformSdk", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("local ai", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class RecordingProcedure : IProcedure
    {
        private readonly IList<string>? _callLog;

        public RecordingProcedure(string procedureId, IList<string>? callLog = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(procedureId);
            ProcedureId = procedureId;
            _callLog = callLog;
        }

        public string ProcedureId { get; }

        public int EnterCount { get; private set; }

        public int ExitCount { get; private set; }

        public bool CanEnterResult { get; init; } = true;

        public bool CanExitResult { get; init; } = true;

        public bool ThrowOnEnter { get; init; }

        public bool ThrowOnCanExit { get; init; }

        public Task<bool> CanEnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            Record(nameof(CanEnterAsync), transition);
            return Task.FromResult(CanEnterResult);
        }

        public Task EnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            Record(nameof(EnterAsync), transition);
            if (ThrowOnEnter)
            {
                throw new InvalidOperationException("planned enter failure");
            }

            EnterCount++;
            return Task.CompletedTask;
        }

        public Task<bool> CanExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            Record(nameof(CanExitAsync), transition);
            if (ThrowOnCanExit)
            {
                throw new InvalidOperationException("planned can-exit failure");
            }

            return Task.FromResult(CanExitResult);
        }

        public Task ExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            Record(nameof(ExitAsync), transition);
            ExitCount++;
            return Task.CompletedTask;
        }

        public Task TickAsync(
            IFrameworkContext context,
            TimeSpan deltaTime,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        private void Record(string callback, ProcedureTransitionContext transition)
        {
            _callLog?.Add(
                $"{ProcedureId}.{callback.Replace("Async", "", StringComparison.Ordinal)}:" +
                $"{transition.FromProcedureId ?? "<none>"}->{transition.ToProcedureId}:{transition.Reason ?? ""}");
        }
    }

    private sealed class BlockingEnterProcedure : IProcedure
    {
        private readonly TaskCompletionSource _enterStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource _releaseEnter =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public BlockingEnterProcedure(string procedureId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(procedureId);
            ProcedureId = procedureId;
        }

        public string ProcedureId { get; }

        public int EnterCount { get; private set; }

        public void WaitUntilEnterStarted()
        {
            _enterStarted.Task.GetAwaiter().GetResult();
        }

        public void ReleaseEnter()
        {
            _releaseEnter.TrySetResult();
        }

        public Task<bool> CanEnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }

        public async Task EnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            _enterStarted.TrySetResult();
            await _releaseEnter.Task.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            EnterCount++;
        }

        public Task<bool> CanExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }

        public Task ExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(transition);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task TickAsync(
            IFrameworkContext context,
            TimeSpan deltaTime,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
