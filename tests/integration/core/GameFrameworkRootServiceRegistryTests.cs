using GameFrameworkAtGodot.Core;

internal static class GameFrameworkRootServiceRegistryTests
{
    private static readonly string[] DeferredCoreBootTokens =
    [
        "FairyGUI",
        "SoundManager",
        "GameFrameworkAtGodot.ProjectDefault",
        "GameFrameworkAtGodot.Optional",
        "GameFrameworkAtGodot.PlatformSdk",
        "SampleScene",
        "Gameplay",
        "GeekServer",
        "Protobuf"
    ];

    public static void RootBootCreatesRealContextAndRequiredRegistryDescriptors()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(root.Context.Services is ServiceRegistry, "Default root should own the real ServiceRegistry implementation.");
        TestAssert.True(ReferenceEquals(root.Context, root.GetService<IFrameworkContext>()), "Framework context should be resolved through the registry.");
        TestAssert.True(ReferenceEquals(root.Context.Services, root.GetService<IServiceRegistry>()), "Service registry should be resolved through itself.");
        TestAssert.True(ReferenceEquals(root.Diagnostics, root.GetService<IDiagnosticsService>()), "Diagnostics service should be resolved through the registry.");
        root.GetService<IFrameworkDiagnostics>().Info("gf.log.compatibility_probe", "Compatibility facade should write to GF-LOG.");
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IFrameworkContext));
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IServiceRegistry));
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IFrameworkDiagnostics));
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IDiagnosticsService));
        AssertDiagnostic(root.Diagnostics, "gf.boot.booted", FrameworkDiagnosticSeverity.Info);
        AssertDiagnostic(root.Diagnostics, "gf.log.compatibility_probe", FrameworkDiagnosticSeverity.Info);
    }

    public static void RootCoreOnlyBootAvoidsDeferredPackageRequirements()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync().GetAwaiter().GetResult();

        foreach (var descriptor in root.Context.Services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
            TestAssert.True(!descriptor.EditorOnly, "Runtime Core boot descriptors must not be editor-only.");
            var identity = $"{descriptor.ServiceType.FullName} {descriptor.ImplementationType.FullName}";
            foreach (var token in DeferredCoreBootTokens)
            {
                TestAssert.True(!identity.Contains(token, StringComparison.Ordinal), $"Core boot descriptor should not require {token}.");
            }
        }

        AssertNoErrorDiagnostics(root.Diagnostics);
    }

    public static void ExplicitContextRejectsPreRegisteredCoreServiceWithInvalidMetadata()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var root = new FrameworkRootRuntime(context);

        registry.Register<IFrameworkDiagnostics>(
            diagnostics,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false));

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync().GetAwaiter().GetResult());

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.True(
            !registry.Descriptors.Single(descriptor => descriptor.ServiceType == typeof(IFrameworkDiagnostics)).RequiredForCoreBoot,
            "Regression setup should prove invalid pre-registered metadata is not silently accepted.");
        AssertDiagnostic(root.Diagnostics, "gf.boot.invalid_required_core_service", FrameworkDiagnosticSeverity.Error);
        AssertDiagnostic(root.Diagnostics, "gf.boot.boot_failed", FrameworkDiagnosticSeverity.Error);
    }

    public static void ExplicitContextRejectsPreRegisteredCoreServiceInstanceDrift()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var root = new FrameworkRootRuntime(context);

        registry.Register<IFrameworkDiagnostics>(
            new NoOpFrameworkDiagnostics(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync().GetAwaiter().GetResult());

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.True(
            !ReferenceEquals(diagnostics, registry.Get<IFrameworkDiagnostics>()),
            "Regression setup should prove a mismatched pre-registered diagnostics instance is rejected.");
        AssertDiagnostic(root.Diagnostics, "gf.boot.invalid_required_core_service", FrameworkDiagnosticSeverity.Error);
        AssertDiagnostic(root.Diagnostics, "gf.boot.boot_failed", FrameworkDiagnosticSeverity.Error);
    }

    public static void RequiredCoreServiceFailureBlocksRootBootAndPreservesDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var root = new FrameworkRootRuntime(context);
        var failingService = new FailingCoreBootService();

        registry.Register<IFailingCoreBootService>(
            failingService,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync().GetAwaiter().GetResult());

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Failed, StateOf(registry, typeof(IFailingCoreBootService)));
        AssertDiagnostic(root.Diagnostics, "gf.services.initialization_failed", FrameworkDiagnosticSeverity.Error);
        AssertDiagnostic(root.Diagnostics, "gf.boot.boot_failed", FrameworkDiagnosticSeverity.Error);
    }

    public static void RootShutdownDelegatesToRegistryAndPreservesRootNode()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var root = new FrameworkRootRuntime(context);
        var shutdownProbe = new ShutdownProbeService();

        registry.Register<IShutdownProbeService>(
            shutdownProbe,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));

        root.BootAsync().GetAwaiter().GetResult();
        root.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.ShutDown, root.BootState);
        TestAssert.Equal(1, shutdownProbe.ShutdownCount);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, StateOf(registry, typeof(IShutdownProbeService)));
        TestAssert.True(ReferenceEquals(context.Services, root.Context.Services), "Shutdown should preserve the explicit service registry.");
        TestAssert.True(root.Context.Diagnostics is IDiagnosticsService, "Root context should expose GF-LOG as the diagnostics source.");
        AssertDiagnostic(root.Diagnostics, "gf.boot.shutdown_completed", FrameworkDiagnosticSeverity.Info);

        var source = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime",
            "GameFrameworkRoot.cs"));
        TestAssert.True(!source.Contains("Free(", StringComparison.Ordinal), "GameFrameworkRoot shutdown must not free the Autoload root.");
        TestAssert.True(!source.Contains("QueueFree(", StringComparison.Ordinal), "GameFrameworkRoot shutdown must not queue-free the Autoload root.");
        TestAssert.True(source.Contains("FrameworkRootRuntime", StringComparison.Ordinal), "GameFrameworkRoot should delegate service boot to the pure Core runtime.");
        TestAssert.True(!source.Contains("EmptyServiceRegistry", StringComparison.Ordinal), "GameFrameworkRoot should not boot through the placeholder registry.");
    }

    private static void AssertRequiredReadyDescriptor(IServiceRegistry registry, Type serviceType)
    {
        var descriptor = registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, $"{serviceType.Name} should be required for Core boot.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
    }

    private static void AssertDiagnostic(IFrameworkDiagnostics diagnostics, string code, FrameworkDiagnosticSeverity severity)
    {
        var records = ReadRecords(diagnostics);
        TestAssert.True(
            records.Any(record => record.Code == code && record.Severity == severity),
            $"Expected diagnostic {code} with severity {severity}.");
    }

    private static void AssertNoErrorDiagnostics(IFrameworkDiagnostics diagnostics)
    {
        var records = ReadRecords(diagnostics);
        TestAssert.True(
            !records.Any(record => record.Severity == FrameworkDiagnosticSeverity.Error),
            "Core-only boot should not report deferred package errors.");
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> ReadRecords(IFrameworkDiagnostics diagnostics)
    {
        return diagnostics switch
        {
            IDiagnosticsService service => service.Recent(),
            BufferedFrameworkDiagnostics buffered => buffered.Records,
            _ => throw new InvalidOperationException("Diagnostics test helper requires a readable diagnostics implementation.")
        };
    }

    private static ServiceLifecycleState StateOf(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType).State;
    }

    private interface IFailingCoreBootService
    {
    }

    private interface IShutdownProbeService
    {
    }

    private sealed class FailingCoreBootService : IFailingCoreBootService, IFrameworkService
    {
        public string ServiceName => "failing-core-boot";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("required core service failed");
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class ShutdownProbeService : IShutdownProbeService, IFrameworkService
    {
        public string ServiceName => "shutdown-probe";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public int ShutdownCount { get; private set; }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            ShutdownCount++;
            return Task.CompletedTask;
        }
    }
}
