using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class CoreEventBusIntegrationTests
{
    private static readonly string[] DeferredCoreBootTokens =
    [
        "FairyGUI",
        "SoundManager",
        "GameFrameworkAtGodot.ProjectDefault",
        "GameFrameworkAtGodot.Optional",
        "GameFrameworkAtGodot.PlatformSdk",
        "UiService",
        "AudioService",
        "InputService",
        "CameraService",
        "SceneService"
    ];

    public static void CoreOnlyBootRegistersEventBusAsRequiredCoreService()
    {
        var root = BootRoot();
        var eventBus = root.GetService<IEventBus>();
        var descriptor = RequiredDescriptor(root.Context.Services, typeof(IEventBus));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(eventBus is EventBus, "Root should register the pure C# EventBus implementation.");
        TestAssert.True(ReferenceEquals(eventBus, root.Context.Services.Get<IEventBus>()), "IEventBus should resolve from the service registry.");
        TestAssert.Equal(typeof(EventBus), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "IEventBus should be required for Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "IEventBus must be a runtime Core service.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
    }

    public static void EventBusReachesReadyWithoutDeferredPackages()
    {
        var root = BootRoot();
        var eventBus = root.GetService<IEventBus>();

        TestAssert.Equal(0, eventBus.RequiredServices.Count);
        TestAssert.Equal(0, eventBus.OptionalServices.Count);
        TestAssert.Equal(HealthStatus.Degraded, root.GetService<IDiagnosticsService>()
            .GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
            .Status);

        foreach (var descriptor in root.Context.Services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
            TestAssert.True(!descriptor.EditorOnly, "Core-only boot descriptors must not be editor-only.");

            var identity = $"{descriptor.ServiceType.FullName} {descriptor.ImplementationType.FullName}";
            foreach (var token in DeferredCoreBootTokens)
            {
                TestAssert.True(!identity.Contains(token, StringComparison.Ordinal), $"Core boot descriptor should not require {token}.");
            }
        }
    }

    public static void EventBusResolvesThroughFrameworkContextAndRegistry()
    {
        var root = BootRoot();

        TestAssert.True(root.TryGetService<IEventBus>(out var rootResolved), "Root convenience access should resolve IEventBus.");
        var contextResolved = root.Context.Services.Get<IEventBus>();
        var registryResolved = root.GetService<IServiceRegistry>().Get<IEventBus>();

        TestAssert.True(ReferenceEquals(contextResolved, registryResolved), "Context and registry should resolve the same IEventBus instance.");
        TestAssert.True(ReferenceEquals(contextResolved, rootResolved), "Root convenience access should delegate to the registry-owned IEventBus.");
        TestAssert.True(!HasPublicStaticEventBusAccess(typeof(EventBus)), "EventBus should not expose a static singleton access path.");
    }

    public static void EventBusDiagnosticsStayReadableThroughDiagnosticsService()
    {
        var root = BootRoot();
        var eventBus = root.GetService<IEventBus>();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var owner = new object();
        Action<RootEvent> handler = _ => { };

        eventBus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "duplicate-root"));
        TestAssert.Throws<InvalidOperationException>(
            () => eventBus.Subscribe(owner, handler, new EventSubscriptionOptions(diagnosticName: "duplicate-root")));

        eventBus.Subscribe<RootEvent>(
            new object(),
            _ => throw new InvalidOperationException("planned root event failure"),
            new EventSubscriptionOptions(diagnosticName: "throwing-root"));
        eventBus.Publish(new RootEvent("diagnostics", 1, Guid.Parse("11111111-1111-1111-1111-111111111111")));

        eventBus.Subscribe<ShutdownLeakEvent>(
            new object(),
            _ => { },
            new EventSubscriptionOptions(diagnosticName: "shutdown-leak"));
        root.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.ShutDown, root.BootState);
        AssertEventDiagnostic(diagnostics, "gf.event.duplicate_subscription", "duplicate-root");
        AssertEventDiagnostic(diagnostics, "gf.event.handler_failed", "throwing-root");
        AssertEventDiagnostic(diagnostics, "gf.event.undisposed_subscription", "shutdown-leak");
    }

    public static void EventPayloadsAndDiagnosticsRemainPlainData()
    {
        AssertPlainPayload(typeof(RootEvent));
        AssertPlainPayload(typeof(ShutdownLeakEvent));

        var root = BootRoot();
        var eventBus = root.GetService<IEventBus>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        eventBus.Subscribe<RootEvent>(
            new PlainOwner(),
            _ => throw new InvalidOperationException("Godot.Node(/root/Unsafe)"),
            new EventSubscriptionOptions(diagnosticName: "plain-boundary"));
        eventBus.Publish(new RootEvent("plain-data", 2, Guid.Parse("22222222-2222-2222-2222-222222222222")));

        var diagnostic = diagnostics.Recent()
            .Single(record => record.Code == "gf.event.handler_failed" &&
                record.Context.TryGetValue("diagnostic_name", out var diagnosticName) &&
                diagnosticName == "plain-boundary");

        TestAssert.Equal("[redacted]", diagnostic.Context["exception_message"]);
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }

        foreach (var snapshot in eventBus.ActiveSubscriptions)
        {
            AssertSanitized(snapshot.EventType);
            AssertSanitized(snapshot.OwnerType);
            if (snapshot.DiagnosticName is not null)
            {
                AssertSanitized(snapshot.DiagnosticName);
            }
        }
    }

    public static void SprintEvidenceDocumentsCoreEventBusBehavior()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-1-event-bus.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint event bus evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "Core-only");
        RequireEvidence(evidence, "IEventBus");
        RequireEvidence(evidence, "IDiagnosticsService");
        RequireEvidence(evidence, "payload");
        RequireEvidence(evidence, "Godot Editor/headless Godot");
        RequireEvidence(evidence, "Residual risks");
    }

    private static FrameworkRootRuntime BootRoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static ServiceDescriptor RequiredDescriptor(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static bool HasPublicStaticEventBusAccess(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Any(property => typeof(IEventBus).IsAssignableFrom(property.PropertyType) ||
                typeof(EventBus).IsAssignableFrom(property.PropertyType));
        var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Any(field => typeof(IEventBus).IsAssignableFrom(field.FieldType) ||
                typeof(EventBus).IsAssignableFrom(field.FieldType));

        return properties || fields;
    }

    private static void AssertEventDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        string diagnosticName)
    {
        var diagnostic = diagnostics.Recent().Single(record =>
            record.Code == code &&
            record.Context.TryGetValue("diagnostic_name", out var value) &&
            value == diagnosticName);

        TestAssert.Equal("GF-EVENT", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0005"), $"{code} should link ADR-0005.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-005"),
            $"{code} should link the GF-EVENT traceability requirement.");

        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertPlainPayload(Type payloadType)
    {
        foreach (var memberType in PublicMemberTypes(payloadType))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(memberType),
                $"{payloadType.Name} should not expose forbidden runtime object type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return property.PropertyType;
        }

        foreach (var field in payloadType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return field.FieldType;
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        return typeof(Godot.GodotObject).IsAssignableFrom(type) ||
            ContainsForbiddenText(type.FullName ?? type.Name);
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !ContainsForbiddenText(value) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Object(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-upstream", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase),
            $"Value should remain sanitized plain data, got: {value}");
    }

    private static bool ContainsForbiddenText(string value)
    {
        return value.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("PlatformSdk", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("local ai", StringComparison.OrdinalIgnoreCase);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(
            evidence.Contains(expected, StringComparison.Ordinal),
            $"Evidence should mention: {expected}");
    }

    private sealed class PlainOwner
    {
    }

    private readonly record struct RootEvent(string Key, int Count, Guid TraceId);

    private sealed record ShutdownLeakEvent(string Key);
}
