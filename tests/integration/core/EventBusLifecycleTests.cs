using GameFrameworkAtGodot.Core;

internal static class EventBusLifecycleTests
{
    public static void OwnerCleanupDisposesOnlyMatchingOwnerSubscriptions()
    {
        var (bus, _) = CreateBus();
        var ownerA = new LifecycleOwner("owner-a");
        var ownerB = new LifecycleOwner("owner-b");
        var ownerACalls = 0;
        var ownerASecondCalls = 0;
        var ownerBCalls = 0;

        bus.Subscribe<LifecycleEvent>(ownerA, _ => ownerACalls++, new EventSubscriptionOptions(diagnosticName: "owner-a"));
        bus.Subscribe<LifecycleEvent>(ownerA, _ => ownerASecondCalls++, new EventSubscriptionOptions(diagnosticName: "owner-a-second"));
        bus.Subscribe<LifecycleEvent>(ownerB, _ => ownerBCalls++, new EventSubscriptionOptions(diagnosticName: "owner-b"));

        bus.Publish(new LifecycleEvent("before-cleanup"));
        var disposed = bus.DisposeOwnerSubscriptions(ownerA);
        var equalValueOwnerDisposed = bus.DisposeOwnerSubscriptions(new LifecycleOwner("owner-b"));
        var missingOwnerDisposed = bus.DisposeOwnerSubscriptions(new LifecycleOwner("missing"));
        bus.Publish(new LifecycleEvent("after-cleanup"));

        TestAssert.Equal(2, disposed);
        TestAssert.Equal(0, equalValueOwnerDisposed);
        TestAssert.Equal(0, missingOwnerDisposed);
        TestAssert.Equal(1, ownerACalls);
        TestAssert.Equal(1, ownerASecondCalls);
        TestAssert.Equal(2, ownerBCalls);
        TestAssert.True(!bus.HasSubscribers<OtherLifecycleEvent>(), "Cleanup should not create unrelated subscribers.");

        var active = bus.ActiveSubscriptions;
        TestAssert.Equal(1, active.Count);
        TestAssert.Equal(typeof(LifecycleEvent).FullName, active[0].EventType);
        TestAssert.Equal(typeof(LifecycleOwner).FullName, active[0].OwnerType);
        TestAssert.Equal("owner-b", active[0].DiagnosticName);
    }

