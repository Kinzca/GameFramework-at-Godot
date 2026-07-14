using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ServiceRegistryLifecycleTests
{
    public static void ServiceContractsExposeLifecycleRegistrationAndDescriptorSurface()
    {
        RequireProperty(typeof(IFrameworkService), nameof(IFrameworkService.ServiceName), typeof(string));
        RequireProperty(typeof(IFrameworkService), nameof(IFrameworkService.RequiredServices), typeof(IReadOnlyList<Type>));
        RequireProperty(typeof(IFrameworkService), nameof(IFrameworkService.OptionalServices), typeof(IReadOnlyList<Type>));
        RequireMethod(typeof(IFrameworkService), nameof(IFrameworkService.InitializeAsync), typeof(Task));
        RequireMethod(typeof(IFrameworkService), nameof(IFrameworkService.ShutdownAsync), typeof(Task));

        var register = RequireMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.Register), typeof(void));
        TestAssert.True(register.IsGenericMethodDefinition, "IServiceRegistry.Register should be generic.");
        TestAssert.Equal(2, register.GetParameters().Length);
        TestAssert.True(register.GetParameters()[1].HasDefaultValue, "Register options parameter should be optional.");

        RequireMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.Get), typeof(object), returnsGenericArgument: true);
        RequireMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.TryGet), typeof(bool));
        RequireMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.InitializeAsync), typeof(Task));
        RequireMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.ShutdownAsync), typeof(Task));
        RequireProperty(typeof(IServiceRegistry), nameof(IServiceRegistry.Descriptors), typeof(IReadOnlyList<ServiceDescriptor>));

        RequireProperty(typeof(ServiceRegistrationOptions), nameof(ServiceRegistrationOptions.Category), typeof(FrameworkPackageCategory));
        RequireProperty(typeof(ServiceRegistrationOptions), nameof(ServiceRegistrationOptions.RequiredForCoreBoot), typeof(bool));
        RequireProperty(typeof(ServiceRegistrationOptions), nameof(ServiceRegistrationOptions.ReplaceableAdapterSlot), typeof(bool));
        RequireProperty(typeof(ServiceRegistrationOptions), nameof(ServiceRegistrationOptions.EditorOnly), typeof(bool));

        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.ServiceType), typeof(Type));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.ImplementationType), typeof(Type));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.ReplacedImplementationType), typeof(Type));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.Category), typeof(FrameworkPackageCategory));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.RequiredForCoreBoot), typeof(bool));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.ReplaceableAdapterSlot), typeof(bool));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.EditorOnly), typeof(bool));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.RequiredServices), typeof(IReadOnlyList<Type>));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.OptionalServices), typeof(IReadOnlyList<Type>));
        RequireProperty(typeof(ServiceDescriptor), nameof(ServiceDescriptor.State), typeof(ServiceLifecycleState));
    }

    public static void RegistrationCapturesContractMetadataAndRegisteredState()
    {
        var registry = new ServiceRegistry();
        var service = new MetadataService();
        var options = new ServiceRegistrationOptions(
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: true,
            replaceableAdapterSlot: true);

        registry.Register<IMetadataService>(service, options);

        var descriptor = registry.Descriptors.Single();
        TestAssert.Equal(typeof(IMetadataService), descriptor.ServiceType);
        TestAssert.Equal(typeof(MetadataService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "Descriptor should preserve RequiredForCoreBoot.");
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Descriptor should preserve ReplaceableAdapterSlot.");
        TestAssert.True(!descriptor.EditorOnly, "Descriptor should preserve EditorOnly.");
        TestAssert.True(descriptor.ReplacedImplementationType is null, "Initial registrations should not have replacement evidence.");
        TestAssert.Equal(ServiceLifecycleState.Registered, descriptor.State);
        TestAssert.Equal(typeof(IRequiredDependency), descriptor.RequiredServices.Single());
        TestAssert.Equal(typeof(IOptionalDependency), descriptor.OptionalServices.Single());
    }

    public static void TypedLookupWorksWithoutGodotSceneState()
    {
        var registry = new ServiceRegistry();
        var service = new PlainService();

        registry.Register<IPlainService>(service);

        TestAssert.True(registry.TryGet<IPlainService>(out var resolved), "TryGet should resolve a registered contract.");
        TestAssert.True(ReferenceEquals(service, resolved), "TryGet should return the registered instance.");
        TestAssert.True(ReferenceEquals(service, registry.Get<IPlainService>()), "Get should return the registered instance.");
        TestAssert.True(!registry.TryGet<IUnregisteredService>(out _), "TryGet should return false for missing contracts.");
        TestAssert.Throws<InvalidOperationException>(() => registry.Get<IUnregisteredService>());
    }

    public static void DefaultRegistrationOptionsUseNonRequiredCoreDescriptor()
    {
        var registry = new ServiceRegistry();

        registry.Register<IPlainService>(new PlainService());

        var descriptor = registry.Descriptors.Single();
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Default registrations should not be required for Core boot.");
        TestAssert.True(!descriptor.ReplaceableAdapterSlot, "Default registrations should not be replaceable adapter slots.");
        TestAssert.Equal(0, descriptor.RequiredServices.Count);
        TestAssert.Equal(0, descriptor.OptionalServices.Count);
        TestAssert.Equal(ServiceLifecycleState.Registered, descriptor.State);
    }

    public static void NonCoreAndEditorOnlyServicesCannotBeRequiredForCoreBoot()
    {
        foreach (var category in new[] { FrameworkPackageCategory.ProjectDefault, FrameworkPackageCategory.Optional, FrameworkPackageCategory.PlatformSdk })
        {
            var diagnostics = new BufferedFrameworkDiagnostics();
            var registry = new ServiceRegistry();

            registry.Register<IPlainService>(
                new PlainService(),
                new ServiceRegistrationOptions(category, requiredForCoreBoot: true));

            TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

            TestAssert.Equal(ServiceLifecycleState.Registered, registry.Descriptors.Single().State);
            AssertDiagnostic(
                diagnostics,
                "gf.services.invalid_core_requirement",
                FrameworkDiagnosticSeverity.Error,
                nameof(IPlainService),
                category.ToString(),
                "RequiredForCoreBoot");
        }

        var editorDiagnostics = new BufferedFrameworkDiagnostics();
        var editorRegistry = new ServiceRegistry();

        editorRegistry.Register<IPlainService>(
            new PlainService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true,
                editorOnly: true));

        TestAssert.Throws<InvalidOperationException>(() => editorRegistry.InitializeAsync(CreateContext(editorRegistry, editorDiagnostics)).GetAwaiter().GetResult());

        AssertDiagnostic(
            editorDiagnostics,
            "gf.services.invalid_core_requirement",
            FrameworkDiagnosticSeverity.Error,
            nameof(IPlainService),
            "Core",
            "editorOnly=True",
            "RequiredForCoreBoot");
    }

    public static void RequiredCoreServicesCannotDependOnNonCoreBootServices()
    {
        foreach (var category in new[] { FrameworkPackageCategory.ProjectDefault, FrameworkPackageCategory.Optional, FrameworkPackageCategory.PlatformSdk })
        {
            var diagnostics = new BufferedFrameworkDiagnostics();
            var registry = new ServiceRegistry();

            registry.Register<IPlainService>(
                new PlainService(),
                new ServiceRegistrationOptions(category, requiredForCoreBoot: false));
            registry.Register<IDependentService>(
                new DependentService([typeof(IPlainService)]),
                new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

            TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

            TestAssert.True(
                registry.Descriptors.All(descriptor => descriptor.State == ServiceLifecycleState.Registered),
                "Invalid Core boot package dependency should fail before any service initializes.");
            AssertDiagnostic(
                diagnostics,
                "gf.services.invalid_core_dependency",
                FrameworkDiagnosticSeverity.Error,
                nameof(IDependentService),
                nameof(IPlainService),
                category.ToString());
        }

        var editorDiagnostics = new BufferedFrameworkDiagnostics();
        var editorRegistry = new ServiceRegistry();

        editorRegistry.Register<IPlainService>(
            new PlainService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                editorOnly: true));
        editorRegistry.Register<IDependentService>(
            new DependentService([typeof(IPlainService)]),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => editorRegistry.InitializeAsync(CreateContext(editorRegistry, editorDiagnostics)).GetAwaiter().GetResult());

        AssertDiagnostic(
            editorDiagnostics,
            "gf.services.invalid_core_dependency",
            FrameworkDiagnosticSeverity.Error,
            nameof(IDependentService),
            nameof(IPlainService),
            "editorOnly=True");
    }

    public static void RequiredCoreServicesCannotTransitivelyDependOnNonCoreBootServices()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();

        registry.Register<IPlainService>(
            new PlainService(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Optional, requiredForCoreBoot: false));
        registry.Register<IDependentService>(
            new DependentService([typeof(IPlainService)]),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));
        registry.Register<ITransitiveCoreService>(
            new TransitiveCoreService([typeof(IDependentService)]),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        AssertDiagnostic(
            diagnostics,
            "gf.services.invalid_core_dependency",
            FrameworkDiagnosticSeverity.Error,
            nameof(ITransitiveCoreService),
            nameof(IPlainService),
            nameof(FrameworkPackageCategory.Optional));
    }

    public static void DuplicateRegistrationIsRejectedAndOriginalDescriptorRemains()
    {
        var registry = new ServiceRegistry();
        var original = new PlainService();

        registry.Register<IPlainService>(original);
        TestAssert.Throws<InvalidOperationException>(() => registry.Register<IPlainService>(new AlternatePlainService()));

        TestAssert.Equal(1, registry.Descriptors.Count);
        TestAssert.Equal(typeof(PlainService), registry.Descriptors.Single().ImplementationType);
        TestAssert.True(ReferenceEquals(original, registry.Get<IPlainService>()), "Duplicate failure should leave original registration intact.");
    }

    public static void ReplaceableAdapterReplacementRequiresBothRegistrationsToOptIn()
    {
        var replaceableOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        var existingOptedIn = new ServiceRegistry();
        var existingOriginal = new PlainService();
        existingOptedIn.Register<IPlainService>(existingOriginal, replaceableOptions);

        TestAssert.Throws<InvalidOperationException>(() => existingOptedIn.Register<IPlainService>(new AlternatePlainService()));
        TestAssert.Equal(typeof(PlainService), existingOptedIn.Descriptors.Single().ImplementationType);
        TestAssert.True(ReferenceEquals(existingOriginal, existingOptedIn.Get<IPlainService>()), "Rejected replacement should keep the opted-in original.");

        var replacementOptedIn = new ServiceRegistry();
        var replacementOriginal = new PlainService();
        replacementOptedIn.Register<IPlainService>(replacementOriginal);

        TestAssert.Throws<InvalidOperationException>(() => replacementOptedIn.Register<IPlainService>(new AlternatePlainService(), replaceableOptions));
        TestAssert.Equal(typeof(PlainService), replacementOptedIn.Descriptors.Single().ImplementationType);
        TestAssert.True(ReferenceEquals(replacementOriginal, replacementOptedIn.Get<IPlainService>()), "Rejected replacement should keep the non-replaceable original.");
    }

    public static void ApprovedReplaceableAdapterSlotCanBeReplacedBeforeInitialization()
    {
        var registry = new ServiceRegistry();
        var fallback = new PlainService();
        var replacement = new AlternatePlainService();

        registry.Register<IPlainService>(
            fallback,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.Register<IPlainService>(
            replacement,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var descriptor = registry.Descriptors.Single();
        TestAssert.True(ReferenceEquals(replacement, registry.Get<IPlainService>()), "Approved replacement should become the resolved service.");
        TestAssert.Equal(typeof(PlainService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(typeof(AlternatePlainService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should remain an explicit replaceable slot.");
    }

    public static void ReplacementIsBlockedAfterInitializationBegins()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var original = new PlainService();
        var replaceableOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        registry.Register<IPlainService>(original, replaceableOptions);
        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();

        TestAssert.Throws<InvalidOperationException>(() => registry.Register<IPlainService>(new AlternatePlainService(), replaceableOptions));

        TestAssert.True(ReferenceEquals(original, registry.Get<IPlainService>()), "Late replacement should leave the ready service intact.");
        TestAssert.Equal(typeof(PlainService), registry.Descriptors.Single().ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, registry.Descriptors.Single().State);
    }

    public static void MissingRequiredDependencyFailsBeforeAnyInitialization()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var dependent = new DependentService([typeof(IMissingRequiredDependency)]);
        var unrelated = new OrderedService("unrelated", []);

        registry.Register<IDependentService>(dependent);
        registry.Register<IUnrelatedService>(unrelated);

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(0, dependent.InitializeCount);
        TestAssert.Equal(0, unrelated.InitializeCount);
        TestAssert.True(registry.Descriptors.All(descriptor => descriptor.State == ServiceLifecycleState.Registered), "Missing required dependency should fail before any state enters initialization.");
        AssertDiagnostic(diagnostics, "gf.services.missing_required", FrameworkDiagnosticSeverity.Error, nameof(IDependentService), nameof(IMissingRequiredDependency));
    }

    public static void OptionalMissingDependencyWarnsAndStillInitializes()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var service = new OptionalDependentService([typeof(IOptionalDependency)]);

        registry.Register<IOptionalDependentService>(service);

        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();

        TestAssert.Equal(1, service.InitializeCount);
        TestAssert.Equal(ServiceLifecycleState.Ready, registry.Descriptors.Single().State);
        AssertDiagnostic(diagnostics, "gf.services.missing_optional", FrameworkDiagnosticSeverity.Warning, nameof(IOptionalDependentService), nameof(IOptionalDependency));
    }

    public static void DependencyCycleFailsBeforeAnyInitialization()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var first = new CyclicAService();
        var second = new CyclicBService();
        var unrelated = new OrderedService("unrelated", []);

        registry.Register<ICyclicAService>(first);
        registry.Register<ICyclicBService>(second);
        registry.Register<IUnrelatedService>(unrelated);

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(0, first.InitializeCount);
        TestAssert.Equal(0, second.InitializeCount);
        TestAssert.Equal(0, unrelated.InitializeCount);
        TestAssert.True(registry.Descriptors.All(descriptor => descriptor.State == ServiceLifecycleState.Registered), "Dependency cycles should fail before initialization starts.");
        AssertDiagnostic(diagnostics, "gf.services.dependency_cycle", FrameworkDiagnosticSeverity.Error, nameof(ICyclicAService), nameof(ICyclicBService));
    }

    public static void InitializationUsesDeterministicTopologicalOrder()
    {
        var firstOrder = RunShuffledInitializationGraph();
        var secondOrder = RunShuffledInitializationGraph();

        TestAssert.True(firstOrder.SequenceEqual(secondOrder), "Initialization order should be stable across fresh registries.");
        TestAssert.True(firstOrder.IndexOf("root") < firstOrder.IndexOf("left"), "Required root dependency should initialize before left.");
        TestAssert.True(firstOrder.IndexOf("root") < firstOrder.IndexOf("right"), "Required root dependency should initialize before right.");
        TestAssert.True(firstOrder.IndexOf("left") < firstOrder.IndexOf("dependent"), "Left dependency should initialize before dependent.");
        TestAssert.True(firstOrder.IndexOf("right") < firstOrder.IndexOf("dependent"), "Right dependency should initialize before dependent.");
        TestAssert.True(firstOrder.IndexOf("independent-beta") < firstOrder.IndexOf("independent-alpha"), "Unrelated services should keep stable registration-order tie breaking.");
    }

    public static void ServiceReachesReadyOnlyAfterInitializationCompletes()
    {
        var registry = new ServiceRegistry();
        var service = new BlockingService();

        registry.Register<IBlockingService>(service);

        var initialize = registry.InitializeAsync(CreateContext(registry));

        TestAssert.True(service.Started, "Blocking service should have started initialization.");
        TestAssert.True(!initialize.IsCompleted, "Registry initialization should wait for service InitializeAsync completion.");
        TestAssert.Equal(ServiceLifecycleState.Initializing, registry.Descriptors.Single().State);

        service.Complete();
        initialize.GetAwaiter().GetResult();

        TestAssert.Equal(ServiceLifecycleState.Ready, registry.Descriptors.Single().State);
    }

    public static void InitializationCancellationPropagatesAndRollsBackReadyServices()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        var ready = new FirstLifecycleService("ready-before-cancel", [], shutdownOrder: shutdownOrder);
        var blocking = new BlockingService();
        registry.Register<IFirstLifecycleService>(ready);
        registry.Register<IBlockingService>(blocking);
        using var cancellation = new CancellationTokenSource();

        var initialize = registry.InitializeAsync(CreateContext(registry, diagnostics), cancellation.Token);
        TestAssert.True(blocking.Started, "Blocking service should be awaiting cancellation.");
        cancellation.Cancel();

        TestAssert.Throws<OperationCanceledException>(() => initialize.GetAwaiter().GetResult());
        AssertSequence(shutdownOrder, "ready-before-cancel");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IBlockingService)));
        TestAssert.Equal(1, ready.ShutdownCount);
    }

    public static void InitializationFailureRollbackIgnoresConcurrentCancellation()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        using var cancellation = new CancellationTokenSource();
        var ready = new FirstLifecycleService("ready-before-failure", [], shutdownOrder: shutdownOrder);
        var failing = new CancelThenFailInitializeService(cancellation);
        registry.Register<IFirstLifecycleService>(ready);
        registry.Register<IFailingLifecycleService>(failing);

        TestAssert.Throws<InvalidOperationException>(() =>
            registry.InitializeAsync(CreateContext(registry, diagnostics), cancellation.Token)
                .GetAwaiter()
                .GetResult());

        AssertSequence(shutdownOrder, "ready-before-failure");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IFailingLifecycleService)));
        TestAssert.Equal(1, ready.ShutdownCount);
    }

    public static void RepeatedInitializationIsRejectedWithoutReinvokingServices()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var service = new OrderedService("repeatable", []);

        registry.Register<IUnrelatedService>(service);
        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();

        TestAssert.Equal(1, service.InitializeCount);
        TestAssert.Equal(ServiceLifecycleState.Ready, registry.Descriptors.Single().State);

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(1, service.InitializeCount);
        TestAssert.Equal(ServiceLifecycleState.Ready, registry.Descriptors.Single().State);
        AssertDiagnostic(
            diagnostics,
            "gf.services.invalid_initialization_state",
            FrameworkDiagnosticSeverity.Error,
            nameof(IUnrelatedService),
            nameof(ServiceLifecycleState.Ready));
    }

    public static void InitializationAfterShutdownIsRejectedWithoutPartialRestart()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var service = new OrderedService("single-lifetime", []);

        registry.Register<IUnrelatedService>(service);
        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();
        registry.ShutdownAsync(diagnostics).GetAwaiter().GetResult();

        TestAssert.Throws<InvalidOperationException>(() =>
            registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(1, service.InitializeCount);
        TestAssert.Equal(1, service.ShutdownCount);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, registry.Descriptors.Single().State);
        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == "gf.services.initialization_restart_blocked"),
            "A rejected registry restart must be diagnosed without partially reinitializing services.");
    }

    public static void RequiredInitializationFailureMarksFailedAndRollsBackReadyServices()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        var first = new FirstLifecycleService("first", [], shutdownOrder: shutdownOrder);
        var second = new SecondLifecycleService("second", [typeof(IFirstLifecycleService)], shutdownOrder: shutdownOrder);
        var failing = new FailingInitializeLifecycleService("failing", [typeof(ISecondLifecycleService)], new InvalidOperationException("init boom"));

        registry.Register<IFirstLifecycleService>(first);
        registry.Register<ISecondLifecycleService>(second);
        registry.Register<IFailingLifecycleService>(
            failing,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        AssertSequence(shutdownOrder, "second", "first");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(ISecondLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IFailingLifecycleService)));
        TestAssert.Equal(1, first.ShutdownCount);
        TestAssert.Equal(1, second.ShutdownCount);
        TestAssert.Equal(0, failing.ShutdownCount);
        AssertDiagnostic(
            diagnostics,
            "gf.services.initialization_failed",
            FrameworkDiagnosticSeverity.Error,
            "failing",
            nameof(IFailingLifecycleService),
            nameof(FailingInitializeLifecycleService),
            "requiredForCoreBoot=True",
            "InvalidOperationException",
            "init boom");
    }

    public static void RollbackShutdownFailurePreservesOriginalInitializationFailure()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        var rollbackFailure = new FailingShutdownFirstLifecycleService("rollback-fails", [], new InvalidOperationException("rollback boom"), shutdownOrder);
        var initializeFailure = new FailingInitializeLifecycleService("initialize-fails", [typeof(IFirstLifecycleService)], new InvalidOperationException("init boom"));

        registry.Register<IFirstLifecycleService>(rollbackFailure);
        registry.Register<IFailingLifecycleService>(initializeFailure);

        TestAssert.Throws<InvalidOperationException>(() => registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult());

        AssertSequence(shutdownOrder, "rollback-fails");
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IFailingLifecycleService)));
        AssertDiagnostic(diagnostics, "gf.services.initialization_failed", FrameworkDiagnosticSeverity.Error, "initialize-fails", "init boom");
        AssertDiagnostic(diagnostics, "gf.services.rollback_shutdown_failed", FrameworkDiagnosticSeverity.Error, "rollback-fails", "rollback boom");
    }

    public static void ShutdownUsesReverseInitializationOrderAndIsIdempotent()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var initializeOrder = new List<string>();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        var first = new FirstLifecycleService("first", [], initializeOrder, shutdownOrder);
        var second = new SecondLifecycleService("second", [typeof(IFirstLifecycleService)], initializeOrder, shutdownOrder);
        var third = new ThirdLifecycleService("third", [typeof(ISecondLifecycleService)], initializeOrder, shutdownOrder);

        registry.Register<IFirstLifecycleService>(first);
        registry.Register<ISecondLifecycleService>(second);
        registry.Register<IThirdLifecycleService>(third);

        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();
        registry.ShutdownAsync(diagnostics).GetAwaiter().GetResult();
        registry.ShutdownAsync(diagnostics).GetAwaiter().GetResult();

        AssertSequence(initializeOrder, "first", "second", "third");
        AssertSequence(shutdownOrder, "third", "second", "first");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(ISecondLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IThirdLifecycleService)));
        TestAssert.Equal(1, first.ShutdownCount);
        TestAssert.Equal(1, second.ShutdownCount);
        TestAssert.Equal(1, third.ShutdownCount);
    }

    public static void ShutdownCancellationPreservesRemainingOrderForRetry()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        using var cancellation = new CancellationTokenSource();
        var first = new FirstLifecycleService("first", [], shutdownOrder: shutdownOrder);
        var second = new CancelOnceShutdownSecondLifecycleService(
            "second",
            [typeof(IFirstLifecycleService)],
            cancellation,
            shutdownOrder);
        registry.Register<IFirstLifecycleService>(first);
        registry.Register<ISecondLifecycleService>(second);
        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();

        TestAssert.Throws<OperationCanceledException>(() =>
            registry.ShutdownAsync(diagnostics, cancellation.Token).GetAwaiter().GetResult());
        TestAssert.Equal(ServiceLifecycleState.Ready, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Ready, StateOf(registry, typeof(ISecondLifecycleService)));

        registry.ShutdownAsync(diagnostics, CancellationToken.None).GetAwaiter().GetResult();

        AssertSequence(shutdownOrder, "second", "second", "first");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(ISecondLifecycleService)));
        TestAssert.Equal(1, first.ShutdownCount);
        TestAssert.Equal(2, second.ShutdownCount);
    }

    public static void ShutdownContinuesAfterServiceFailureAndRecordsDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownOrder = new List<string>();
        var registry = new ServiceRegistry();
        var first = new FirstLifecycleService("first", [], shutdownOrder: shutdownOrder);
        var second = new FailingShutdownSecondLifecycleService("second", [typeof(IFirstLifecycleService)], new InvalidOperationException("shutdown boom"), shutdownOrder);
        var third = new ThirdLifecycleService("third", [typeof(ISecondLifecycleService)], shutdownOrder: shutdownOrder);

        registry.Register<IFirstLifecycleService>(first);
        registry.Register<ISecondLifecycleService>(second);
        registry.Register<IThirdLifecycleService>(third);

        registry.InitializeAsync(CreateContext(registry, diagnostics)).GetAwaiter().GetResult();
        registry.ShutdownAsync(diagnostics).GetAwaiter().GetResult();
        registry.ShutdownAsync(diagnostics).GetAwaiter().GetResult();

        AssertSequence(shutdownOrder, "third", "second", "first");
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IFirstLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(ISecondLifecycleService)));
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IThirdLifecycleService)));
        TestAssert.Equal(1, first.ShutdownCount);
        TestAssert.Equal(1, second.ShutdownCount);
        TestAssert.Equal(1, third.ShutdownCount);
        AssertDiagnostic(diagnostics, "gf.services.shutdown_failed", FrameworkDiagnosticSeverity.Error, "second", "shutdown boom");
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, property!.PropertyType);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, bool returnsGenericArgument = false)
    {
        var method = owner.GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        if (returnsGenericArgument)
        {
            TestAssert.True(method!.ReturnType.IsGenericParameter, $"{owner.Name}.{name} should return its generic service type.");
            return method;
        }

        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static FrameworkContext CreateContext(ServiceRegistry registry, BufferedFrameworkDiagnostics? diagnostics = null)
    {
        return new FrameworkContext(registry, diagnostics ?? new BufferedFrameworkDiagnostics());
    }

    private static List<string> RunShuffledInitializationGraph()
    {
        var order = new List<string>();
        var registry = new ServiceRegistry();

        registry.Register<IDependentGraphService>(new DependentGraphService(order));
        registry.Register<IIndependentBetaService>(new IndependentBetaService(order));
        registry.Register<ILeftGraphService>(new LeftGraphService(order));
        registry.Register<IIndependentAlphaService>(new IndependentAlphaService(order));
        registry.Register<IRightGraphService>(new RightGraphService(order));
        registry.Register<IRootGraphService>(new RootGraphService(order));

        registry.InitializeAsync(CreateContext(registry)).GetAwaiter().GetResult();

        return order;
    }

    private static void AssertDiagnostic(
        BufferedFrameworkDiagnostics diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        params string[] requiredFragments)
    {
        var record = diagnostics.Records.FirstOrDefault(record => record.Code == code && record.Severity == severity);
        TestAssert.True(record is not null, $"Expected diagnostic {code} with severity {severity}.");

        foreach (var fragment in requiredFragments)
        {
            TestAssert.True(record!.Message.Contains(fragment, StringComparison.Ordinal), $"Diagnostic {code} should mention {fragment}.");
        }
    }

    private static ServiceLifecycleState StateOf(ServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType).State;
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private interface IMetadataService
    {
    }

    private interface IPlainService
    {
    }

    private interface IRequiredDependency
    {
    }

    private interface IOptionalDependency
    {
    }

    private interface IUnregisteredService
    {
    }

    private interface IMissingRequiredDependency
    {
    }

    private interface IDependentService
    {
    }

    private interface IUnrelatedService
    {
    }

    private interface IOptionalDependentService
    {
    }

    private interface ICyclicAService
    {
    }

    private interface ICyclicBService
    {
    }

    private interface IRootGraphService
    {
    }

    private interface ILeftGraphService
    {
    }

    private interface IRightGraphService
    {
    }

    private interface IDependentGraphService
    {
    }

    private interface IIndependentAlphaService
    {
    }

    private interface IIndependentBetaService
    {
    }

    private interface IBlockingService
    {
    }

    private interface IFirstLifecycleService
    {
    }

    private interface ISecondLifecycleService
    {
    }

    private interface IThirdLifecycleService
    {
    }

    private interface IFailingLifecycleService
    {
    }

    private interface ITransitiveCoreService
    {
    }

    private sealed class MetadataService : IMetadataService, IFrameworkService
    {
        public string ServiceName => "metadata";

        public IReadOnlyList<Type> RequiredServices { get; } = [typeof(IRequiredDependency)];

        public IReadOnlyList<Type> OptionalServices { get; } = [typeof(IOptionalDependency)];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class PlainService : IPlainService
    {
    }

    private sealed class AlternatePlainService : IPlainService
    {
    }

    private abstract class TestFrameworkService : IFrameworkService
    {
        private readonly IReadOnlyList<Type> _requiredServices;
        private readonly IReadOnlyList<Type> _optionalServices;

        protected TestFrameworkService(string serviceName, IReadOnlyList<Type> requiredServices, IReadOnlyList<Type>? optionalServices = null)
        {
            ServiceName = serviceName;
            _requiredServices = requiredServices;
            _optionalServices = optionalServices ?? [];
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => _requiredServices;

        public IReadOnlyList<Type> OptionalServices => _optionalServices;

        public int InitializeCount { get; private set; }

        public int ShutdownCount { get; private set; }

        public virtual Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            InitializeCount++;
            return Task.CompletedTask;
        }

        public virtual Task ShutdownAsync(CancellationToken cancellationToken)
        {
            ShutdownCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class DependentService : TestFrameworkService, IDependentService
    {
        public DependentService(IReadOnlyList<Type> requiredServices)
            : base("dependent", requiredServices)
        {
        }
    }

    private sealed class TransitiveCoreService : TestFrameworkService, ITransitiveCoreService
    {
        public TransitiveCoreService(IReadOnlyList<Type> requiredServices)
            : base("transitive-core", requiredServices)
        {
        }
    }

    private sealed class OptionalDependentService : TestFrameworkService, IOptionalDependentService
    {
        public OptionalDependentService(IReadOnlyList<Type> optionalServices)
            : base("optional-dependent", [], optionalServices)
        {
        }
    }

    private class OrderedService : TestFrameworkService, IUnrelatedService
    {
        private readonly List<string> _initializeOrder;
        private readonly List<string>? _shutdownOrder;

        public OrderedService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            List<string>? initializeOrder = null,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices)
        {
            _initializeOrder = initializeOrder ?? [];
            _shutdownOrder = shutdownOrder;
        }

        public override Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            _initializeOrder.Add(ServiceName);
            return base.InitializeAsync(context, cancellationToken);
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            _shutdownOrder?.Add(ServiceName);
            return base.ShutdownAsync(cancellationToken);
        }
    }

    private sealed class CyclicAService : TestFrameworkService, ICyclicAService
    {
        public CyclicAService()
            : base("cyclic-a", [typeof(ICyclicBService)])
        {
        }
    }

    private sealed class CyclicBService : TestFrameworkService, ICyclicBService
    {
        public CyclicBService()
            : base("cyclic-b", [typeof(ICyclicAService)])
        {
        }
    }

    private sealed class RootGraphService : OrderedService, IRootGraphService
    {
        public RootGraphService(List<string> order)
            : base("root", [], order)
        {
        }
    }

    private sealed class LeftGraphService : OrderedService, ILeftGraphService
    {
        public LeftGraphService(List<string> order)
            : base("left", [typeof(IRootGraphService)], order)
        {
        }
    }

    private sealed class RightGraphService : OrderedService, IRightGraphService
    {
        public RightGraphService(List<string> order)
            : base("right", [typeof(IRootGraphService)], order)
        {
        }
    }

    private sealed class DependentGraphService : OrderedService, IDependentGraphService
    {
        public DependentGraphService(List<string> order)
            : base("dependent", [typeof(ILeftGraphService), typeof(IRightGraphService)], order)
        {
        }
    }

    private sealed class IndependentAlphaService : OrderedService, IIndependentAlphaService
    {
        public IndependentAlphaService(List<string> order)
            : base("independent-alpha", [], order)
        {
        }
    }

    private sealed class IndependentBetaService : OrderedService, IIndependentBetaService
    {
        public IndependentBetaService(List<string> order)
            : base("independent-beta", [], order)
        {
        }
    }

    private class FirstLifecycleService : OrderedService, IFirstLifecycleService
    {
        public FirstLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            List<string>? initializeOrder = null,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, initializeOrder, shutdownOrder)
        {
        }
    }

    private class SecondLifecycleService : OrderedService, ISecondLifecycleService
    {
        public SecondLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            List<string>? initializeOrder = null,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, initializeOrder, shutdownOrder)
        {
        }
    }

    private sealed class ThirdLifecycleService : OrderedService, IThirdLifecycleService
    {
        public ThirdLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            List<string>? initializeOrder = null,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, initializeOrder, shutdownOrder)
        {
        }
    }

    private sealed class FailingInitializeLifecycleService : OrderedService, IFailingLifecycleService
    {
        private readonly Exception _exception;

        public FailingInitializeLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception,
            List<string>? initializeOrder = null,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, initializeOrder, shutdownOrder)
        {
            _exception = exception;
        }

        public override Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            base.InitializeAsync(context, cancellationToken);
            throw _exception;
        }
    }

    private sealed class CancelThenFailInitializeService : OrderedService, IFailingLifecycleService
    {
        private readonly CancellationTokenSource _cancellation;

        public CancelThenFailInitializeService(CancellationTokenSource cancellation)
            : base("cancel-then-fail", [typeof(IFirstLifecycleService)])
        {
            _cancellation = cancellation;
        }

        public override Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            base.InitializeAsync(context, cancellationToken);
            _cancellation.Cancel();
            throw new InvalidOperationException("Injected initialization failure after concurrent cancellation.");
        }
    }

    private sealed class FailingShutdownFirstLifecycleService : OrderedService, IFirstLifecycleService
    {
        private readonly Exception _exception;

        public FailingShutdownFirstLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, shutdownOrder: shutdownOrder)
        {
            _exception = exception;
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            base.ShutdownAsync(cancellationToken);
            throw _exception;
        }
    }

    private sealed class FailingShutdownSecondLifecycleService : OrderedService, ISecondLifecycleService
    {
        private readonly Exception _exception;

        public FailingShutdownSecondLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception,
            List<string>? shutdownOrder = null)
            : base(serviceName, requiredServices, shutdownOrder: shutdownOrder)
        {
            _exception = exception;
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            base.ShutdownAsync(cancellationToken);
            throw _exception;
        }
    }

    private sealed class CancelOnceShutdownSecondLifecycleService : SecondLifecycleService
    {
        private readonly CancellationTokenSource _cancellation;
        private bool _cancelled;

        public CancelOnceShutdownSecondLifecycleService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            CancellationTokenSource cancellation,
            List<string> shutdownOrder)
            : base(serviceName, requiredServices, shutdownOrder: shutdownOrder)
        {
            _cancellation = cancellation;
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            var shutdown = base.ShutdownAsync(cancellationToken);
            if (!_cancelled)
            {
                _cancelled = true;
                _cancellation.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
            }

            return shutdown;
        }
    }

    private sealed class BlockingService : IBlockingService, IFrameworkService
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string ServiceName => "blocking";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public bool Started { get; private set; }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            Started = true;
            return _release.Task.WaitAsync(cancellationToken);
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public void Complete()
        {
            _release.SetResult();
        }
    }
}
