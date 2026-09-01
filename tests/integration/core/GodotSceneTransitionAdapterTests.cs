using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotSceneTransitionAdapterTests
{
    private static readonly string[] ForbiddenDefaultFlowTokens =
    [
        "SceneTree",
        "ResourceLoader",
        "PackedScene",
        "GodotObject",
        "Godot.Node",
        "Godot.Resource"
    ];

    public static void SceneServiceUsesTransitionAdapterBehindSceneBoundary()
    {
        var adapter = new RecordingSceneTransitionAdapter();
        var sceneService = CreateInitializedSceneService(adapter, out _);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "adapter-boundary-smoke"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(SceneRequestStatus.TransitionCompleted, result.Status);
        TestAssert.Equal("scene.default.loading", result.SceneKey);
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, result.RequesterProcedureId);
        TestAssert.True(result.ErrorCode is null, "Successful transition should not carry an error code.");
        TestAssert.True(!result.TransitionClaimed, "Pure C# fake adapter must not claim an actual Godot transition.");
        TestAssert.Equal("scene.default.loading", sceneService.ActiveSceneKey);
        TestAssert.Equal(SceneTransitionState.Completed, sceneService.State);
        TestAssert.True(adapter.LastRequest is not null, "Adapter should receive a transition request.");
        TestAssert.Equal("scene.default.loading", adapter.LastRequest!.SceneKey);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", adapter.LastRequest.ResourcePath);
    }

    public static void DuplicateActiveSceneTransitionIsRejectedAndDiagnosed()
    {
        var sceneService = CreateInitializedSceneService(new RecordingSceneTransitionAdapter(), out var diagnostics);

        var first = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "initial-transition"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var duplicate = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "duplicate-transition"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.True(!duplicate.Succeeded, "Duplicate active scene request should be rejected deterministically.");
        TestAssert.Equal(SceneRequestStatus.AlreadyActive, duplicate.Status);
        TestAssert.Equal("gf.scene.transition.already_active", duplicate.ErrorCode);
        TestAssert.Equal("scene.default.loading", sceneService.ActiveSceneKey);

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.scene.transition.already_active");
        AssertSceneTransitionDiagnostic(diagnostic, "gf.scene.transition.already_active");
        TestAssert.Equal("scene.default.loading", diagnostic.Context["scene_key"]);
    }

    public static void ConcurrentSceneTransitionsAreRejectedAndDiagnosed()
    {
        var adapter = new BlockingSceneTransitionAdapter();
        var sceneService = CreateInitializedSceneService(adapter, out var diagnostics);

        var firstTask = sceneService.RequestSceneAsync(
            new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "first-transition"),
            CancellationToken.None);
        adapter.WaitUntilEntered();
        TestAssert.Equal(SceneTransitionState.Switching, sceneService.State);

        var second = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.main_menu", DefaultFlowProcedureIds.EnterMain, "second-transition"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(SceneTransitionState.Switching, sceneService.State);
        adapter.Complete();
        var first = firstTask.GetAwaiter().GetResult();

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.True(!second.Succeeded, "Second transition should be rejected while another transition is running.");
        TestAssert.Equal(SceneRequestStatus.TransitionInProgress, second.Status);
        TestAssert.Equal("gf.scene.transition.in_progress", second.ErrorCode);
        TestAssert.Equal("scene.default.loading", sceneService.ActiveSceneKey);
        TestAssert.Equal(SceneTransitionState.Completed, sceneService.State);

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.scene.transition.in_progress");
        AssertSceneTransitionDiagnostic(diagnostic, "gf.scene.transition.in_progress");
        TestAssert.Equal("scene.default.main_menu", diagnostic.Context["scene_key"]);
    }

    public static void TransitionAdapterFailureReturnsPlainResultAndDiagnostic()
    {
        var sceneService = CreateInitializedSceneService(
            new FailingSceneTransitionAdapter("gf.scene.transition.fake_failed", "Fake adapter refused the scene change."),
            out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "adapter-failure"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Adapter failure should return a failed scene result.");
        TestAssert.Equal(SceneRequestStatus.TransitionFailed, result.Status);
        TestAssert.Equal("gf.scene.transition.fake_failed", result.ErrorCode);
        TestAssert.Equal("scene.default.loading", result.SceneKey);
        TestAssert.True(!result.TransitionClaimed, "Failed adapter request must not claim a transition.");
        TestAssert.Equal(SceneTransitionState.Failed, sceneService.State);

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.scene.transition.fake_failed");
        AssertSceneTransitionDiagnostic(diagnostic, "gf.scene.transition.fake_failed");
    }

    public static void TransitionAdapterExceptionReturnsPlainResultAndDiagnostic()
    {
        var sceneService = CreateInitializedSceneService(
            new ThrowingSceneTransitionAdapter(new InvalidOperationException("res://secret/should-not-leak.tscn")),
            out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "adapter-exception"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Adapter exception should be contained as a failed scene result.");
        TestAssert.Equal(SceneRequestStatus.TransitionFailed, result.Status);
        TestAssert.Equal("gf.scene.transition.exception", result.ErrorCode);
        TestAssert.True(!result.Message.Contains("res://", StringComparison.OrdinalIgnoreCase), "Result message should not leak adapter exception paths.");
        TestAssert.Equal(SceneTransitionState.Failed, sceneService.State);

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.scene.transition.exception");
        AssertSceneTransitionDiagnostic(diagnostic, "gf.scene.transition.exception");
        TestAssert.Equal("test.throwing", diagnostic.Context["adapter_name"]);
        TestAssert.True(
            !diagnostic.Context.Values.Any(value => value.Contains("secret", StringComparison.OrdinalIgnoreCase)),
            "Exception diagnostics should avoid raw exception message leaks.");
    }

    public static void ProcedureAndDefaultFlowDoNotCallGodotSceneApisDirectly()
    {
        var root = TestRepository.FindRepositoryRoot();
        var sources = Directory
            .EnumerateFiles(Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime"), "*.cs", SearchOption.AllDirectories)
            .Where(IsProcedureFacingProjectDefaultSource)
            .Concat(
            [
                Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "ProcedureSceneRequestBoundary.cs")
            ]);

        foreach (var path in sources)
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenDefaultFlowTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{path} should not call Godot scene API token directly: {token}");
            }
        }
    }

    private static bool IsProcedureFacingProjectDefaultSource(string path)
    {
        return !Path.GetFileName(path).Equals("GodotLoadingUiControlHost.cs", StringComparison.Ordinal);
    }

    public static void SceneTransitionResultsStayPlainAndAdapterIsOnlyGodotFacingSurface()
    {
        foreach (var type in PlainResultTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(
                    !IsGodotObjectType(memberType),
                    $"{type.Name} should expose plain public member types, got {memberType.FullName}.");
            }
        }

        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Status), typeof(SceneRequestStatus));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.SceneKey), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Message), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.TransitionClaimed), typeof(bool));
        RequireProperty(typeof(SceneTransitionAdapterResult), nameof(SceneTransitionAdapterResult.Status), typeof(SceneTransitionAdapterStatus));
        RequireProperty(typeof(SceneTransitionAdapterResult), nameof(SceneTransitionAdapterResult.SceneKey), typeof(string));
        RequireProperty(typeof(SceneTransitionAdapterResult), nameof(SceneTransitionAdapterResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SceneTransitionAdapterResult), nameof(SceneTransitionAdapterResult.Message), typeof(string));
        TestAssert.True(typeof(GodotSceneTransitionAdapter).GetInterfaces().Contains(typeof(ISceneTransitionAdapter)), "Godot adapter should stay behind ISceneTransitionAdapter.");
    }

    public static void GodotSceneTransitionAdapterSchedulesSceneTreeChangeDeferred()
    {
        var adapterSource = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src", "GameFramework.Runtime.Godot", "Runtime", "GodotSceneTransitionAdapter.cs"));

        RequireEvidence(adapterSource, "ChangeSceneToPackedDeferredAsync");
        RequireEvidence(adapterSource, "Callable.From");
        RequireEvidence(adapterSource, ".CallDeferred()");
        RequireEvidence(adapterSource, "ChangeSceneToPacked(packedScene)");
        TestAssert.True(
            adapterSource.IndexOf(".CallDeferred()", StringComparison.Ordinal) < adapterSource.IndexOf("changeScene.Task", StringComparison.Ordinal),
            "Godot scene changes should be scheduled before awaiting completion.");
    }

    public static void SprintEvidenceDocumentsGodotSceneTransitionBoundary()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-3-godot-scene-transition.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 3 Godot scene transition evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "GodotSceneTransitionAdapterTests");
        RequireEvidence(evidence, "ISceneTransitionAdapter");
        RequireEvidence(evidence, "GodotSceneTransitionAdapter");
        RequireEvidence(evidence, "SceneTree");
        RequireEvidence(evidence, "ResourceLoader");
        RequireEvidence(evidence, "PackedScene");
        RequireEvidence(evidence, "gf.scene.transition.in_progress");
        RequireEvidence(evidence, "gf.scene.transition.already_active");
        RequireEvidence(evidence, "gf.scene.transition.exception");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "Actual Godot editor/headless transition: NOT RUN");
    }

    private static ISceneService CreateInitializedSceneService(
        ISceneTransitionAdapter adapter,
        out DiagnosticsService diagnostics)
    {
        diagnostics = new DiagnosticsService();
        var resolver = new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog());
        var sceneService = new SceneService(resolver, adapter);
        var registry = new ServiceRegistry();

        registry.Register<IDiagnosticsService>(diagnostics);
        registry.Register<ISceneKeyResolver>(resolver);
        registry.Register<ISceneTransitionAdapter>(
            adapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.Register<ISceneService>(sceneService);

        var context = new FrameworkContext(registry, diagnostics);
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return sceneService;
    }

    private static void AssertSceneTransitionDiagnostic(FrameworkDiagnosticRecord diagnostic, string code)
    {
        TestAssert.Equal(code, diagnostic.Code);
        TestAssert.Equal("GF-SCENE", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-008"),
            $"{code} should link scene-flow traceability.");
        TestAssert.True(!diagnostic.Context.Values.Any(value => value.Contains("res://", StringComparison.OrdinalIgnoreCase)), "Diagnostics should not expose catalog resource paths.");
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static IReadOnlyList<Type> PlainResultTypes()
    {
        return
        [
            typeof(ISceneService),
            typeof(SceneRequest),
            typeof(SceneRequestResult),
            typeof(SceneRequestStatus),
            typeof(SceneTransitionState),
            typeof(SceneTransitionAdapterRequest),
            typeof(SceneTransitionAdapterResult),
            typeof(SceneTransitionAdapterStatus),
            typeof(ISceneTransitionAdapter)
        ];
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in payloadType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static bool IsGodotObjectType(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(IsGodotObjectType);
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(type);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should mention: {expected}");
    }

    private sealed class RecordingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        public SceneTransitionAdapterRequest? LastRequest { get; private set; }

        public string AdapterName => "test.recording";

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastRequest = request;
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "Pure C# test adapter completed the scene transition boundary.",
                transitionClaimed: false));
        }
    }

    private sealed class FailingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        private readonly string _errorCode;
        private readonly string _message;

        public FailingSceneTransitionAdapter(string errorCode, string message)
        {
            _errorCode = errorCode;
            _message = message;
        }

        public string AdapterName => "test.failing";

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(SceneTransitionAdapterResult.Failed(request.SceneKey, _errorCode, _message));
        }
    }

    private sealed class ThrowingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        private readonly Exception _exception;

        public ThrowingSceneTransitionAdapter(Exception exception)
        {
            _exception = exception;
        }

        public string AdapterName => "test.throwing";

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw _exception;
        }
    }

    private sealed class BlockingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string AdapterName => "test.blocking";

        public async Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            _entered.SetResult();
            await _release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "Pure C# blocking test adapter completed after release.",
                transitionClaimed: false);
        }

        public void WaitUntilEntered()
        {
            _entered.Task.GetAwaiter().GetResult();
        }

        public void Complete()
        {
            _release.SetResult();
        }
    }
}
