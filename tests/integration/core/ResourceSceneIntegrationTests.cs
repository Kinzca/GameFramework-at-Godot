using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ResourceSceneIntegrationTests
{
    private static readonly string[] ForbiddenDefaultFlowTokens =
    [
        "ResourceLoader",
        "PackedScene",
        "SceneTree",
        "ChangeSceneToFile",
        "ChangeSceneToPacked",
        "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
        "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn"
    ];

    public static void DefaultSceneKeysAreResourceCatalogSceneEntries()
    {
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var loading = catalog.Resolve("scene.default.loading");
        var mainMenu = catalog.Resolve("scene.default.main_menu");

        AssertSceneCatalogEntry(loading, "scene.default.loading", "Default Loading");
        AssertSceneCatalogEntry(mainMenu, "scene.default.main_menu", "Default Main Menu");
    }

    public static void SceneServiceLoadsSceneThroughResourceServiceBeforeTransitionAdapter()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedSceneResource(request.ResourceKey)));
        var transitionAdapter = new RecordingSceneTransitionAdapter();
        var sceneService = CreateInitializedSceneService(resourceAdapter, transitionAdapter, out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "resource-backed-transition"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(SceneRequestStatus.TransitionCompleted, result.Status);
        TestAssert.Equal("scene.default.loading", result.SceneKey);
        TestAssert.Equal("scene.default.loading", sceneService.ActiveSceneKey);
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal("scene.default.loading", resourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Scene, resourceAdapter.LastRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, resourceAdapter.LastRequest.ExpectedType);
        TestAssert.True(transitionAdapter.LastRequest is not null, "Transition adapter should receive a resource-backed request.");
        TestAssert.Equal("scene.default.loading", transitionAdapter.LastRequest!.ResourceKey);
        TestAssert.True(transitionAdapter.LastRequest.LoadedResource is LoadedSceneResource, "Transition adapter should receive the GF-RESOURCE loaded resource.");
        TestAssert.Equal(0, diagnostics.Recent().Count(record => record.Code == "gf.scene.transition.resource_load_failed"));
    }

    public static void MissingResourceKeyFailsBeforeTransitionAdapterExecution()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedSceneResource(request.ResourceKey)));
        var transitionAdapter = new RecordingSceneTransitionAdapter();
        var sceneService = CreateInitializedSceneService(resourceAdapter, transitionAdapter, out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.missing", DefaultFlowProcedureIds.Loading, "missing-resource-key"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Missing resource key should reject before adapter execution.");
        TestAssert.Equal(SceneRequestStatus.Rejected, result.Status);
        TestAssert.Equal("gf.resource.key.unknown", result.ErrorCode);
        TestAssert.Equal(0, resourceAdapter.LoadCount);
        TestAssert.True(transitionAdapter.LastRequest is null, "Transition adapter must not run for missing resource keys.");
        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.resource.key.unknown");
        AssertSceneDiagnostic(diagnostic, "gf.resource.key.unknown");
        TestAssert.Equal("UnknownKey", diagnostic.Context["resource_status"]);
    }

    public static void ResourceLoadFailureMapsToSceneTransitionFailure()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            _ => ResourceLoadAdapterResult.Failed(
                "gf.resource.load.test_failed",
                "Resource test adapter refused to load the scene resource."));
        var transitionAdapter = new RecordingSceneTransitionAdapter();
        var sceneService = CreateInitializedSceneService(resourceAdapter, transitionAdapter, out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "resource-load-failure"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Resource load failure should fail the scene transition.");
        TestAssert.Equal(SceneRequestStatus.TransitionFailed, result.Status);
        TestAssert.Equal("gf.scene.transition.resource_load_failed", result.ErrorCode);
        TestAssert.True(sceneService.ActiveSceneKey is null, "Failed resource load must not change active scene state.");
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.True(transitionAdapter.LastRequest is null, "Transition adapter must not run after resource load failure.");
        AssertResourceDiagnostic(diagnostics.Recent().Single(record => record.Code == "gf.resource.load.test_failed"));
        AssertSceneDiagnostic(
            diagnostics.Recent().Single(record => record.Code == "gf.scene.transition.resource_load_failed"),
            "gf.scene.transition.resource_load_failed");
    }

    public static void SceneResourceTypeMismatchFailsBeforeLoad()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedSceneResource(request.ResourceKey)));
        var transitionAdapter = new RecordingSceneTransitionAdapter();
        var resourceService = new ResourceService(
            new ResourceCatalog(
            [
                new ResourceCatalogEntry(
                    "scene.default.loading",
                    ResourceCatalogCategory.Generic,
                    "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                    ResourceCatalogEntry.ResourceExpectedType)
            ]),
            resourceAdapter);
        var sceneService = CreateInitializedSceneService(resourceService, transitionAdapter, out var diagnostics);

        var result = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", DefaultFlowProcedureIds.Loading, "resource-type-mismatch"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Non-scene resource metadata should reject the scene request.");
        TestAssert.Equal(SceneRequestStatus.Rejected, result.Status);
        TestAssert.Equal("gf.scene.resource.type_mismatch", result.ErrorCode);
        TestAssert.Equal(0, resourceAdapter.LoadCount);
        TestAssert.True(transitionAdapter.LastRequest is null, "Transition adapter must not run for non-scene resource metadata.");
        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.scene.resource.type_mismatch");
        AssertSceneDiagnostic(diagnostic, "gf.scene.resource.type_mismatch");
        TestAssert.Equal(ResourceCatalogCategory.Generic.ToString(), diagnostic.Context["resource_category"]);
    }

    public static void ProcedureAndDefaultFlowRemainKeyBasedAndResourceBacked()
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
                    $"{path} must remain key-based and avoid direct scene/resource token: {token}");
            }
        }

        var sceneServiceSource = File.ReadAllText(Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "SceneService.cs"));
        TestAssert.True(sceneServiceSource.Contains("IResourceService", StringComparison.Ordinal), "SceneService should own a GF-RESOURCE boundary.");
        TestAssert.True(sceneServiceSource.Contains(".LoadAsync<object>", StringComparison.Ordinal), "SceneService should load scene resources before transition adapter execution.");
        TestAssert.True(!sceneServiceSource.Contains("ResourceLoader", StringComparison.Ordinal), "SceneService must not call Godot ResourceLoader directly.");
        TestAssert.True(!sceneServiceSource.Contains("ChangeSceneToPacked", StringComparison.Ordinal), "SceneService must not call SceneTree directly.");
    }

    private static bool IsProcedureFacingProjectDefaultSource(string path)
    {
        var fileName = Path.GetFileName(path);
        return !fileName.Equals("GodotLoadingUiControlHost.cs", StringComparison.Ordinal) &&
               !fileName.Equals("ProjectDefaultRuntimeCatalog.cs", StringComparison.Ordinal);
    }

    public static void SceneResourcePublicPayloadsRemainPlainAndEvidenceIsHonest()
    {
        foreach (var type in PlainPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(!IsGodotObjectType(memberType), $"{type.Name} exposes Godot object type {memberType.FullName}.");
            }
        }

        var godotSceneAdapter = RuntimeSource("GodotSceneTransitionAdapter.cs");
        var godotResourceAdapter = RuntimeSource("GodotResourceLoadAdapter.cs");
        TestAssert.True(!godotSceneAdapter.Contains("ResourceLoader", StringComparison.Ordinal), "Godot scene transition adapter should receive a loaded resource instead of loading by path.");
        TestAssert.True(godotSceneAdapter.Contains(".WaitAsync(cancellationToken)", StringComparison.Ordinal), "Godot scene transition adapter should connect cancellation to the SceneChanged wait.");
        TestAssert.True(godotResourceAdapter.Contains("ResourceLoader", StringComparison.Ordinal), "Godot ResourceLoader should stay isolated in the GF-RESOURCE adapter.");

        var story = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "epics",
            "sprint-4-gf-resource-minimal-catalog-load-service",
            "story-004-scene-service-resource-backed-transition-boundary.md"));
        TestAssert.True(story.Contains("Godot editor/headless", StringComparison.Ordinal), "Story should keep runtime coverage vocabulary explicit.");
        TestAssert.True(story.Contains("Do not claim live Godot scene transition coverage", StringComparison.Ordinal), "Story should avoid unrun live transition claims.");
    }

    private static void AssertSceneCatalogEntry(ResourceResolveResult result, string resourceKey, string displayName)
    {
        TestAssert.True(result.Succeeded, $"{resourceKey} should resolve through GF-RESOURCE.");
        TestAssert.Equal(resourceKey, result.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Scene, result.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, result.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, result.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, result.CachePolicy);
        TestAssert.Equal(displayName, result.DisplayName);
    }

    private static SceneService CreateInitializedSceneService(
        IResourceLoadAdapter resourceAdapter,
        ISceneTransitionAdapter transitionAdapter,
        out DiagnosticsService diagnostics)
    {
        var resourceService = new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog(), resourceAdapter);
        return CreateInitializedSceneService(resourceService, transitionAdapter, out diagnostics);
    }

    private static SceneService CreateInitializedSceneService(
        IResourceService resourceService,
        ISceneTransitionAdapter transitionAdapter,
        out DiagnosticsService diagnostics)
    {
        diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var sceneService = new SceneService();

        registry.Register<IDiagnosticsService>(diagnostics);
        registry.Register<IResourceService>(resourceService);
        registry.Register<ISceneTransitionAdapter>(
            transitionAdapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.Register<ISceneService>(sceneService);
        var context = new FrameworkContext(registry, diagnostics);

        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return sceneService;
    }

    private static void AssertSceneDiagnostic(FrameworkDiagnosticRecord diagnostic, string code)
    {
        TestAssert.Equal(code, diagnostic.Code);
        TestAssert.Equal(FrameworkDiagnosticRecord.InferSystemId(code), diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-007"), $"{code} should link GF-RESOURCE traceability.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-008"), $"{code} should link GF-SCENE traceability.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertResourceDiagnostic(FrameworkDiagnosticRecord diagnostic)
    {
        TestAssert.Equal("GF-RESOURCE", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Runtime resource load failures should not block Core boot after initialization.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), "Resource diagnostics should link ADR-0007.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static IReadOnlyList<Type> PlainPayloadTypes()
    {
        return
        [
            typeof(ISceneService),
            typeof(SceneRequest),
            typeof(SceneRequestResult),
            typeof(SceneRequestStatus),
            typeof(SceneTransitionAdapterRequest),
            typeof(SceneTransitionAdapterResult),
            typeof(IResourceService),
            typeof(ResourceResolveResult),
            typeof(ResourceLoadAdapterRequest),
            typeof(ResourceLoadAdapterResult)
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
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType.IsGenericType)
        {
            return effectiveType.GetGenericArguments().Any(IsGodotObjectType);
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(effectiveType);
    }

    private static string RuntimeSource(string fileName)
    {
        var module = fileName.StartsWith("Godot", StringComparison.Ordinal)
            ? "GameFramework.Runtime.Godot"
            : "GameFramework.Runtime.Core";
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            module,
            "Runtime",
            fileName));
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("res://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("PackedScene(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase),
            $"Diagnostic context should stay sanitized, got: {value}");
    }

    private sealed record LoadedSceneResource(string ResourceKey);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public RecordingResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.recording";

        public int LoadCount { get; private set; }

        public ResourceLoadAdapterRequest? LastRequest { get; private set; }

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            LastRequest = request;
            return Task.FromResult(_load(request));
        }
    }

    private sealed class RecordingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        public string AdapterName => "test.scene.recording";

        public SceneTransitionAdapterRequest? LastRequest { get; private set; }

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastRequest = request;
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "Pure C# resource-backed scene adapter accepted the loaded resource.",
                transitionClaimed: false));
        }
    }
}
