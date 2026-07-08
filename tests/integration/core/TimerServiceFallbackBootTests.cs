using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class TimerServiceFallbackBootTests
{
    public static void RootRegistersFallbackTimerServiceAsCoreReplaceableSlot()
    {
        var root = CreateFallbackRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var timerService = root.GetService<ITimerService>();
        var descriptor = Descriptor(root, typeof(ITimerService));
        var schedule = timerService.ScheduleNextFrame((_, _) => ValueTask.CompletedTask);
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.timer.scheduler.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(timerService is FallbackTimerService, "Explicit fallback runtime should expose a Core fallback timer service when no concrete scheduler is registered.");
        TestAssert.Equal(typeof(FallbackTimerService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback timer service should be an explicit replaceable scheduler slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Timer fallback stays non-required so missing scheduler does not block unrelated Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback timer service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback timer service should initialize after diagnostics.");
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, schedule.Status);
        TestAssert.True(!schedule.Succeeded, "Fallback timer scheduling should not claim callback dispatch readiness.");
        TestAssert.Equal("GF-TIMER", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete timer scheduler must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(ITimerService)).State);
    }

    public static void ConcreteTimerSchedulerCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingTimerService("GF-TIMER-CONCRETE");
        var root = CreateFallbackRuntime(new TimerSchedulerStartupExtension(replacement));

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<ITimerService>();
        var descriptor = Descriptor(root, typeof(ITimerService));
        var schedule = resolved.ScheduleOnce(TimeSpan.FromMilliseconds(1), (_, _) => ValueTask.CompletedTask);

        TestAssert.True(ReferenceEquals(replacement, resolved), "Concrete timer scheduler should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingTimerService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackTimerService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit timer slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Concrete timer scheduler replacement should not become a new mandatory boot dependency in Story 001.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(TimerScheduleStatus.Scheduled, schedule.Status);
        TestAssert.True(schedule.Succeeded, "Tracking scheduler should prove replacement can accept timer requests.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void TimerSchedulerReplacementAfterRuntimeReadyIsRejected()
    {
        var root = CreateFallbackRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<ITimerService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<ITimerService>(new TrackingTimerService("GF-TIMER-LATE"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<ITimerService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackTimerService), Descriptor(root, typeof(ITimerService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(ITimerService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteTimerSchedulerIsMissing()
    {
        var root = CreateFallbackRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var result = root.GetService<ITimerService>().SetGameplayPaused(paused: true, "core-only smoke");
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, result.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-TIMER"),
            "Fallback timer diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(ITimerService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave ITimerService ready even without a concrete scheduler.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static FrameworkRootRuntime CreateFallbackRuntime(params IFrameworkStartupExtension[] startupExtensions)
    {
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: startupExtensions,
            timerService: new FallbackTimerService());
    }

    private sealed class TimerSchedulerStartupExtension : IFrameworkStartupExtension
    {
        private readonly ITimerService _service;

        public TimerSchedulerStartupExtension(ITimerService service)
        {
            _service = service;
        }

        public string ExtensionId => "core.timer.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.Core;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.Core,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            _ = procedureService;
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["gf.timer"],
                "Concrete timer scheduler registered for lifecycle tests.");
        }
    }

    private sealed class TrackingTimerService : ITimerService
    {
        private readonly List<TimerInfo> _timers = [];

        public TrackingTimerService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public TimerFallbackStatus FallbackStatus => TimerFallbackStatus.ConcreteScheduler;

        public FrameworkTimeState TimeState => new(false, 1d, [], TimerFallbackStatus.ConcreteScheduler);

        public IReadOnlyList<TimerInfo> ActiveTimers => _timers.ToArray();

        public TimerHealthSnapshot HealthSnapshot => new(
            _timers.Count,
            pausedOwnerCount: 0,
            pausedScopeCount: 0,
            gameplayPaused: false,
            gameplayTimeScale: 1d,
            overdueTimerCount: 0,
            callbackFailureCount: 0,
            TimerFallbackStatus.ConcreteScheduler);

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _timers.Clear();
            return Task.CompletedTask;
        }

        public TimerScheduleResult ScheduleOnce(TimeSpan delay, TimerCallback callback, TimerScheduleOptions? options = null)
        {
            return Schedule(delay, TimeSpan.Zero, repeating: false, options ?? new TimerScheduleOptions());
        }

        public TimerScheduleResult ScheduleRepeating(TimeSpan interval, TimerCallback callback, TimerScheduleOptions? options = null)
        {
            return Schedule(interval, interval, repeating: true, options ?? new TimerScheduleOptions());
        }

        public TimerScheduleResult ScheduleNextFrame(TimerCallback callback, TimerScheduleOptions? options = null)
        {
            return Schedule(TimeSpan.Zero, TimeSpan.Zero, repeating: false, options ?? new TimerScheduleOptions());
        }

        public TimerCommandResult Cancel(TimerHandle handle)
        {
            return new TimerCommandResult(TimerCommandStatus.Applied, handle, ownerId: null, gameplayTimeScale: null, errorCode: null, "Timer cancelled.");
        }

        public TimerCommandResult CancelOwner(string ownerId)
        {
            return new TimerCommandResult(TimerCommandStatus.Applied, handle: null, ownerId, gameplayTimeScale: null, errorCode: null, "Owner timers cancelled.");
        }

        public TimerCommandResult SetGameplayPaused(bool paused, string? reason = null)
        {
            _ = paused;
            _ = reason;
            return new TimerCommandResult(TimerCommandStatus.Applied, handle: null, ownerId: null, gameplayTimeScale: null, errorCode: null, "Gameplay pause applied.");
        }

        public TimerCommandResult SetOwnerPaused(string ownerId, bool paused)
        {
            _ = paused;
            return new TimerCommandResult(TimerCommandStatus.Applied, handle: null, ownerId, gameplayTimeScale: null, errorCode: null, "Owner pause applied.");
        }

        public TimerCommandResult SetGameplayTimeScale(double timeScale, string? reason = null)
        {
            _ = reason;
            return new TimerCommandResult(TimerCommandStatus.Applied, handle: null, ownerId: null, timeScale, errorCode: null, "Gameplay time scale applied.");
        }

        public bool TryGetInfo(TimerHandle handle, out TimerInfo info)
        {
            info = _timers.SingleOrDefault(timer => timer.Handle == handle)!;
            return info is not null;
        }

        public ValueTask<TimerTickResult> TickAsync(
            FrameworkClock clock,
            TimeSpan delta,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new TimerTickResult(
                clock,
                delta,
                delta,
                dispatchCount: 0,
                activeTimerCount: _timers.Count,
                overdueTimerCount: 0,
                callbackBudgetExhausted: false));
        }

        private TimerScheduleResult Schedule(TimeSpan delay, TimeSpan interval, bool repeating, TimerScheduleOptions options)
        {
            var handle = TimerHandle.New();
            _timers.Add(new TimerInfo(
                handle,
                options.OwnerId,
                options.Clock,
                options.PausePolicy,
                delay,
                interval,
                delay,
                repeating,
                TimerLifecycleState.Scheduled));
            return TimerScheduleResult.Scheduled(handle, delay, interval, repeating, options);
        }
    }
}
