using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class ObjectPoolOwnerDiagnosticsTests
{
    public static void OwnerCleanupReturnsOwnedLeasesAndCancelsOwnedTimers()
    {
        var harness = CreateHarness();
        var returnedEvents = new List<PoolItemReturnedEvent>();
        var timerOwnerEvents = new List<TimerOwnerCancelledEvent>();
        harness.Events.Subscribe<PoolItemReturnedEvent>(new object(), returnedEvents.Add);
        harness.Events.Subscribe<TimerOwnerCancelledEvent>(new object(), timerOwnerEvents.Add);
        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.cleanup", typeof(TrackedPooledItem), maxCapacity: 4));
        _ = harness.Pools.PrewarmAsync("pool.owner.cleanup", 2).GetAwaiter().GetResult();
        _ = harness.Timer.ScheduleOnce(TimeSpan.FromSeconds(30), NoOpTimer, TimerOptions("procedure.boot"));
        _ = harness.Timer.ScheduleOnce(TimeSpan.FromSeconds(30), NoOpTimer, TimerOptions("procedure.other"));

        var bootA = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.cleanup", new PoolRentOptions("procedure.boot")));
        var bootB = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.cleanup", new PoolRentOptions("procedure.boot")));
        var other = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.cleanup", new PoolRentOptions("procedure.other")));
        var cleanup = harness.Pools.ReturnOwner("procedure.boot", new PoolReturnOptions(PoolReturnReason.ProcedureExit));

        TestAssert.Equal(PoolCommandStatus.OwnerReturned, cleanup.Status);
        TestAssert.Equal(2, cleanup.AffectedCount);
        TestAssert.True(harness.Pools.TryGetSnapshot("pool.owner.cleanup", out var snapshot), "Owner cleanup pool should expose a snapshot.");
        TestAssert.Equal(1, snapshot.RentedCount);
        TestAssert.Equal(1, snapshot.OwnerCount);
        TestAssert.Equal(0, snapshot.LeakCandidateCount);
        TestAssert.True(
            harness.Timer.ActiveTimers.All(timer => timer.OwnerId != "procedure.boot"),
            "ReturnOwner should cancel GF-TIMER handles scoped to the same owner token when a timer service is available.");
        TestAssert.True(
            harness.Timer.ActiveTimers.Any(timer => timer.OwnerId == "procedure.other"),
            "ReturnOwner should leave unrelated timer owners active.");
        TestAssert.Equal(2, returnedEvents.Count(evt => evt.OwnerId == "procedure.boot" && evt.Reason == PoolReturnReason.ProcedureExit));
        TestAssert.Equal("procedure.boot", timerOwnerEvents.Single(evt => evt.OwnerId == "procedure.boot").OwnerId);
        TestAssert.Equal("procedure.boot", bootA.OwnerId);
        TestAssert.Equal("procedure.boot", bootB.OwnerId);
        TestAssert.Equal("procedure.other", other.OwnerId);
    }

    public static void DiagnosticsCoverOwnerInvalidReturnOverflowResetTransientTrimAndDispose()
    {
        var harness = CreateHarness();
        var retiredEvents = new List<PoolItemRetiredEvent>();
        var rentFailures = new List<PoolRentFailedEvent>();
        var leaks = new List<PoolLeakDetectedEvent>();
        var disposed = new List<PoolDisposedEvent>();
        harness.Events.Subscribe<PoolItemRetiredEvent>(new object(), retiredEvents.Add);
        harness.Events.Subscribe<PoolRentFailedEvent>(new object(), rentFailures.Add);
        harness.Events.Subscribe<PoolLeakDetectedEvent>(new object(), leaks.Add);
        harness.Events.Subscribe<PoolDisposedEvent>(new object(), disposed.Add);

        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.diagnostics", typeof(TrackedPooledItem), maxCapacity: 2));
        var missingOwner = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.diagnostics"));
        TestAssert.True(harness.Pools.TryGetSnapshot("pool.owner.diagnostics", out var missingOwnerSnapshot), "Missing-owner rent should expose a snapshot.");
        TestAssert.Equal(1, missingOwnerSnapshot.LeakCandidateCount);

        var firstReturn = harness.Pools.Return(missingOwner);
        var doubleReturn = harness.Pools.Return(missingOwner);
        var wrongPool = harness.Pools.Return(new PoolLease<TrackedPooledItem>(
            new PoolHandle("pool.owner.unknown", itemId: 1, generation: 1),
            new TrackedPooledItem(),
            ownerId: "procedure.boot",
            isTransientUnpooled: false));

        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.reset_failure", typeof(TrackedPooledItem), maxCapacity: 1));
        var resetLease = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.reset_failure", new PoolRentOptions("procedure.boot")));
        resetLease.Instance.FailNextReset = true;
        var resetReturn = harness.Pools.Return(resetLease);

        _ = harness.Pools.RegisterPool(CreateDescriptor(
            "pool.owner.capacity",
            typeof(TrackedPooledItem),
            maxCapacity: 1,
            overflowPolicy: PoolOverflowPolicy.FailFast));
        _ = harness.Pools.PrewarmAsync("pool.owner.capacity", 1).GetAwaiter().GetResult();
        _ = harness.Pools.Rent<TrackedPooledItem>("pool.owner.capacity", new PoolRentOptions("procedure.boot"));
        var overflow = harness.Pools.Rent<TrackedPooledItem>("pool.owner.capacity", new PoolRentOptions("procedure.boot"));

        _ = harness.Pools.RegisterPool(CreateDescriptor(
            "pool.owner.transient",
            typeof(TrackedPooledItem),
            maxCapacity: 1,
            overflowPolicy: PoolOverflowPolicy.RentTransientUnpooled));
        _ = harness.Pools.PrewarmAsync("pool.owner.transient", 1).GetAwaiter().GetResult();
        _ = harness.Pools.Rent<TrackedPooledItem>("pool.owner.transient", new PoolRentOptions("procedure.boot"));
        var transientLease = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.transient", new PoolRentOptions("procedure.boot")));
        var transientReturn = harness.Pools.Return(transientLease);

        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.trim", typeof(TrackedPooledItem), initialCapacity: 2, maxCapacity: 2));
        _ = harness.Pools.PrewarmAsync("pool.owner.trim", 2).GetAwaiter().GetResult();
        var trim = harness.Pools.Trim("pool.owner.trim", new PoolTrimOptions(targetAvailableCount: 1));

        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.dispose", typeof(TrackedPooledItem), maxCapacity: 1));
        _ = harness.Pools.Rent<TrackedPooledItem>("pool.owner.dispose", new PoolRentOptions("procedure.boot"));
        var dispose = harness.Pools.DisposePool("pool.owner.dispose");

        TestAssert.Equal(PoolCommandStatus.Returned, firstReturn.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, doubleReturn.Status);
        TestAssert.Equal(PoolCommandStatus.PoolNotFound, wrongPool.Status);
        TestAssert.Equal(PoolCommandStatus.Returned, resetReturn.Status);
        TestAssert.Equal(PoolCommandStatus.CapacityExhausted, overflow.Status);
        TestAssert.Equal(PoolCommandStatus.Returned, transientReturn.Status);
        TestAssert.Equal(PoolCommandStatus.Trimmed, trim.Status);
        TestAssert.Equal(PoolCommandStatus.Disposed, dispose.Status);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.owner.missing", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.lease.invalid", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.not_found", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.return.reset_failed", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.capacity_exhausted", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.rent.transient", FrameworkDiagnosticSeverity.Info);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.item.retired", FrameworkDiagnosticSeverity.Info);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.leak.detected", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(harness.Diagnostics, "gf.pool.disposed", FrameworkDiagnosticSeverity.Info);
        TestAssert.True(retiredEvents.Any(evt => evt.RetireReason == "reset_failed"), "Reset failure should publish a retire event.");
        TestAssert.True(retiredEvents.Any(evt => evt.RetireReason == "transient_return" && evt.WasTransientUnpooled), "Transient return should publish a retire event.");
        TestAssert.True(retiredEvents.Any(evt => evt.RetireReason == "trim"), "Trim should publish a retire event.");
        TestAssert.Equal(1, rentFailures.Count(evt => evt.Status == PoolCommandStatus.CapacityExhausted));
        TestAssert.Equal(1, leaks.Count(evt => evt.PoolId == "pool.owner.dispose" && evt.RentedCount == 1));
        TestAssert.Equal(1, disposed.Count(evt => evt.PoolId == "pool.owner.dispose" && evt.RentedLeakCount == 1));
    }

    public static void PoolEventsUseTypedPlainPayloadsAndStableIds()
    {
        var harness = CreateHarness();
        var events = new List<object>();
        harness.Events.Subscribe<PoolRegisteredEvent>(new object(), evt => events.Add(evt));
        harness.Events.Subscribe<PoolPrewarmStartedEvent>(new object(), evt => events.Add(evt));
        harness.Events.Subscribe<PoolPrewarmCompletedEvent>(new object(), evt => events.Add(evt));
        harness.Events.Subscribe<PoolItemRentedEvent>(new object(), evt => events.Add(evt));
        harness.Events.Subscribe<PoolItemReturnedEvent>(new object(), evt => events.Add(evt));
        harness.Events.Subscribe<PoolDisposedEvent>(new object(), evt => events.Add(evt));

        _ = harness.Pools.RegisterPool(CreateDescriptor("pool.owner.events", typeof(TrackedPooledItem), maxCapacity: 1));
        _ = harness.Pools.PrewarmAsync("pool.owner.events", 1).GetAwaiter().GetResult();
        var lease = RequireLease(harness.Pools.Rent<TrackedPooledItem>("pool.owner.events", new PoolRentOptions("ui.loading")));
        _ = harness.Pools.Return(lease, new PoolReturnOptions(PoolReturnReason.UiClosed));
        _ = harness.Pools.DisposePool("pool.owner.events");

        TestAssert.True(events.Any(evt => evt is PoolRegisteredEvent registered && registered.PoolId == "pool.owner.events"), "Pool registration event should be typed.");
        TestAssert.True(events.Any(evt => evt is PoolPrewarmStartedEvent), "Prewarm start event should be typed.");
        TestAssert.True(events.Any(evt => evt is PoolPrewarmCompletedEvent completed && completed.Status == PoolCommandStatus.Warmed), "Prewarm completion event should be typed.");
        TestAssert.True(events.Any(evt => evt is PoolItemRentedEvent rented && rented.OwnerId == "ui.loading"), "Rent event should include a stable owner id.");
        TestAssert.True(events.Any(evt => evt is PoolItemReturnedEvent returned && returned.Reason == PoolReturnReason.UiClosed), "Return event should include a stable reason.");
        TestAssert.True(events.Any(evt => evt is PoolDisposedEvent disposedEvent && disposedEvent.PoolId == "pool.owner.events"), "Dispose event should be typed.");
        foreach (var evt in events)
        {
            AssertPlainPoolEventPayload(evt);
        }
    }

    private static ObjectPoolHarness CreateHarness()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var events = new EventBus();
        var timer = new TimerService();
        var pools = new ObjectPoolService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            events,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<ITimerService>(
            timer,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.Register<IObjectPoolService>(
            pools,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(new FrameworkContext(registry, diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return new ObjectPoolHarness(pools, timer, events, diagnostics);
    }

    private static ObjectPoolDescriptor CreateDescriptor(
        string poolId,
        Type itemType,
        int initialCapacity = 0,
        int maxCapacity = 4,
        PoolOverflowPolicy overflowPolicy = PoolOverflowPolicy.ExpandUntilMax,
        PoolResetPolicy resetPolicy = PoolResetPolicy.TryResetOnReturn)
    {
        return new ObjectPoolDescriptor(
            poolId,
            PoolObjectKind.ManagedObject,
            itemType,
            resourceKey: null,
            initialCapacity,
            maxCapacity,
            overflowPolicy,
            resetPolicy,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.Core);
    }

    private static PoolLease<T> RequireLease<T>(PoolRentResult<T> result) where T : class
    {
        TestAssert.Equal(PoolCommandStatus.Rented, result.Status);
        TestAssert.True(result.Lease is not null, "Successful rent should expose a lease.");
        return result.Lease!;
    }

    private static ValueTask NoOpTimer(TimerCallbackContext context, CancellationToken cancellationToken)
    {
        _ = context;
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.CompletedTask;
    }

    private static TimerScheduleOptions TimerOptions(string ownerId)
    {
        return new TimerScheduleOptions(ownerId, FrameworkClock.RealtimeUnscaled);
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity)
    {
        var matches = diagnostics.Recent().Where(record => record.Code == code).ToArray();
        TestAssert.True(
            matches.Length > 0,
            $"Expected diagnostic {code}. Actual diagnostics: {string.Join(", ", diagnostics.Recent().Select(record => record.Code))}.");
        var diagnostic = matches[^1];
        TestAssert.Equal("GF-POOL", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include an actionable remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0014"), $"{code} should link ADR-0014.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), $"{code} should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-016"), $"{code} should link GF-POOL traceability.");
        TestAssert.True(diagnostic.Context.Count > 0, $"{code} should include plain context.");
        return diagnostic;
    }

    private static void AssertPlainPoolEventPayload(object evt)
    {
        var type = evt.GetType();
        foreach (var property in type.GetProperties())
        {
            var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            TestAssert.True(
                propertyType.IsPrimitive ||
                propertyType == typeof(string) ||
                propertyType == typeof(PoolHandle) ||
                propertyType.IsEnum,
                $"{type.Name}.{property.Name} should remain a plain object-pool event payload type.");
        }
    }

    private sealed record ObjectPoolHarness(
        ObjectPoolService Pools,
        TimerService Timer,
        EventBus Events,
        DiagnosticsService Diagnostics);

    private sealed class TrackedPooledItem : IPooledObject, IDisposable
    {
        public bool FailNextReset { get; set; }

        public bool Disposed { get; private set; }

        public void OnRent(PoolRentContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
        }

        public bool TryResetOnReturn(PoolReturnContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (!FailNextReset)
            {
                return true;
            }

            FailNextReset = false;
            return false;
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }
}
