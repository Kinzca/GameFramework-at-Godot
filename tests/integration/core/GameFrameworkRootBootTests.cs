using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class GameFrameworkRootBootTests
{
    public static void CoreRuntimeDirectoryAndNamespacesAreStable()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtimeDir = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var expectedTypes = new (string FileName, Type Type)[]
        {
            ("FrameworkBootState.cs", typeof(FrameworkBootState)),
            ("FrameworkBootController.cs", typeof(FrameworkBootController)),
            ("FrameworkDiagnosticSeverity.cs", typeof(FrameworkDiagnosticSeverity)),
            ("FrameworkDiagnosticRecord.cs", typeof(FrameworkDiagnosticRecord)),
            ("BufferedFrameworkDiagnostics.cs", typeof(BufferedFrameworkDiagnostics)),
            ("DiagnosticsService.cs", typeof(DiagnosticsService)),
            ("FrameworkDiagnosticQuery.cs", typeof(FrameworkDiagnosticQuery)),
            ("FrameworkHealthReport.cs", typeof(FrameworkHealthReport)),
            ("HealthCheckContext.cs", typeof(HealthCheckContext)),
            ("HealthCheckResult.cs", typeof(HealthCheckResult)),
            ("HealthReportOptions.cs", typeof(HealthReportOptions)),
            ("HealthStatus.cs", typeof(HealthStatus)),
            ("FrameworkRootRuntime.cs", typeof(FrameworkRootRuntime)),
            ("IFrameworkContext.cs", typeof(IFrameworkContext)),
            ("IDiagnosticReporter.cs", typeof(IDiagnosticReporter)),
            ("IDiagnosticsService.cs", typeof(IDiagnosticsService)),
            ("IServiceRegistry.cs", typeof(IServiceRegistry)),
            ("IFrameworkService.cs", typeof(IFrameworkService)),
            ("IFrameworkDiagnostics.cs", typeof(IFrameworkDiagnostics)),
            ("FrameworkContext.cs", typeof(FrameworkContext)),
            ("FrameworkPackageCategory.cs", typeof(FrameworkPackageCategory)),
            ("ServiceDescriptor.cs", typeof(ServiceDescriptor)),
            ("ServiceLifecycleState.cs", typeof(ServiceLifecycleState)),
            ("ServiceRegistrationOptions.cs", typeof(ServiceRegistrationOptions)),
            ("ServiceRegistry.cs", typeof(ServiceRegistry)),
            ("EmptyServiceRegistry.cs", typeof(EmptyServiceRegistry)),
            ("NoOpFrameworkDiagnostics.cs", typeof(NoOpFrameworkDiagnostics))
        };

        TestAssert.True(Directory.Exists(runtimeDir), "Runtime Core directory should exist.");
        TestAssert.True(
            File.Exists(Path.Combine(root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs")),
            "GameFrameworkRoot.cs should exist in the reusable Godot runtime adapter module.");
        TestAssert.Equal("GameFrameworkAtGodot.Core", typeof(GameFrameworkRoot).Namespace);

        foreach (var (fileName, type) in expectedTypes)
        {
            TestAssert.True(File.Exists(Path.Combine(runtimeDir, fileName)), $"{fileName} should exist in Runtime Core.");
            TestAssert.Equal("GameFrameworkAtGodot.Core", type.Namespace);
        }

        var projectText = File.ReadAllText(Path.Combine(root, "GameFramework-at-Godot.csproj"));
        TestAssert.True(!projectText.Contains("Compile Remove=\"src/**/*.cs\"", StringComparison.Ordinal), "Root Godot project must not remove all Runtime Core scripts.");
        TestAssert.True(projectText.Contains("Compile Remove=\"src/GameFrameworkManager.Core/**/*.cs\"", StringComparison.Ordinal), "Root Godot project should keep tooling core out of script compilation.");
        TestAssert.True(!projectText.Contains("GameFramework.Runtime.Core.csproj", StringComparison.Ordinal), "Runtime Core scripts should be compiled by the root Godot project, not a detached class library.");
    }

    public static void GameFrameworkRootContractIsRuntimeEntryPoint()
    {
        var rootType = typeof(GameFrameworkRoot);
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs"));

        TestAssert.True(source.Contains("public partial class GameFrameworkRoot : Node", StringComparison.Ordinal), "GameFrameworkRoot should be a partial Godot Node script.");
        TestAssert.True(rootType.IsSubclassOf(typeof(Godot.Node)), "GameFrameworkRoot should be a Godot Node.");

        var coreNodeTypes = rootType.Assembly.GetTypes()
            .Where(type => type.Namespace == "GameFrameworkAtGodot.Core" && type.IsSubclassOf(typeof(Godot.Node)))
            .Select(type => type.FullName ?? type.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        TestAssert.Equal(1, coreNodeTypes.Count);
        TestAssert.Equal(rootType.FullName, coreNodeTypes[0]);

        var instance = Require(rootType.GetProperty(nameof(GameFrameworkRoot.Instance), BindingFlags.Public | BindingFlags.Static), "GameFrameworkRoot should expose static Instance.");
        TestAssert.Equal(typeof(GameFrameworkRoot), instance.PropertyType);
        TestAssert.True(instance.SetMethod?.IsPrivate == true, "Instance setter should remain private.");

        var bootState = Require(rootType.GetProperty(nameof(GameFrameworkRoot.BootState), BindingFlags.Public | BindingFlags.Instance), "GameFrameworkRoot should expose BootState.");
        TestAssert.Equal(typeof(FrameworkBootState), bootState.PropertyType);
        TestAssert.True(bootState.SetMethod is null || bootState.SetMethod.IsPrivate, "BootState setter should not be public.");

        var diagnostics = Require(rootType.GetProperty(nameof(GameFrameworkRoot.Diagnostics), BindingFlags.Public | BindingFlags.Instance), "GameFrameworkRoot should expose bootstrap diagnostics.");
        TestAssert.Equal(typeof(IFrameworkDiagnostics), diagnostics.PropertyType);

        AssertCancellationTaskMethod(rootType, nameof(GameFrameworkRoot.BootAsync));
        AssertCancellationTaskMethod(rootType, nameof(GameFrameworkRoot.ShutdownFrameworkAsync));
        AssertGenericServiceMethod(rootType, nameof(GameFrameworkRoot.TryGetService), typeof(bool), expectOutParameter: true);
        AssertGenericServiceMethod(rootType, nameof(GameFrameworkRoot.GetService), typeof(string), expectOutParameter: false);
    }

    public static void CoreContractsAreAvailableForNeighboringStories()
    {
        TestAssert.True(typeof(IFrameworkContext).GetProperty(nameof(IFrameworkContext.Services)) is not null, "IFrameworkContext should expose Services.");
        TestAssert.True(typeof(IFrameworkContext).GetProperty(nameof(IFrameworkContext.Diagnostics)) is not null, "IFrameworkContext should expose Diagnostics.");

        AssertGenericRegisterMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.Register));
        AssertGenericServiceMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.Get), typeof(string), expectOutParameter: false);
        AssertGenericServiceMethod(typeof(IServiceRegistry), nameof(IServiceRegistry.TryGet), typeof(bool), expectOutParameter: true);
        TestAssert.Equal(typeof(IReadOnlyList<ServiceDescriptor>), Require(typeof(IServiceRegistry).GetProperty(nameof(IServiceRegistry.Descriptors)), "IServiceRegistry should expose Descriptors.").PropertyType);

        AssertDiagnosticsMethod(nameof(IFrameworkDiagnostics.Info));
        AssertDiagnosticsMethod(nameof(IFrameworkDiagnostics.Warn));
        AssertDiagnosticsMethod(nameof(IFrameworkDiagnostics.Error));
    }

    public static void CoreSkeletonAvoidsDeferredNamespaceReferences()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtimeDir = Path.Combine(root, "src", "GameFramework.Runtime.Core");
        var forbidden = new[]
        {
            "FairyGUI",
            "InputHelper",
            "SoundManager",
            "PhantomCamera",
            "GameFrameworkAtGodot.ProjectDefault",
            "GameFrameworkAtGodot.Optional",
            "GameFrameworkAtGodot.PlatformSdk",
            "SampleScene"
        };

        var files = Directory.EnumerateFiles(runtimeDir, "*.cs", SearchOption.AllDirectories)
            .Concat([Path.Combine(root, "GameFramework-at-Godot.csproj")]);

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var token in forbidden)
            {
                TestAssert.True(!text.Contains(token, StringComparison.Ordinal), $"{Path.GetFileName(file)} should not reference {token}.");
            }
        }
    }

    public static void RootServiceAccessContractUsesFrameworkContext()
    {
        var constructor = typeof(GameFrameworkRoot).GetConstructor([typeof(IFrameworkContext)]);
        MethodInfo tryGet = Require(typeof(GameFrameworkRoot).GetMethod(nameof(GameFrameworkRoot.TryGetService)), "TryGetService should exist.");
        MethodInfo get = Require(typeof(GameFrameworkRoot).GetMethod(nameof(GameFrameworkRoot.GetService)), "GetService should exist.");

        TestAssert.True(constructor is not null, "GameFrameworkRoot should accept IFrameworkContext for testable service access.");
        TestAssert.True(tryGet.IsGenericMethodDefinition, "TryGetService should be generic.");
        TestAssert.True(get.IsGenericMethodDefinition, "GetService should be generic.");

        var tryGetParameters = tryGet.GetParameters();
        TestAssert.Equal(1, tryGetParameters.Length);
        var maybeNull = tryGetParameters[0].GetCustomAttribute<MaybeNullWhenAttribute>();
        TestAssert.True(maybeNull?.ReturnValue == false, "TryGetService should mark the out service nullable when false.");
    }

    private static void AssertCancellationTaskMethod(Type owner, string methodName)
    {
        var method = Require(owner.GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance), $"{methodName} should exist.");
        TestAssert.Equal(typeof(Task), method.ReturnType);

        var parameters = method.GetParameters();
        TestAssert.Equal(1, parameters.Length);
        TestAssert.Equal(typeof(CancellationToken), parameters[0].ParameterType);
        TestAssert.True(parameters[0].HasDefaultValue, $"{methodName} cancellation token should be optional.");
    }

    private static void AssertGenericServiceMethod(Type owner, string methodName, Type expectedReturnType, bool expectOutParameter)
    {
        var method = Require(owner.GetMethod(methodName), $"{owner.Name}.{methodName} should exist.");
        TestAssert.True(method.IsGenericMethodDefinition, $"{owner.Name}.{methodName} should be generic.");

        var serviceType = method.GetGenericArguments().Single();
        TestAssert.True(serviceType.GetGenericParameterConstraints().Length == 0, $"{methodName} should not bind to concrete service types.");
        TestAssert.True(serviceType.GenericParameterAttributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint), $"{methodName} should constrain services to reference types.");
        TestAssert.Equal(expectedReturnType == typeof(string) ? serviceType : expectedReturnType, method.ReturnType);

        var parameters = method.GetParameters();
        if (expectOutParameter)
        {
            TestAssert.Equal(1, parameters.Length);
            TestAssert.True(parameters[0].IsOut, $"{methodName} should expose an out service parameter.");
            TestAssert.True(parameters[0].GetCustomAttribute<MaybeNullWhenAttribute>()?.ReturnValue == false, $"{methodName} should mark the out service nullable when false.");
            return;
        }

        TestAssert.Equal(0, parameters.Length);
    }

    private static void AssertGenericRegisterMethod(Type owner, string methodName)
    {
        var method = Require(owner.GetMethod(methodName), $"{owner.Name}.{methodName} should exist.");
        TestAssert.True(method.IsGenericMethodDefinition, $"{owner.Name}.{methodName} should be generic.");

        var serviceType = method.GetGenericArguments().Single();
        TestAssert.True(serviceType.GetGenericParameterConstraints().Length == 0, $"{methodName} should not bind to concrete service types.");
        TestAssert.True(serviceType.GenericParameterAttributes.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint), $"{methodName} should constrain services to reference types.");
        TestAssert.Equal(typeof(void), method.ReturnType);

        var parameters = method.GetParameters();
        TestAssert.Equal(2, parameters.Length);
        TestAssert.Equal(serviceType, parameters[0].ParameterType);
        TestAssert.Equal(typeof(ServiceRegistrationOptions), parameters[1].ParameterType);
        TestAssert.True(parameters[1].HasDefaultValue, "Register options parameter should be optional.");
    }

    private static void AssertDiagnosticsMethod(string methodName)
    {
        var method = Require(typeof(IFrameworkDiagnostics).GetMethod(methodName), $"IFrameworkDiagnostics.{methodName} should exist.");
        TestAssert.Equal(typeof(void), method.ReturnType);

        var parameters = method.GetParameters();
        TestAssert.Equal(2, parameters.Length);
        TestAssert.Equal(typeof(string), parameters[0].ParameterType);
        TestAssert.Equal(typeof(string), parameters[1].ParameterType);
    }

    private static T Require<T>(T? value, string message) where T : class
    {
        TestAssert.True(value is not null, message);
        return value!;
    }
}

internal static class TestRepository
{
    public static string FindRepositoryRoot()
    {
        var current = Directory.GetCurrentDirectory();
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (File.Exists(Path.Combine(current, "project.godot")))
            {
                return current;
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }

        throw new DirectoryNotFoundException("Could not find project.godot.");
    }
}

internal static class TestAssert
{
    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"Expected {expected}, got {actual}.");
        }
    }

    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }

    public static void Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new Exception($"Expected exception {typeof(T).Name}.");
    }
}
