using GameFrameworkAtGodot.Core;

internal static class CoreDiagnosticsFailureTests
{
    public static void DuplicateBootEmitsActionableStructuredDiagnostic()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync().GetAwaiter().GetResult();
        root.BootAsync().GetAwaiter().GetResult();

        var duplicate = ReadRecords(root.Diagnostics).Single(record => record.Code == "gf.boot.duplicate_boot");

        AssertStructured(
            duplicate,
            FrameworkDiagnosticSeverity.Warning,
            "GF-BOOT",
            blocksBoot: false);
        TestAssert.Equal(FrameworkBootState.Booted.ToString(), duplicate.Context["boot_state"]);
    }

    public static void ValidationFailuresEmitBlockingStructuredDiagnosticsBeforeInitialization()
    {
        var missingDiagnostics = new BufferedFrameworkDiagnostics();
        var missingRegistry = new ServiceRegistry();
        var dependent = new DependentService([typeof(IMissingRequiredDependency)]);

        missingRegistry.Register<IDependentService>(
            dependent,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() =>
            missingRegistry.InitializeAsync(CreateContext(missingRegistry, missingDiagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(0, dependent.InitializeCount);
        var missingRecord = missingDiagnostics.Records.Single(record => record.Code == "gf.services.missing_required");
        AssertStructured(
            missingRecord,
            FrameworkDiagnosticSeverity.Error,
            "GF-SERVICES",
            blocksBoot: true);
        TestAssert.Equal(typeof(IDependentService).FullName, missingRecord.Context["service_type"]);
        TestAssert.Equal(typeof(IMissingRequiredDependency).FullName, missingRecord.Context["dependency_type"]);

        var cycleDiagnostics = new BufferedFrameworkDiagnostics();
        var cycleRegistry = new ServiceRegistry();
        var cycleA = new CycleAService();
        var cycleB = new CycleBService();

        cycleRegistry.Register<ICycleAService>(cycleA);
        cycleRegistry.Register<ICycleBService>(cycleB);

        TestAssert.Throws<InvalidOperationException>(() =>
            cycleRegistry.InitializeAsync(CreateContext(cycleRegistry, cycleDiagnostics)).GetAwaiter().GetResult());

        TestAssert.Equal(0, cycleA.InitializeCount);
        TestAssert.Equal(0, cycleB.InitializeCount);
        var cycleRecord = cycleDiagnostics.Records.Single(record => record.Code == "gf.services.dependency_cycle");
        AssertStructured(
            cycleRecord,
            FrameworkDiagnosticSeverity.Error,
            "GF-SERVICES",
            blocksBoot: true);
        TestAssert.True(cycleRecord.Context["cycle"].Contains(nameof(ICycleAService), StringComparison.Ordinal), "Cycle context should include the first service.");
        TestAssert.True(cycleRecord.Context["cycle"].Contains(nameof(ICycleBService), StringComparison.Ordinal), "Cycle context should include the second service.");
    }

    public static void PartialBootFailureKeepsDiagnosticsAndHealthReadable()
    {
        var registry = new ServiceRegistry();
        var root = new FrameworkRootRuntime(new FrameworkContext(registry, new BufferedFrameworkDiagnostics()));
        var rollbackFailure = new RollbackFailureService("rollback-fails", [], new InvalidOperationException("rollback boom"));
        var initializeFailure = new FailingInitializeService("initialize-fails", [typeof(IRollbackFailureService)], new InvalidOperationException("init boom"));

        registry.Register<IRollbackFailureService>(
            rollbackFailure,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IFailingInitializeService>(
            initializeFailure,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync().GetAwaiter().GetResult());

        var diagnostics = root.GetService<IDiagnosticsService>();
        var records = diagnostics.Recent();
        var initialization = records.Single(record => record.Code == "gf.services.initialization_failed");
        var rollback = records.Single(record => record.Code == "gf.services.rollback_shutdown_failed");
        var bootFailed = records.Single(record => record.Code == "gf.boot.boot_failed");
        var report = diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        AssertStructured(initialization, FrameworkDiagnosticSeverity.Error, "GF-SERVICES", blocksBoot: true);
        AssertStructured(rollback, FrameworkDiagnosticSeverity.Error, "GF-SERVICES", blocksBoot: true);
        AssertStructured(bootFailed, FrameworkDiagnosticSeverity.Error, "GF-BOOT", blocksBoot: true);
        TestAssert.Equal("initialize-fails", initialization.Context["service_name"]);
        TestAssert.Equal("rollback-fails", rollback.Context["service_name"]);
        TestAssert.Equal(HealthStatus.Failed, report.Status);
        TestAssert.True(report.BlockingDiagnostics.Any(record => record.Code == initialization.Code), "Health report should include initialization failure as blocking.");
        TestAssert.True(report.BlockingDiagnostics.Any(record => record.Code == rollback.Code), "Health report should include rollback failure as blocking.");
    }

    public static void CoreOnlyHealthIsDegradedAndOptionalDefaultAbsenceIsNonBlocking()
    {
        var healthyRoot = new FrameworkRootRuntime();

        healthyRoot.BootAsync().GetAwaiter().GetResult();

        var healthyReport = healthyRoot
            .GetService<IDiagnosticsService>()
            .GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, healthyRoot.BootState);
        TestAssert.Equal(HealthStatus.Degraded, healthyReport.Status);
        TestAssert.Equal(0, healthyReport.BlockingDiagnostics.Count);

        var registry = new ServiceRegistry();
        var rootWithoutDefaultAdapter = new FrameworkRootRuntime(new FrameworkContext(registry, new BufferedFrameworkDiagnostics()));

        registry.Register<IDefaultAdapterProbeService>(
            new DefaultAdapterProbeService([typeof(IMissingDefaultAdapterService)]),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));

        rootWithoutDefaultAdapter.BootAsync().GetAwaiter().GetResult();

        var diagnostics = rootWithoutDefaultAdapter.GetService<IDiagnosticsService>();
        var missingOptionalRecords = diagnostics.Recent()
            .Where(record => record.Code == "gf.services.missing_optional")
            .ToArray();
        var missingOptional = missingOptionalRecords.Single(record =>
            record.Context.TryGetValue("dependency_type", out var dependencyType) &&
            string.Equals(dependencyType, typeof(IMissingDefaultAdapterService).FullName, StringComparison.Ordinal));
        var degradedReport = diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, rootWithoutDefaultAdapter.BootState);
        TestAssert.True(
            missingOptionalRecords.All(record => !record.BlocksBoot),
            "All missing optional service diagnostics should remain non-blocking.");
        AssertStructured(missingOptional, FrameworkDiagnosticSeverity.Warning, "GF-SERVICES", blocksBoot: false);
        TestAssert.Equal(typeof(IMissingDefaultAdapterService).FullName, missingOptional.Context["dependency_type"]);
        TestAssert.Equal(HealthStatus.Degraded, degradedReport.Status);
        TestAssert.Equal(0, degradedReport.BlockingDiagnostics.Count);
    }

    public static void ShutdownFailureEmitsStructuredDiagnosticAndContinuesCleanup()
    {
        var registry = new ServiceRegistry();
        var root = new FrameworkRootRuntime(new FrameworkContext(registry, new BufferedFrameworkDiagnostics()));
        var shutdownFailure = new ShutdownFailureService("shutdown-fails", [], new InvalidOperationException("shutdown boom"));

        registry.Register<IShutdownFailureService>(
            shutdownFailure,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));

        root.BootAsync().GetAwaiter().GetResult();
        root.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        var diagnostics = root.GetService<IDiagnosticsService>();
        var shutdown = diagnostics.Recent().Single(record => record.Code == "gf.services.shutdown_failed");

        TestAssert.Equal(FrameworkBootState.ShutDown, root.BootState);
        TestAssert.Equal(1, shutdownFailure.ShutdownCount);
        AssertStructured(shutdown, FrameworkDiagnosticSeverity.Error, "GF-SERVICES", blocksBoot: false);
        TestAssert.Equal("shutdown-fails", shutdown.Context["service_name"]);
        TestAssert.Equal("shutdown", shutdown.Context["phase"]);
    }

    private static FrameworkContext CreateContext(ServiceRegistry registry, BufferedFrameworkDiagnostics diagnostics)
    {
        return new FrameworkContext(registry, diagnostics);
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

    private static void AssertStructured(
        FrameworkDiagnosticRecord record,
        FrameworkDiagnosticSeverity severity,
        string systemId,
        bool blocksBoot)
    {
        TestAssert.Equal(severity, record.Severity);
        TestAssert.Equal(systemId, record.SystemId);
        TestAssert.Equal(blocksBoot, record.BlocksBoot);
        TestAssert.True(record.Actions.Count > 0, $"{record.Code} should include actionable remediation.");
        TestAssert.True(record.RelatedAdrIds.Count > 0, $"{record.Code} should cite ADR context.");
        TestAssert.True(record.RelatedTraceabilityIds.Count > 0, $"{record.Code} should cite traceability context.");
        TestAssert.True(record.Context.Values.All(value => !value.Contains("Godot.Node(", StringComparison.Ordinal)), $"{record.Code} should not expose Godot object references.");
    }

    private interface IMissingRequiredDependency
    {
    }

    private interface IDependentService
    {
    }

    private interface ICycleAService
    {
    }

    private interface ICycleBService
    {
    }

    private interface IRollbackFailureService
    {
    }

    private interface IFailingInitializeService
    {
    }

    private interface IDefaultAdapterProbeService
    {
    }

    private interface IMissingDefaultAdapterService
    {
    }

    private interface IShutdownFailureService
    {
    }

    private abstract class TestService : IFrameworkService
    {
        private readonly IReadOnlyList<Type> _requiredServices;
        private readonly IReadOnlyList<Type> _optionalServices;

        protected TestService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            IReadOnlyList<Type>? optionalServices = null)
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

    private sealed class DependentService : TestService, IDependentService
    {
        public DependentService(IReadOnlyList<Type> requiredServices)
            : base("dependent", requiredServices)
        {
        }
    }

    private sealed class CycleAService : TestService, ICycleAService
    {
        public CycleAService()
            : base("cycle-a", [typeof(ICycleBService)])
        {
        }
    }

    private sealed class CycleBService : TestService, ICycleBService
    {
        public CycleBService()
            : base("cycle-b", [typeof(ICycleAService)])
        {
        }
    }

    private sealed class RollbackFailureService : TestService, IRollbackFailureService
    {
        private readonly Exception _exception;

        public RollbackFailureService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception)
            : base(serviceName, requiredServices)
        {
            _exception = exception;
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            base.ShutdownAsync(cancellationToken);
            throw _exception;
        }
    }

    private sealed class FailingInitializeService : TestService, IFailingInitializeService
    {
        private readonly Exception _exception;

        public FailingInitializeService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception)
            : base(serviceName, requiredServices)
        {
            _exception = exception;
        }

        public override Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            base.InitializeAsync(context, cancellationToken);
            throw _exception;
        }
    }

    private sealed class DefaultAdapterProbeService : TestService, IDefaultAdapterProbeService
    {
        public DefaultAdapterProbeService(IReadOnlyList<Type> optionalServices)
            : base("default-adapter-probe", [], optionalServices)
        {
        }
    }

    private sealed class ShutdownFailureService : TestService, IShutdownFailureService
    {
        private readonly Exception _exception;

        public ShutdownFailureService(
            string serviceName,
            IReadOnlyList<Type> requiredServices,
            Exception exception)
            : base(serviceName, requiredServices)
        {
            _exception = exception;
        }

        public override Task ShutdownAsync(CancellationToken cancellationToken)
        {
            base.ShutdownAsync(cancellationToken);
            throw _exception;
        }
    }
}
