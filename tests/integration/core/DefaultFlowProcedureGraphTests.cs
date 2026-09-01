using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class DefaultFlowProcedureGraphTests
{
    private static readonly string[] ForbiddenRuntimeTokens =
    [
        "GameFrameworkRoot",
        "SceneTree",
        "ResourceLoader",
        "PackedScene",
        "GodotObject",
        "Godot.Node",
        "Godot.Resource",
        "FairyGUI",
        "SoundManager",
        "PlatformSdk"
    ];

    public static void DefaultFlowGraphDefinesStableProjectDefaultProcedureIds()
    {
        var graph = DefaultFlowProcedureGraph.CreateDefault();

        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, graph.StartProcedureId);
        AssertSequence(
            graph.ProcedureIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);
        TestAssert.Equal(DefaultFlowProcedureIds.ConfigSettings, graph.Steps[0].NextProcedureId);
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, graph.Steps[1].NextProcedureId);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, graph.Steps[2].NextProcedureId);
        TestAssert.True(graph.Steps[3].NextProcedureId is null, "Enter-main should be the terminal graph step in this slice.");

        foreach (var descriptor in graph.Descriptors)
        {
            TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
            TestAssert.True(!descriptor.RequiredForCoreBoot, "Default flow Procedures must remain removable from Core boot.");
            if (descriptor.ProcedureId == DefaultFlowProcedureIds.ConfigSettings)
            {
                TestAssert.Equal(2, descriptor.RequiredServices.Count);
                TestAssert.Equal(typeof(IConfigService), descriptor.RequiredServices[0]);
                TestAssert.Equal(typeof(IDefaultStartupSettingsState), descriptor.RequiredServices[1]);
            }
            else
            {
                TestAssert.Equal(0, descriptor.RequiredServices.Count);
            }

            TestAssert.Equal(1, descriptor.OptionalServices.Count);
            TestAssert.Equal(typeof(IDiagnosticsService), descriptor.OptionalServices[0]);
            TestAssert.Equal(typeof(IProcedure), descriptor.ImplementationType);
        }
    }

    public static void DefaultFlowRegistersThroughProcedureContractAfterCoreServicesReady()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        IProcedureService procedureService = new ProcedureService();

        procedureService.InitializeAsync(CreateContext(diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var result = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
        procedureService.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(DefaultFlowProcedureRegistrar.ExtensionId, result.ExtensionId);
        AssertSequence(
            result.RelatedIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, procedureService.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, procedureService.State);
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Registered default flow should avoid the Core-only idle fallback diagnostic.");

        var descriptors = DefaultFlowDescriptors(procedureService).ToArray();
        TestAssert.Equal(4, descriptors.Length);
        foreach (var descriptor in descriptors)
        {
            TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
            TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default descriptors must not become Core boot requirements.");
            TestAssert.True(
                typeof(IProcedure).IsAssignableFrom(descriptor.ImplementationType),
                "Registered default flow implementations must stay behind IProcedure.");
        }
    }

    public static void RootRuntimeRunsDefaultFlowExtensionBeforeProcedureStartup()
    {
        FrameworkExtensionRegistrationResult? registration = null;
        var context = new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
        DefaultFlowProcedureRegistrar.EnsureStartupStateService(context.Services);
        var root = new FrameworkRootRuntime(
            context,
            settingsService: null,
            configureStartupProcedures: procedureService =>
            {
                registration = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
                return registration;
            });

        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        var startupState = root.GetService<IDefaultStartupSettingsState>();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(registration is not null && registration.Succeeded, registration?.Message ?? "Default flow registration did not run.");
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, procedure.CurrentProcedureId);
        TestAssert.True(!startupState.HasSettings, "Startup settings should remain empty until ConfigSettings enters.");
        TestAssert.Equal(4, DefaultFlowDescriptors(procedure).Count());
        TestAssert.True(
            !root.GetService<IDiagnosticsService>()
                .Recent()
                .Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Root extension should register default flow before Procedure startup selects idle fallback.");
    }

    public static void RootRuntimeReportsStartupExtensionRegistrationFailure()
    {
        var failure = FrameworkExtensionRegistrationResult.Failure(
            DefaultFlowProcedureRegistrar.ExtensionId,
            [DefaultFlowProcedureIds.Bootstrap],
            DefaultFlowProcedureRegistrar.RegistrationRejectedCode,
            "planned default flow registration failure");
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: null,
            configureStartupProcedures: _ => failure);

        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == DefaultFlowProcedureRegistrar.RegistrationRejectedCode);

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Project Default extension failure should not block Core-only boot.");
        TestAssert.Equal(DefaultFlowProcedureRegistrar.ExtensionId, diagnostic.Context["extension_id"]);
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, diagnostic.Context["related_ids"]);
        TestAssert.True(
            diagnostic.RelatedAdrIds.Contains("ADR-0002") &&
            diagnostic.RelatedAdrIds.Contains("ADR-0003") &&
            diagnostic.RelatedAdrIds.Contains("ADR-0004"),
            "Extension failure diagnostics should link the governing package, service, and procedure ADRs.");
    }

    public static void CoreOnlyBootRemainsValidWhenDefaultFlowIsAbsent()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(0, DefaultFlowDescriptors(procedure).Count());

        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == "gf.procedure.default_start_absent");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing Project Default flow should remain non-blocking.");
    }

    public static void CoreRuntimeDoesNotOwnDefaultFlowImplementation()
    {
        foreach (var source in CoreRuntimeSources())
        {
            TestAssert.True(
                !source.Contains("DefaultFlow", StringComparison.Ordinal) &&
                !source.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal),
                "Core runtime source should not reference or own Project Default flow implementation types.");
        }
    }

    public static void DefaultFlowRegistrationAfterRuntimeReadyIsRejectedWithoutCoreMutation()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        var procedure = root.GetService<IProcedureService>();
        var procedureCountBefore = procedure.Procedures.Count;

        var result = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedure);

        TestAssert.True(!result.Succeeded, "Default flow registration must be rejected after Runtime Ready.");
        TestAssert.Equal(DefaultFlowProcedureRegistrar.RegistrationRejectedCode, result.DiagnosticCode);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(procedureCountBefore, procedure.Procedures.Count);
        TestAssert.Equal(0, DefaultFlowDescriptors(procedure).Count());
    }

    public static void DuplicateDefaultFlowRegistrationReturnsDiagnosticResultWithoutOverwrite()
    {
        IProcedureService procedureService = new ProcedureService();
        procedureService.InitializeAsync(CreateContext(), CancellationToken.None).GetAwaiter().GetResult();

        var first = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
        var second = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.True(!second.Succeeded, "Duplicate default flow registration should return a diagnostic result.");
        TestAssert.Equal(DefaultFlowProcedureRegistrar.DuplicateProcedureCode, second.DiagnosticCode);
        TestAssert.Equal(4, DefaultFlowDescriptors(procedureService).Count());
    }

    public static void DefaultFlowPublicPayloadsStayPlainAndAvoidRuntimeObjects()
    {
        foreach (var type in DefaultFlowPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }

        var graph = DefaultFlowProcedureGraph.CreateDefault();
        foreach (var descriptor in graph.Descriptors)
        {
            TestAssert.Equal(typeof(IProcedure), descriptor.ImplementationType);
        }

        foreach (var source in DefaultFlowRuntimeSources())
        {
            foreach (var token in ForbiddenRuntimeTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"Default flow runtime source should not reference forbidden token: {token}");
            }
        }
    }

    private static IFrameworkContext CreateContext(BufferedFrameworkDiagnostics? diagnostics = null)
    {
        return new FrameworkContext(new ServiceRegistry(), diagnostics ?? new BufferedFrameworkDiagnostics());
    }

    private static IEnumerable<ProcedureDescriptor> DefaultFlowDescriptors(IProcedureService procedureService)
    {
        return procedureService.Procedures
            .Where(descriptor =>
                descriptor.ProcedureId == DefaultFlowProcedureIds.Bootstrap ||
                descriptor.ProcedureId == DefaultFlowProcedureIds.ConfigSettings ||
                descriptor.ProcedureId == DefaultFlowProcedureIds.Loading ||
                descriptor.ProcedureId == DefaultFlowProcedureIds.EnterMain);
    }

    private static Type[] DefaultFlowPublicTypes()
    {
        return
        [
            typeof(DefaultFlowProcedureIds),
            typeof(DefaultFlowProcedureStep),
            typeof(DefaultFlowProcedureGraph),
            typeof(FrameworkExtensionRegistrationResult),
            typeof(DefaultFlowProcedureRegistrar),
            typeof(DefaultStartupSettingsKeys),
            typeof(DefaultStartupSettings),
            typeof(IDefaultStartupSettingsState),
            typeof(DefaultStartupSettingsState),
            typeof(DefaultStartupSettingsReader)
        ];
    }

    private static IReadOnlyList<string> CoreRuntimeSources()
    {
        var runtimeRoot = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime");

        return Directory.GetFiles(runtimeRoot, "*.cs", SearchOption.TopDirectoryOnly)
            .Select(File.ReadAllText)
            .ToArray();
    }

    private static IReadOnlyList<string> DefaultFlowRuntimeSources()
    {
        var runtimeRoot = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "packages",
            "project_default",
            "payload",
            "src",
            "GameFramework.ProjectDefault",
            "Runtime");

        return
        [
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultFlowProcedureIds.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultFlowProcedureStep.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultFlowProcedureGraph.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultFlowProcedureRegistrar.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultFlowProcedure.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "IDefaultStartupSettingsState.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultStartupSettingsState.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultStartupSettingsKeys.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultStartupSettings.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultStartupSettingsReader.cs")),
            File.ReadAllText(Path.Combine(runtimeRoot, "DefaultStartupSettingsProcedure.cs"))
        ];
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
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
            if (method.IsSpecialName)
            {
                continue;
            }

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
            ForbiddenRuntimeTokens.Any(token => name.Contains(token, StringComparison.OrdinalIgnoreCase));
    }
}