    public static void ShutdownReportsUndisposedSubscriptionsAndPreventsFutureDispatch()
    {
        var (bus, diagnostics) = CreateBus();
        var owner = new LifecycleOwner("leaked-owner");
        var calls = 0;

        var subscription = bus.Subscribe<LifecycleEvent>(
            owner,
            _ => calls++,
            new EventSubscriptionOptions(diagnosticName: "shutdown-leak"));

        bus.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
        bus.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
        bus.Publish(new LifecycleEvent("after-shutdown"));

        TestAssert.True(subscription.IsDisposed, "Shutdown should dispose active subscription handles.");
        TestAssert.Equal(0, calls);
        TestAssert.Equal(0, bus.ActiveSubscriptions.Count);

        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.undisposed_subscription");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.Equal("GF-EVENT", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Undisposed subscription cleanup should not block boot.");
        TestAssert.Equal(typeof(LifecycleEvent).FullName, diagnostic.Context["event_type"]);
        TestAssert.Equal(typeof(LifecycleOwner).FullName, diagnostic.Context["owner_type"]);
        TestAssert.Equal("shutdown-leak", diagnostic.Context["diagnostic_name"]);
        TestAssert.True(diagnostic.Actions.Count > 0, "Leak diagnostic should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0005"), "Leak diagnostic should link ADR-0005.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0003"), "Leak diagnostic should link ADR-0003.");
    }

    public static void RepeatedLifecycleInitializationDoesNotCreateDuplicateSubscriptions()
    {
        var (bus, diagnostics) = CreateBus();
        var service = new FakeLifecycleService(bus, "repeat-init");

        service.Initialize();
        TestAssert.Throws<InvalidOperationException>(service.Initialize);
        bus.Publish(new LifecycleEvent("after-duplicate"));

        TestAssert.Equal(1, bus.ActiveSubscriptions.Count);
        TestAssert.Equal(1, service.EventCalls);
        SingleDiagnostic(diagnostics, "gf.event.duplicate_subscription");

        service.Shutdown();
        service.Initialize();
        bus.Publish(new LifecycleEvent("after-clean-reinit"));

        TestAssert.Equal(1, bus.ActiveSubscriptions.Count);
        TestAssert.Equal(2, service.EventCalls);
    }

    public static void CleanupAfterPartialFailureIsIdempotent()
    {
        var (bus, _) = CreateBus();
        var service = new FakeLifecycleService(bus, "partial-failure");

        TestAssert.Throws<InvalidOperationException>(() => service.InitializeAndFail());
        TestAssert.True(!service.CurrentSubscriptionDisposed, "Failed initialization should leave an active handle before cleanup.");

        var firstCleanup = bus.DisposeOwnerSubscriptions(service);
        var secondCleanup = bus.DisposeOwnerSubscriptions(service);
        bus.Publish(new LifecycleEvent("after-failure-cleanup"));

        TestAssert.Equal(1, firstCleanup);
        TestAssert.Equal(0, secondCleanup);
        TestAssert.True(service.CurrentSubscriptionDisposed, "Cleanup should mark the partially created handle as disposed.");
        TestAssert.Equal(0, service.EventCalls);
        TestAssert.Equal(0, bus.ActiveSubscriptions.Count);

        service.Initialize();
        service.DisposeOwnedSubscription();
        TestAssert.Equal(0, bus.DisposeOwnerSubscriptions(service));
        bus.Publish(new LifecycleEvent("after-manual-dispose"));
        TestAssert.Equal(0, service.EventCalls);
    }

    public static void UndisposedSubscriptionDiagnosticsAreSanitizedAndActionable()
    {
        var (bus, diagnostics) = CreateBus();

        bus.Subscribe<LifecycleEvent>(
            new LifecycleOwner("sensitive-owner"),
            _ => { },
            new EventSubscriptionOptions(diagnosticName: "lifecycle-cleanup"));

        bus.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.undisposed_subscription");
        TestAssert.True(diagnostic.Context.ContainsKey("subscription_id"), "Leak diagnostic should include subscription id.");
        TestAssert.True(diagnostic.Context.ContainsKey("handler_method"), "Leak diagnostic should include handler method.");
        TestAssert.Equal("lifecycle-cleanup", diagnostic.Context["diagnostic_name"]);
        TestAssert.True(diagnostic.Actions.Count > 0, "Leak diagnostic should include an action.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-005"),
            "Leak diagnostic should link event bus traceability.");

        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    public static void SubscriptionsAreCreatedDuringLifecycleAndNotHotPathUpdates()
    {
        var (bus, _) = CreateBus();
        var service = new FakeLifecycleService(bus, "hot-path");

        service.Update();
        service.Update();
        TestAssert.Equal(0, bus.ActiveSubscriptions.Count);

        service.Initialize();
        for (var index = 0; index < 25; index++)
        {
            service.Update();
        }

        TestAssert.Equal(1, bus.ActiveSubscriptions.Count);
        TestAssert.Equal(1, service.SubscribeCalls);
        TestAssert.Equal(27, service.UpdateCalls);

        bus.Publish(new LifecycleEvent("from-lifecycle"));
        TestAssert.Equal(1, service.EventCalls);

        service.Shutdown();
        TestAssert.Equal(0, bus.ActiveSubscriptions.Count);
    }

    private static (EventBus Bus, DiagnosticsService Diagnostics) CreateBus()
    {
        var diagnostics = new DiagnosticsService();
        var bus = new EventBus();
        bus.InitializeAsync(new FrameworkContext(new ServiceRegistry(), diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return (bus, diagnostics);
    }

    private static FrameworkDiagnosticRecord SingleDiagnostic(
        DiagnosticsService diagnostics,
        string code)
    {
        var matches = diagnostics.Recent().Where(record => record.Code == code).ToArray();
        TestAssert.Equal(1, matches.Length);
        return matches[0];
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("sensitive-owner", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Object(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase),
            $"Diagnostic value should be sanitized plain data, got: {value}");
    }

    private sealed class FakeLifecycleService
    {
        private readonly IEventBus _bus;
        private readonly string _diagnosticName;
        private readonly Action<LifecycleEvent> _handler;
        private IEventSubscription? _subscription;

        public FakeLifecycleService(IEventBus bus, string diagnosticName)
        {
            _bus = bus;
            _diagnosticName = diagnosticName;
            _handler = OnEvent;
        }

        public int EventCalls { get; private set; }

        public int SubscribeCalls { get; private set; }

        public int UpdateCalls { get; private set; }

        public bool CurrentSubscriptionDisposed => _subscription?.IsDisposed == true;

        public void Initialize()
        {
            _subscription = _bus.Subscribe(this, _handler, new EventSubscriptionOptions(diagnosticName: _diagnosticName));
            SubscribeCalls++;
        }

        public void InitializeAndFail()
        {
            Initialize();
            throw new InvalidOperationException("planned lifecycle failure");
        }

        public void Update()
        {
            UpdateCalls++;
        }

        public void Shutdown()
        {
            _bus.DisposeOwnerSubscriptions(this);
            _subscription = null;
        }

        public void DisposeOwnedSubscription()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void OnEvent(LifecycleEvent evt)
        {
            EventCalls++;
        }
    }

    private sealed record LifecycleOwner(string Name);

    private sealed record LifecycleEvent(string Key);

    private sealed record OtherLifecycleEvent(string Key);
}
