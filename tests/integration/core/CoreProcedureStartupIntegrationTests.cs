using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class CoreProcedureStartupIntegrationTests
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
        "SceneService",
        "ResourceLoader",
        "PackedScene"
    ];

    public static void CoreOnlyBootRegistersProcedureServiceAfterFoundationServices()
    {
        var root = BootRoot();
        var procedure = root.GetService<IProcedureService>();
        var descriptor = RequiredDescriptor(root.Context.Services, typeof(IProcedureService));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(procedure is ProcedureService, "Root should register the pure C# ProcedureService implementation.");
        TestAssert.True(ReferenceEquals(procedure, root.Context.Services.Get<IProcedureService>()), "IProcedureService should resolve from the service registry.");
        TestAssert.Equal(typeof(ProcedureService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "IProcedureService should be required for Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "IProcedureService must be a runtime Core service.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(ProcedureServiceState.Ready, procedure.State);
        TestAssert.True(
            IndexOf(root.Context.Services, typeof(IProcedureService)) > IndexOf(root.Context.Services, typeof(IEventBus)),
            "Procedure service should be registered after Foundation services are available.");
    }

    public static void CoreOnlyBootStartsProcedureAndEntersIdleWithoutDeferredPackages()
    {
        var root = BootRoot();
        var procedure = root.GetService<IProcedureService>();

        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, procedure.State);
        TestAssert.True(
            procedure.Procedures.Any(procedureDescriptor =>
                procedureDescriptor.ProcedureId == FrameworkProcedureIds.Idle &&
                procedureDescriptor.Category == FrameworkPackageCategory.Core &&
                procedureDescriptor.RequiredForCoreBoot),
            "Core-only boot should register framework.idle as the required built-in Procedure.");

        foreach (var descriptor in root.Context.Services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
            TestAssert.True(!descriptor.EditorOnly, "Core boot descriptors must not be editor-only.");

            var identity = $"{descriptor.ServiceType.FullName} {descriptor.ImplementationType.FullName}";
            foreach (var token in DeferredCoreBootTokens)
            {
                TestAssert.True(!identity.Contains(token, StringComparison.Ordinal), $"Core boot descriptor should not require {token}.");
            }
        }
    }

    public static void ProcedureServiceResolvesThroughFrameworkContextAndRegistry()
    {
        var root = BootRoot();

        TestAssert.True(root.TryGetService<IProcedureService>(out var rootResolved), "Root convenience access should resolve IProcedureService.");
        var contextResolved = root.Context.Services.Get<IProcedureService>();
        var registryResolved = root.GetService<IServiceRegistry>().Get<IProcedureService>();

        TestAssert.True(ReferenceEquals(contextResolved, registryResolved), "Context and registry should resolve the same IProcedureService instance.");
        TestAssert.True(ReferenceEquals(contextResolved, rootResolved), "Root convenience access should delegate to the registry-owned IProcedureService.");
        TestAssert.True(!HasPublicStaticProcedureAccess(typeof(ProcedureService)), "ProcedureService should not expose a static singleton access path.");

        var procedureSource = RuntimeSource("ProcedureService.cs");
        var runtimeSource = RuntimeSource("FrameworkRootRuntime.cs");
        TestAssert.True(!procedureSource.Contains("GameFrameworkRoot.Instance", StringComparison.Ordinal), "ProcedureService must not resolve through GameFrameworkRoot.Instance.");
        TestAssert.True(!runtimeSource.Contains("GameFrameworkRoot.Instance", StringComparison.Ordinal), "Root runtime service wiring must use the framework context and registry.");
    }

    public static void ProcedureStartupDiagnosticsRemainReadableAfterShutdown()
    {
        var root = BootRoot();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.default_start_absent");

        AssertProcedureDiagnostic(diagnostic);
        TestAssert.Equal(FrameworkProcedureIds.Idle, diagnostic.Context["procedure_id"]);

        root.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.ShutDown, root.BootState);
        var persisted = SingleDiagnostic(diagnostics, "gf.procedure.default_start_absent");
        AssertProcedureDiagnostic(persisted);
        TestAssert.Equal(FrameworkProcedureIds.Idle, persisted.Context["procedure_id"]);
    }

    public static void ProcedureStartupEventsAndDiagnosticsRemainPlainData()
    {
        AssertPlainPayload(typeof(ProcedureChangedEvent));
        AssertPlainPayload(typeof(EventDispatchReport));

        var root = BootRoot();
        var eventBus = root.GetService<IEventBus>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        TestAssert.True(eventBus.LastDispatchReport is not null, "Procedure startup should publish through IEventBus.");
        TestAssert.Equal(typeof(ProcedureChangedEvent).FullName, eventBus.LastDispatchReport!.EventType);
        TestAssert.Equal(0, eventBus.LastDispatchReport.FailureCount);
        AssertSanitized(eventBus.LastDispatchReport.EventType);

        var diagnostic = SingleDiagnostic(diagnostics, "gf.procedure.default_start_absent");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
            TestAssert.True(!value.Contains("res://", StringComparison.OrdinalIgnoreCase), "Procedure startup diagnostics should not expose raw resource paths.");
        }
    }

    public static void SprintEvidenceDocumentsProcedureStartupBehavior()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-1-procedure-startup.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint Procedure startup evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "IProcedureService");
        RequireEvidence(evidence, "framework.idle");
        RequireEvidence(evidence, "gf.procedure.default_start_absent");
        RequireEvidence(evidence, "ProcedureChangedEvent");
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

    private static int IndexOf(IServiceRegistry registry, Type serviceType)
    {
        var descriptors = registry.Descriptors;
        for (var index = 0; index < descriptors.Count; index++)
        {
            if (descriptors[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        throw new InvalidOperationException($"Service descriptor not found: {serviceType.FullName}");
    }

    private static bool HasPublicStaticProcedureAccess(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Any(property => typeof(IProcedureService).IsAssignableFrom(property.PropertyType) ||
                typeof(ProcedureService).IsAssignableFrom(property.PropertyType));
        var fields = type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Any(field => typeof(IProcedureService).IsAssignableFrom(field.FieldType) ||
                typeof(ProcedureService).IsAssignableFrom(field.FieldType));

        return properties || fields;
    }

    private static string RuntimeSource(string fileName)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime",
            fileName));
    }

    private static FrameworkDiagnosticRecord SingleDiagnostic(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Single(record => record.Code == code);
    }

    private static void AssertProcedureDiagnostic(FrameworkDiagnosticRecord diagnostic)
    {
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.Equal("GF-PROCEDURE", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{diagnostic.Code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{diagnostic.Code} should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0004"), $"{diagnostic.Code} should link ADR-0004.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-004"),
            $"{diagnostic.Code} should link the GF-PROCEDURE traceability requirement.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-game-concept-008"),
            $"{diagnostic.Code} should link the C# test verification requirement.");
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
            value.Contains("Input Helper", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("Phantom Camera", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("local ai", StringComparison.OrdinalIgnoreCase);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(
            evidence.Contains(expected, StringComparison.Ordinal),
            $"Evidence should mention: {expected}");
    }
}
