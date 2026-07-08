using GameFrameworkAtGodot.Core;

internal static class EventBusDiagnosticsTests
{
    public static void DuplicateSubscriptionIsRejectedAndDiagnosed()
    {
        var (bus, diagnostics) = CreateBus();
        var owner = new object();
        var calls = 0;
        Action<SampleEvent> handler = _ => calls++;

        bus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "duplicate-owner"));

        TestAssert.Throws<InvalidOperationException>(
            () => bus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "duplicate-owner")));

        bus.Publish(new SampleEvent("after-duplicate"));

        TestAssert.Equal(1, calls);
        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.duplicate_subscription");
        AssertEventDiagnosticShape(diagnostic, FrameworkDiagnosticSeverity.Warning);
        TestAssert.Equal("GF-EVENT", diagnostic.SystemId);
        TestAssert.Equal("duplicate-owner", diagnostic.Context["diagnostic_name"]);
        TestAssert.Equal(typeof(SampleEvent).FullName, diagnostic.Context["event_type"]);
        TestAssert.Equal(owner.GetType().FullName, diagnostic.Context["owner_type"]);
        TestAssert.True(diagnostic.Context.ContainsKey("handler_method"), "Duplicate diagnostic should include handler method.");
        TestAssert.True(
            diagnostic.Context.ContainsKey("duplicate_subscription_id"),
            "Duplicate diagnostic should include the existing subscription id.");
    }

    public static void AllowDuplicatePermitsIntentionalDuplicatesInDeterministicOrder()
    {
        var (bus, _) = CreateBus();
        var owner = new object();
        var order = new List<string>();
        Action<SampleEvent> handler = _ => order.Add("shared");

        bus.Subscribe(owner, handler);
        bus.Subscribe(owner, handler, new EventSubscriptionOptions(allowDuplicate: true));

        bus.Publish(new SampleEvent("allowed-duplicate"));

        AssertSequence(order, "shared", "shared");
        var report = RequireReport(bus);
        TestAssert.Equal(typeof(SampleEvent).FullName, report.EventType);
        TestAssert.Equal(2, report.HandlerCount);
        TestAssert.Equal(0, report.FailureCount);
        TestAssert.True(report.Elapsed >= TimeSpan.Zero, "Dispatch elapsed time should be non-negative.");
    }

    public static void HandlerExceptionEmitsDiagnosticsAndContinuesDispatch()
    {
        var (bus, diagnostics) = CreateBus();
        var owner = new object();
        var order = new List<string>();

        bus.Subscribe<SampleEvent>(owner, _ => order.Add("first"), new EventSubscriptionOptions(priority: 0, diagnosticName: "first"));
        bus.Subscribe<SampleEvent>(
            owner,
            _ =>
            {
                order.Add("throwing");
                throw new InvalidOperationException("planned failure");
            },
            new EventSubscriptionOptions(priority: 1, diagnosticName: "throwing"));
        bus.Subscribe<SampleEvent>(owner, _ => order.Add("third"), new EventSubscriptionOptions(priority: 2, diagnosticName: "third"));

        bus.Publish(new SampleEvent("handler-failure"));

        AssertSequence(order, "first", "throwing", "third");
        var report = RequireReport(bus);
        TestAssert.Equal(typeof(SampleEvent).FullName, report.EventType);
        TestAssert.Equal(3, report.HandlerCount);
        TestAssert.Equal(1, report.FailureCount);

        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.handler_failed");
        AssertEventDiagnosticShape(diagnostic, FrameworkDiagnosticSeverity.Error);
        TestAssert.Equal("throwing", diagnostic.Context["diagnostic_name"]);
        TestAssert.Equal(typeof(SampleEvent).FullName, diagnostic.Context["event_type"]);
        TestAssert.Equal(typeof(InvalidOperationException).FullName, diagnostic.Context["exception_type"]);
        TestAssert.Equal("planned failure", diagnostic.Context["exception_message"]);
    }

    public static void HandlerFailureDiagnosticIsActionableAndNonBlocking()
    {
        var (bus, diagnostics) = CreateBus();

        bus.Subscribe<SampleEvent>(
            new object(),
            _ => throw new ApplicationException("actionable failure"),
            new EventSubscriptionOptions(diagnosticName: "actionable-handler"));

        bus.Publish(new SampleEvent("actionable"));

        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.handler_failed");
        TestAssert.Equal("gf.event.handler_failed", diagnostic.Code);
        TestAssert.Equal("GF-EVENT", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Event handler failures should not block boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Handler failure diagnostic should include an action.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0005"), "Handler failure diagnostic should link ADR-0005.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Handler failure diagnostic should link ADR-0016.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-005"),
            "Handler failure diagnostic should link the event system traceability id.");
    }

    public static void DispatchReportCapturesNoSubscriberCounts()
    {
        var (bus, _) = CreateBus();

        bus.Publish(new SampleEvent("no-subscribers"));

        var report = RequireReport(bus);
        TestAssert.Equal(typeof(SampleEvent).FullName, report.EventType);
        TestAssert.Equal(0, report.HandlerCount);
        TestAssert.Equal(0, report.FailureCount);
        TestAssert.True(report.Elapsed >= TimeSpan.Zero, "Dispatch elapsed time should be non-negative.");
    }

    public static void DiagnosticsAndReportsRemainSanitizedPlainValues()
    {
        var (bus, diagnostics) = CreateBus();

        bus.Subscribe<SampleEvent>(
            new object(),
            _ => throw new InvalidOperationException("Godot.Node(/root/Unsafe)"),
            new EventSubscriptionOptions(diagnosticName: "sanitize-handler"));

        bus.Publish(new SampleEvent("sanitize"));

        var diagnostic = SingleDiagnostic(diagnostics, "gf.event.handler_failed");
        TestAssert.Equal("[redacted]", diagnostic.Context["exception_message"]);
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }

        var report = RequireReport(bus);
        TestAssert.Equal(typeof(SampleEvent).FullName, report.EventType);
        TestAssert.Equal(1, report.HandlerCount);
        TestAssert.Equal(1, report.FailureCount);
        TestAssert.True(report.Elapsed >= TimeSpan.Zero, "Dispatch elapsed time should be non-negative.");
        AssertSanitized(report.EventType);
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

    private static EventDispatchReport RequireReport(IEventBus bus)
    {
        TestAssert.True(bus.LastDispatchReport is not null, "Event bus should record the latest dispatch report.");
        return bus.LastDispatchReport!;
    }

    private static void AssertEventDiagnosticShape(
        FrameworkDiagnosticRecord diagnostic,
        FrameworkDiagnosticSeverity severity)
    {
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Event bus diagnostics should not block boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Event bus diagnostics should include at least one action.");
        TestAssert.True(diagnostic.Context.Count > 0, "Event bus diagnostics should include plain context.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0005"), "Event bus diagnostics should link ADR-0005.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Event bus diagnostics should link ADR-0016.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-005"),
            "Event bus diagnostics should link the event system traceability id.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Object(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase),
            $"Diagnostic value should be sanitized plain data, got: {value}");
    }

    private sealed record SampleEvent(string Key);
}
