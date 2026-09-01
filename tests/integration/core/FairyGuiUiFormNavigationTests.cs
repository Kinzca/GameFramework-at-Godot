using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class FairyGuiUiFormNavigationTests
{
    private const string HomeRouteId = "home";
    private const string GuideRouteId = "guide";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";

    public static void RouteRegistryResolvesHomeGuideAndRejectsInvalidDefinitions()
    {
        var registry = CreateRouteRegistry();

        TestAssert.True(registry.Contains(HomeRouteId), "Route registry should contain Home.");
        TestAssert.True(registry.Contains(GuideRouteId), "Route registry should contain Guide.");
        TestAssert.True(registry.TryGet(HomeRouteId, out var home), "Home route should resolve.");
        TestAssert.True(registry.TryGet(" guide ", out var guide), "Guide route should normalize whitespace.");
        TestAssert.Equal(FrameworkHomeBinding.UiKey, home!.UiKey);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, guide!.UiKey);
        TestAssert.Equal("Framework Home", home.DisplayName);

        var invalid = FairyGuiUiFormScreenRouteRegistry.TryCreate(
        [
            new FairyGuiUiFormScreenRouteDescriptor(HomeRouteId, FrameworkHomeBinding.UiKey),
            new FairyGuiUiFormScreenRouteDescriptor(HomeRouteId, FrameworkGuideBinding.UiKey),
            new FairyGuiUiFormScreenRouteDescriptor("Bad Route", FrameworkHomeBinding.UiKey),
            new FairyGuiUiFormScreenRouteDescriptor("missing_target", " ")
        ], out var failedRegistry);

        TestAssert.True(!invalid.Succeeded, "Invalid route registry should fail validation.");
        TestAssert.True(failedRegistry is null, "Invalid route registry should not be created.");
        AssertRouteDiagnostic(invalid.Diagnostics, "gf.ui.fairygui.route.duplicate_route_id", FairyGuiUiFormScreenRouteFailureStage.RouteLookup);
        AssertRouteDiagnostic(invalid.Diagnostics, "gf.ui.fairygui.route.invalid_route_id", FairyGuiUiFormScreenRouteFailureStage.RouteLookup);
        AssertRouteDiagnostic(invalid.Diagnostics, "gf.ui.fairygui.route.invalid_ui_key", FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup);
        TestAssert.True(!invalid.BlocksCoreBoot, "Route registry diagnostics should not block reusable Core boot.");
    }

    public static void HomeToGuideNavigationUsesRouteServiceAndRecordsBackStack()
    {
        var router = CreateRouter(out var resources, out var diagnostics);

        var home = router.NavigateTo(HomeRouteId);
        var guide = router.NavigateTo(GuideRouteId);

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(guide.Succeeded, guide.Message);
        TestAssert.Equal(FairyGuiUiFormScreenRouteOperation.Navigate, guide.Operation);
        TestAssert.Equal(HomeRouteId, guide.RouteId);
        TestAssert.Equal(GuideRouteId, guide.TargetRouteId);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, guide.UiKey);
        TestAssert.True(router.ActiveScreen is not null, "Guide should become active.");
        TestAssert.Equal(GuideRouteId, router.ActiveScreen!.RouteId);
        TestAssert.Equal(1, router.BackStack.Count);
        TestAssert.Equal(HomeRouteId, router.BackStack[0].RouteId);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, router.BackStack[0].UiKey);
        TestAssert.Equal(1, router.Stack.Entries.Count);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, router.Stack.Entries[0].UiKey);
        TestAssert.True(resources.ResolveCalls.Contains(FrameworkHomeBinding.UiKey), "Home resource key should be resolved before opening.");
        TestAssert.True(resources.ResolveCalls.Contains(FrameworkGuideBinding.UiKey), "Guide resource key should be resolved before opening.");
        TestAssert.Equal(0, diagnostics.Records.Count(record => record.SystemId == "GF-UI"));
    }

    public static void GuideBackNavigationRestoresHomeAndEmptyBackStackIsNoOp()
    {
        var router = CreateRouter(out _, out _);
        var home = router.NavigateTo(HomeRouteId);
        var guide = router.NavigateTo(GuideRouteId);

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(guide.Succeeded, guide.Message);

        var back = router.Back();
        TestAssert.True(back.Succeeded, back.Message);
        TestAssert.Equal(FairyGuiUiFormScreenRouteOperation.Back, back.Operation);
        TestAssert.Equal(GuideRouteId, back.RouteId);
        TestAssert.Equal(HomeRouteId, back.TargetRouteId);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, back.UiKey);
        TestAssert.Equal(0, router.BackStack.Count);
        TestAssert.Equal(HomeRouteId, router.ActiveScreen!.RouteId);
        TestAssert.Equal(1, router.Stack.Entries.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, router.Stack.Top!.UiKey);

        var emptyBack = router.Back();
        TestAssert.Equal(FairyGuiUiFormScreenRouteStatus.NoOp, emptyBack.Status);
        TestAssert.Equal(FairyGuiUiFormScreenRouteFailureStage.BackStack, emptyBack.Stage);
        TestAssert.Equal(FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute, emptyBack.FallbackDecision);
        AssertRouteDiagnostic(emptyBack.Diagnostics, "gf.ui.fairygui.route.back_stack_empty", FairyGuiUiFormScreenRouteFailureStage.BackStack);
    }

    public static void RouteFailuresProduceActionableFallbackDiagnostics()
    {
        var router = CreateRouter(out _, out var diagnostics);

        var invalidRoute = router.NavigateTo("Bad Route");
        AssertFailedResult(
            invalidRoute,
            "gf.ui.fairygui.route.invalid_route_id",
            FairyGuiUiFormScreenRouteFailureStage.RouteLookup,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);

        var missingUiForm = new FairyGuiUiFormScreenRouter(
            FairyGuiUiFormScreenRouteRegistry.Create(
            [
                new FairyGuiUiFormScreenRouteDescriptor("credits", "ui.fairygui.credits")
            ]),
            CreateUiFormRegistry(),
            CreateResourceService(includeHome: true, includeGuide: true),
            diagnostics: diagnostics);
        var missingUiFormResult = missingUiForm.NavigateTo("credits");
        AssertFailedResult(
            missingUiFormResult,
            "gf.ui.fairygui.route.uiform_missing",
            FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);

        var missingResource = new FairyGuiUiFormScreenRouter(
            CreateRouteRegistry(),
            CreateUiFormRegistry(),
            CreateResourceService(includeHome: false, includeGuide: false),
            diagnostics: diagnostics);
        var missingResourceResult = missingResource.NavigateTo(HomeRouteId);
        AssertFailedResult(
            missingResourceResult,
            "gf.ui.fairygui.route.resource_unresolved",
            FairyGuiUiFormScreenRouteFailureStage.ResourceResolution,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);
        TestAssert.Equal("gf.resource.key.unknown", missingResourceResult.Diagnostics[0].Context["resource_error_code"]);

        var nonScreenRouter = new FairyGuiUiFormScreenRouter(
            FairyGuiUiFormScreenRouteRegistry.Create(
            [
                new FairyGuiUiFormScreenRouteDescriptor("popup", "ui.fairygui.notice")
            ]),
            FairyGuiUiFormRegistry.Create(
            [
                new FairyGuiUiFormDescriptor(
                    "ui.fairygui.notice",
                    UiLayer.Popup,
                    "ui.fairygui.notice",
                    "FrameworkNotice",
                    "framework_notice_main",
                    "FrameworkNoticeBinding")
            ]),
            CreateResourceService(includeNotice: true),
            diagnostics: diagnostics);
        var nonScreen = nonScreenRouter.NavigateTo("popup");
        AssertFailedResult(
            nonScreen,
            "gf.ui.fairygui.route.target_not_screen",
            FairyGuiUiFormScreenRouteFailureStage.UiFormDescriptorLookup,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);

        var preserveRouter = CreateRouter(out _, out _);
        var activeHome = preserveRouter.NavigateTo(HomeRouteId);
        TestAssert.True(activeHome.Succeeded, activeHome.Message);
        var failedGuide = new FairyGuiUiFormScreenRouter(
            CreateRouteRegistry(),
            CreateUiFormRegistry(),
            CreateResourceService(includeHome: true, includeGuide: false),
            preserveRouter.Stack,
            diagnostics);
        failedGuide.NavigateTo(HomeRouteId);
        var guideFailure = failedGuide.NavigateTo(GuideRouteId);
        AssertFailedResult(
            guideFailure,
            "gf.ui.fairygui.route.resource_unresolved",
            FairyGuiUiFormScreenRouteFailureStage.ResourceResolution,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);
        TestAssert.Equal(HomeRouteId, failedGuide.ActiveScreen!.RouteId);

        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == "gf.ui.fairygui.route.invalid_route_id"),
            "Route failures should emit framework diagnostics when a diagnostics sink is provided.");
    }

    public static void RouteOpenFailurePreservesActiveScreenAndEmitsOpenDiagnostic()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var stack = new FairyGuiUiFormStack(instanceIdFactory: CreateFailingSecondGuidFactory());
        var router = new FairyGuiUiFormScreenRouter(
            CreateRouteRegistry(),
            CreateUiFormRegistry(),
            CreateResourceService(includeHome: true, includeGuide: true),
            stack,
            diagnostics);

        var home = router.NavigateTo(HomeRouteId);
        TestAssert.True(home.Succeeded, home.Message);

        var guide = router.NavigateTo(GuideRouteId);

        AssertFailedResult(
            guide,
            "gf.ui.fairygui.route.stack_open_failed",
            FairyGuiUiFormScreenRouteFailureStage.Open,
            FairyGuiUiFormScreenRouteFallbackDecision.PreserveCurrentRoute);
        TestAssert.Equal(HomeRouteId, router.ActiveScreen!.RouteId);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, router.ActiveScreen.UiKey);
        TestAssert.Equal(0, router.BackStack.Count);
        TestAssert.Equal(1, router.Stack.Entries.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, router.Stack.Top!.UiKey);
        TestAssert.Equal("gf.ui.fairygui.uiform.stack.instance_id_failed", guide.Diagnostics[0].Context["stack_error_code"]);
        TestAssert.Equal(FairyGuiUiFormStackOperation.Replace.ToString(), guide.Diagnostics[0].Context["stack_operation"]);
        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == "gf.ui.fairygui.route.stack_open_failed"),
            "Route open failure should emit a route-level framework diagnostic.");
    }

    public static void BackNavigationDetectsStackMismatchWithoutThrowing()
    {
        var router = CreateRouter(out _, out var diagnostics);
        router.NavigateTo(HomeRouteId);
        router.NavigateTo(GuideRouteId);

        var clear = router.Stack.Clear("test.route.external");
        TestAssert.True(clear.Succeeded, clear.Message);

        var back = router.Back();
        AssertFailedResult(
            back,
            "gf.ui.fairygui.route.back_stack_mismatch",
            FairyGuiUiFormScreenRouteFailureStage.BackStack,
            FairyGuiUiFormScreenRouteFallbackDecision.UseGodotNativeFallback);
        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == "gf.ui.fairygui.route.back_stack_mismatch"),
            "Back-stack mismatch should emit a framework diagnostic.");
    }

    public static void RoutePayloadsAndCoreBoundaryRemainClean()
    {
        foreach (var type in PlainRoutePayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }

            TestAssert.Equal("GameFrameworkAtGodot.Runtime.FairyGui", type.Namespace);
        }

        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));
        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("UIForm", StringComparison.Ordinal), "Core runtime source must not reference UIForm adapter types.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not depend on Project Default.");

        foreach (var relative in RouteSourceFiles())
        {
            var source = File.ReadAllText(Path.Combine(root, relative));
            foreach (var token in new[] { "using Godot", "global::FairyGUI", "FairyGUI.", "Godot.Node", "Godot.Control", "Godot.Resource", "PackedScene", "ResourceLoader", "SceneTree", "Variant" })
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{relative} should not expose concrete Godot/FairyGUI runtime tokens.");
            }
        }
    }

    public static void EvidenceDocumentsScreenRouteCoverage()
    {
        var evidence = File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), EvidenceRelativePath));

        TestAssert.True(evidence.Contains("Story 002", StringComparison.Ordinal), "Evidence should identify Story 002.");
        TestAssert.True(evidence.Contains("FAIRYGUI_UIFORM_RUNTIME_STACK_STORY_002_ROUTE_READY", StringComparison.Ordinal), "Evidence should include the Story 002 route marker.");
        TestAssert.True(evidence.Contains("FairyGuiUiFormNavigationTests", StringComparison.Ordinal), "Evidence should link the route tests.");
        TestAssert.True(evidence.Contains("Home -> Guide -> Back", StringComparison.Ordinal), "Evidence should document the route flow.");
        TestAssert.True(evidence.Contains("gf.ui.fairygui.route.resource_unresolved", StringComparison.Ordinal), "Evidence should list resource diagnostics.");
        TestAssert.True(evidence.Contains("gf.ui.fairygui.route.stack_open_failed", StringComparison.Ordinal), "Evidence should list route open failure diagnostics.");
        TestAssert.True(evidence.Contains("LIVE VISUAL ROUTING CLAIM", StringComparison.Ordinal), "Evidence should record the Story 005 visual route migration proof.");
        TestAssert.True(evidence.Contains("Manual/Godot visual walkthrough after Story 004 stack-route integration: PASS", StringComparison.Ordinal), "Evidence should record the fresh visual route pass.");
    }

    private static FairyGuiUiFormScreenRouter CreateRouter(
        out RecordingResourceService resources,
        out BufferedFrameworkDiagnostics diagnostics)
    {
        resources = CreateResourceService(includeHome: true, includeGuide: true);
        diagnostics = new BufferedFrameworkDiagnostics();
        return new FairyGuiUiFormScreenRouter(
            CreateRouteRegistry(),
            CreateUiFormRegistry(),
            resources,
            new FairyGuiUiFormStack(instanceIdFactory: CreateSequentialGuidFactory()),
            diagnostics);
    }

    private static FairyGuiUiFormScreenRouteRegistry CreateRouteRegistry()
    {
        return FairyGuiUiFormScreenRouteRegistry.Create(
        [
            new FairyGuiUiFormScreenRouteDescriptor(HomeRouteId, FrameworkHomeBinding.UiKey, displayName: "Framework Home"),
            new FairyGuiUiFormScreenRouteDescriptor(GuideRouteId, FrameworkGuideBinding.UiKey, displayName: "Framework Guide")
        ]);
    }

    private static FairyGuiUiFormRegistry CreateUiFormRegistry()
    {
        return FairyGuiUiFormRegistry.Create(
        [
            new FairyGuiUiFormDescriptor(
                FrameworkHomeBinding.UiKey,
                UiLayer.Screen,
                FrameworkHomeBinding.UiKey,
                FrameworkHomeBinding.PackageName,
                FrameworkHomeBinding.ComponentName,
                nameof(FrameworkHomeBinding)),
            new FairyGuiUiFormDescriptor(
                FrameworkGuideBinding.UiKey,
                UiLayer.Screen,
                FrameworkGuideBinding.UiKey,
                FrameworkGuideBinding.PackageName,
                FrameworkGuideBinding.ComponentName,
                nameof(FrameworkGuideBinding))
        ]);
    }

    private static RecordingResourceService CreateResourceService(
        bool includeHome = false,
        bool includeGuide = false,
        bool includeNotice = false)
    {
        var entries = new List<ResourceCatalogEntry>();
        if (includeHome)
        {
            entries.Add(CreatePackageEntry(FrameworkHomeBinding.UiKey, FrameworkHomeBinding.PackageName, "FairyGUI Home Package"));
        }

        if (includeGuide)
        {
            entries.Add(CreatePackageEntry(FrameworkGuideBinding.UiKey, FrameworkGuideBinding.PackageName, "FairyGUI Guide Package"));
        }

        if (includeNotice)
        {
            entries.Add(CreatePackageEntry("ui.fairygui.notice", "FrameworkNotice", "FairyGUI Notice Package"));
        }

        return new RecordingResourceService(new ResourceCatalog(entries));
    }

    private static ResourceCatalogEntry CreatePackageEntry(string key, string packageName, string displayName)
    {
        return new ResourceCatalogEntry(
            key,
            ResourceCatalogCategory.Ui,
            $"res://addons/game_framework_project_default/fairygui/{packageName}/{packageName}_fui.bytes",
            ResourceCatalogEntry.BytesExpectedType,
            ResourceLoadMode.DeferredSynchronous,
            ResourceCachePolicy.Session,
            ResourceCatalogSource.EditorAuthored,
            packageName,
            displayName);
    }

    private static void AssertFailedResult(
        FairyGuiUiFormScreenRouteResult result,
        string expectedCode,
        FairyGuiUiFormScreenRouteFailureStage expectedStage,
        FairyGuiUiFormScreenRouteFallbackDecision expectedFallback)
    {
        TestAssert.Equal(FairyGuiUiFormScreenRouteStatus.Failed, result.Status);
        TestAssert.Equal(expectedStage, result.Stage);
        TestAssert.Equal(expectedFallback, result.FallbackDecision);
        AssertRouteDiagnostic(result.Diagnostics, expectedCode, expectedStage);
    }

    private static void AssertRouteDiagnostic(
        IReadOnlyList<FairyGuiUiFormScreenRouteDiagnostic> diagnostics,
        string expectedCode,
        FairyGuiUiFormScreenRouteFailureStage expectedStage)
    {
        TestAssert.True(diagnostics.Any(diagnostic => diagnostic.Code == expectedCode), "Expected route diagnostic: " + expectedCode);
        var diagnostic = diagnostics.First(diagnostic => diagnostic.Code == expectedCode);
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.Equal(expectedStage, diagnostic.Stage);
        TestAssert.True(!diagnostic.BlocksCoreBoot, "Screen route diagnostics must not block reusable Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), "Route diagnostics should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), "Route diagnostics should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Route diagnostics should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-013"), "Route diagnostics should trace UI contract boundary.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "Route diagnostics should trace diagnostics.");
        TestAssert.True(diagnostic.SuggestedAction.Label.Contains("screen route", StringComparison.Ordinal), "Route diagnostics should include a route action label.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.DocumentPath), "Route diagnostics should link evidence.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static IReadOnlyList<Type> PlainRoutePayloadTypes()
    {
        return
        [
            typeof(FairyGuiUiFormScreenRouter),
            typeof(FairyGuiUiFormScreenRouteRegistry),
            typeof(FairyGuiUiFormScreenRouteDescriptor),
            typeof(FairyGuiUiFormScreenRoutePolicy),
            typeof(FairyGuiUiFormScreenBackStackEntry),
            typeof(FairyGuiUiFormScreenRouteResult),
            typeof(FairyGuiUiFormScreenRouteDiagnostic),
            typeof(FairyGuiUiFormScreenRouteRegistrationResult),
            typeof(FairyGuiUiFormScreenRouteOperation),
            typeof(FairyGuiUiFormScreenRouteStatus),
            typeof(FairyGuiUiFormScreenRouteFailureStage),
            typeof(FairyGuiUiFormScreenRouteFallbackDecision)
        ];
    }

    private static IEnumerable<string> RouteSourceFiles()
    {
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormScreenRouteModels.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormScreenRouter.cs");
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

    private static void AssertNoForbiddenRuntimeType(Type owner, Type type)
    {
        foreach (var candidate in FlattenType(type))
        {
            var effectiveType = Nullable.GetUnderlyingType(candidate) ?? candidate;
            TestAssert.True(
                !typeof(Godot.GodotObject).IsAssignableFrom(effectiveType),
                $"{owner.Name} exposes Godot object type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("Godot.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes Godot namespace type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("FairyGUI.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes FairyGUI namespace type {effectiveType.FullName}.");
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        yield return effectiveType;

        if (effectiveType.HasElementType && effectiveType.GetElementType() is { } elementType)
        {
            foreach (var nested in FlattenType(elementType))
            {
                yield return nested;
            }
        }

        if (effectiveType.IsGenericType)
        {
            foreach (var argument in effectiveType.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("res://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("/Users/", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("PackedScene(", StringComparison.OrdinalIgnoreCase),
            $"Value should stay sanitized, got: {value}");
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("eeeeeeee-eeee-eeee-eeee-" + text);
        };
    }

    private static Func<Guid> CreateFailingSecondGuidFactory()
    {
        var next = 0;
        return () =>
        {
            next++;
            if (next == 1)
            {
                return Guid.Parse("ffffffff-ffff-ffff-ffff-000000000001");
            }

            throw new InvalidOperationException("Intentional route open failure fixture.");
        };
    }

    private sealed class RecordingResourceService : IResourceService
    {
        private readonly ResourceCatalog _catalog;
        private readonly List<string> _resolveCalls = [];

        public RecordingResourceService(ResourceCatalog catalog)
        {
            _catalog = catalog;
        }

        public IReadOnlyList<string> ResolveCalls => _resolveCalls;

        public string ServiceName => "GF-RESOURCE";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public ResourceResolveResult Resolve(string resourceKey)
        {
            var result = _catalog.Resolve(resourceKey);
            _resolveCalls.Add(result.ResourceKey);
            return result;
        }

        public T Load<T>(string resourceKey, ResourceLoadOptions? options = null)
            where T : class
        {
            throw new NotSupportedException("Screen route tests only resolve package keys.");
        }

        public Task<T> LoadAsync<T>(
            string resourceKey,
            ResourceLoadOptions? options,
            CancellationToken cancellationToken)
            where T : class
        {
            throw new NotSupportedException("Screen route tests only resolve package keys.");
        }

        public bool TryGetCached<T>(string resourceKey, out T resource)
            where T : class
        {
            resource = null!;
            return false;
        }

        public ResourceCacheLookupResult InspectCache(string resourceKey)
        {
            var result = _catalog.Resolve(resourceKey);
            if (result.Succeeded)
            {
                return ResourceCacheLookupResult.Miss(new ResourceCatalogEntry(
                    result.ResourceKey,
                    result.Category!.Value,
                    "res://addons/game_framework_project_default/fairygui/cache_probe.bytes",
                    result.ExpectedType ?? ResourceCatalogEntry.ResourceExpectedType,
                    result.LoadMode!.Value,
                    result.CachePolicy!.Value,
                    result.Source!.Value));
            }

            return ResourceKey.TryNormalize(resourceKey, out var normalizedKey)
                ? ResourceCacheLookupResult.Unknown(normalizedKey)
                : ResourceCacheLookupResult.Invalid(resourceKey);
        }

        public ResourceCacheLookupResult InspectCache<T>(string resourceKey)
            where T : class
        {
            return InspectCache(resourceKey);
        }

        public ResourceReleaseResult Release(string resourceKey)
        {
            return ResourceReleaseResult.NotCached(resourceKey);
        }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
