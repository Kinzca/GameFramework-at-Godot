using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class FairyGuiUiFormModalTests
{
    private const string HomeRouteId = "home";
    private const string GuideRouteId = "guide";
    private const string PopupUiKey = "ui.fairygui.notice";
    private const string ModalUiKey = "ui.fairygui.confirm";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";

    public static void PopupOpenCloseKeepsActiveScreenAndBackStackStable()
    {
        var router = CreateRouter(out var controller, out _);
        var home = router.NavigateTo(HomeRouteId);

        var popup = controller.OpenPopup(new FairyGuiUiFormPopupModalOpenRequest(
            PopupUiKey,
            "test.popup",
            ownerScope: "home.notice"));

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(popup.Succeeded, popup.Message);
        TestAssert.Equal(FairyGuiUiFormPopupModalOperation.OpenPopup, popup.Operation);
        TestAssert.Equal(FairyGuiUiFormPopupModalStatus.Succeeded, popup.Status);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Popup, popup.LayerRole);
        TestAssert.Equal(HomeRouteId, router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, router.BackStack.Count);
        TestAssert.True(router.Stack.IsOpen(FrameworkHomeBinding.UiKey), "Home screen should remain open.");
        TestAssert.True(router.Stack.IsOpen(PopupUiKey), "Popup should be open above Home.");

        var close = controller.CloseAsync(
            new FairyGuiUiFormPopupModalCloseRequest(popup.Handle!, "test.popup"),
            CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(close.Succeeded, close.Message);
        TestAssert.Equal(FairyGuiUiFormPopupModalStatus.Succeeded, close.Status);
        TestAssert.Equal(HomeRouteId, router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, router.BackStack.Count);
        TestAssert.True(router.Stack.IsOpen(FrameworkHomeBinding.UiKey), "Home screen should remain open after popup close.");
        TestAssert.True(!router.Stack.IsOpen(PopupUiKey), "Popup should be removed after close.");
        TestAssert.Equal(FairyGuiUiFormLayerRole.Screen, router.Stack.Top!.LayerRole);
    }

    public static void ModalOpenRecordsBlockingStateAboveScreenAndPopup()
    {
        var router = CreateRouter(out var controller, out _);
        var home = router.NavigateTo(HomeRouteId);
        var popup = controller.OpenPopup(new FairyGuiUiFormPopupModalOpenRequest(
            PopupUiKey,
            "test.modal",
            ownerScope: "home.notice"));

        var modal = controller.OpenModal(new FairyGuiUiFormPopupModalOpenRequest(
            ModalUiKey,
            "test.modal",
            ownerScope: "confirm",
            blockingSource: FairyGuiUiFormModalBlockingSource.TestSeam));

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(popup.Succeeded, popup.Message);
        TestAssert.True(modal.Succeeded, modal.Message);
        TestAssert.Equal(FairyGuiUiFormPopupModalOperation.OpenModal, modal.Operation);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Modal, modal.LayerRole);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Modal, router.Stack.Top!.LayerRole);
        TestAssert.True(modal.BlockingState.BlocksLowerLayers, "Modal should record lower-layer blocking.");
        TestAssert.Equal(FairyGuiUiFormModalBlockingSource.TestSeam, modal.BlockingState.Source);
        TestAssert.Equal(modal.Handle, modal.BlockingState.ActiveModalHandle);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, modal.BlockingState.ActiveScreenUiKey);
        TestAssert.True(modal.BlockingState.BlockedLayers.Contains(UiLayer.Screen), "Modal should block Screen layer.");
        TestAssert.True(modal.BlockingState.BlockedLayers.Contains(UiLayer.Popup), "Modal should block Popup layer.");
        TestAssert.True(controller.BlockingState.BlocksLowerLayers, "Controller should expose active modal blocking state.");
        TestAssert.Equal(ModalUiKey, controller.BlockingState.ActiveModalUiKey);
    }

    public static void ModalCloseRestoresBlockingStateAndAlreadyClosedIsExplicit()
    {
        var router = CreateRouter(out var controller, out _);
        var home = router.NavigateTo(HomeRouteId);
        var modal = controller.OpenModal(new FairyGuiUiFormPopupModalOpenRequest(
            ModalUiKey,
            "test.modal",
            ownerScope: "confirm"));

        var closed = controller.CloseAsync(
            new FairyGuiUiFormPopupModalCloseRequest(modal.Handle!, "test.modal"),
            CancellationToken.None).GetAwaiter().GetResult();
        var repeated = controller.CloseAsync(
            new FairyGuiUiFormPopupModalCloseRequest(modal.Handle!, "test.modal"),
            CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(modal.Succeeded, modal.Message);
        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.True(!closed.BlockingState.BlocksLowerLayers, "Modal close should clear blocking state.");
        TestAssert.True(!controller.BlockingState.BlocksLowerLayers, "Controller blocking state should be cleared.");
        TestAssert.Equal(HomeRouteId, router.ActiveScreen!.RouteId);
        TestAssert.True(router.Stack.IsOpen(FrameworkHomeBinding.UiKey), "Home screen should remain active.");
        TestAssert.True(!router.Stack.IsOpen(ModalUiKey), "Modal should be removed from stack.");
        TestAssert.Equal(FairyGuiUiFormPopupModalStatus.AlreadyClosed, repeated.Status);
        TestAssert.True(repeated.IsNoOp, "Repeated modal close should be an explicit no-op.");
        AssertPopupModalDiagnostic(repeated.Diagnostics, "gf.ui.fairygui.popup_modal.already_closed");
    }

    public static void PopupModalFailuresAreDiagnosticAndDoNotBlockFallbackUi()
    {
        var host = new RecordingPopupModalSurfaceHost();
        var router = CreateRouter(host, out var controller, out var diagnostics);
        var home = router.NavigateTo(HomeRouteId);

        var missing = controller.OpenModal(new FairyGuiUiFormPopupModalOpenRequest(
            "ui.fairygui.missing",
            "test.modal"));
        var unsupported = controller.OpenModal(new FairyGuiUiFormPopupModalOpenRequest(
            FrameworkHomeBinding.UiKey,
            "test.modal"));

        var modal = controller.OpenModal(new FairyGuiUiFormPopupModalOpenRequest(
            ModalUiKey,
            "test.modal",
            ownerScope: "confirm"));
        host.NextCloseResult = FairyGuiUiFormSurfaceResult.Failed(
            "gf.ui.fairygui.host_close_failed.test",
            "Test host close failure.");
        var hostCloseFailure = controller.CloseAsync(
            new FairyGuiUiFormPopupModalCloseRequest(modal.Handle!, "test.modal"),
            CancellationToken.None).GetAwaiter().GetResult();

        var missingHandle = controller.CloseAsync(
            new FairyGuiUiFormPopupModalCloseRequest(
                new UiHandle(Guid.Parse("abababab-abab-abab-abab-000000000001"), ModalUiKey, UiLayer.Overlay),
                "test.modal"),
            CancellationToken.None).GetAwaiter().GetResult();

        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var fallback = root.GetService<IUiService>();
        var fallbackOpen = fallback
            .OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter().GetResult();
        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(home.Succeeded, home.Message);
        AssertFailedResult(missing, FairyGuiUiFormPopupModalStatus.MissingDescriptor, "gf.ui.fairygui.popup_modal.uiform_missing");
        AssertFailedResult(unsupported, FairyGuiUiFormPopupModalStatus.UnsupportedSurface, "gf.ui.fairygui.popup_modal.unsupported_surface");
        AssertFailedResult(hostCloseFailure, FairyGuiUiFormPopupModalStatus.HostCloseFailed, "gf.ui.fairygui.popup_modal.host_close_failed");
        AssertFailedResult(missingHandle, FairyGuiUiFormPopupModalStatus.MissingHandle, "gf.ui.fairygui.popup_modal.missing_handle");
        TestAssert.True(router.Stack.IsOpen(ModalUiKey), "Host close failure should keep the modal stack entry retryable.");
        TestAssert.True(controller.BlockingState.BlocksLowerLayers, "Host close failure should keep modal blocking state active.");
        TestAssert.True(diagnostics.Records.Any(record => record.Code == "gf.ui.fairygui.popup_modal.host_close_failed"), "Host close failure should emit diagnostics.");
        TestAssert.True(
            diagnostics.Records.Where(record => record.Code.StartsWith("gf.ui.fairygui.popup_modal.", StringComparison.Ordinal)).All(record => !record.BlocksBoot),
            "Popup/modal diagnostics must not block reusable Core boot.");
        TestAssert.True(fallback is FallbackUiService, "Core boot should retain fallback UI independently of popup/modal failures.");
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackOpen.Status);
    }

    public static void PopupModalPayloadsAndCoreBoundaryRemainClean()
    {
        foreach (var type in PlainPopupModalPayloadTypes())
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

        foreach (var relative in PopupModalSourceFiles())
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

    public static void EvidenceDocumentsPopupModalLifecycleAndVisualBoundary()
    {
        var evidence = File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), EvidenceRelativePath));

        TestAssert.True(evidence.Contains("Story 003", StringComparison.Ordinal), "Evidence should identify Story 003.");
        TestAssert.True(evidence.Contains("FAIRYGUI_UIFORM_RUNTIME_STACK_STORY_003_POPUP_MODAL_READY", StringComparison.Ordinal), "Evidence should include the Story 003 popup/modal marker.");
        TestAssert.True(evidence.Contains("FairyGuiUiFormModalTests", StringComparison.Ordinal), "Evidence should link the modal tests.");
        TestAssert.True(evidence.Contains("popup/modal lifecycle", StringComparison.OrdinalIgnoreCase), "Evidence should describe popup/modal lifecycle coverage.");
        TestAssert.True(evidence.Contains("gf.ui.fairygui.popup_modal.host_close_failed", StringComparison.Ordinal), "Evidence should list host close failure diagnostics.");
        TestAssert.True(evidence.Contains("Manual visual blocking checks: NOT RUN", StringComparison.Ordinal), "Evidence should not claim visual blocking PASS.");
    }

    private static FairyGuiUiFormScreenRouter CreateRouter(
        out FairyGuiUiFormPopupModalController controller,
        out BufferedFrameworkDiagnostics diagnostics)
    {
        return CreateRouter(surfaceHost: null, out controller, out diagnostics);
    }

    private static FairyGuiUiFormScreenRouter CreateRouter(
        IFairyGuiUiFormSurfaceHost? surfaceHost,
        out FairyGuiUiFormPopupModalController controller,
        out BufferedFrameworkDiagnostics diagnostics)
    {
        diagnostics = new BufferedFrameworkDiagnostics();
        var stack = new FairyGuiUiFormStack(instanceIdFactory: CreateSequentialGuidFactory());
        var registry = CreateUiFormRegistry();
        var router = new FairyGuiUiFormScreenRouter(
            CreateRouteRegistry(),
            registry,
            CreateResourceService(includeHome: true, includeGuide: true),
            stack,
            diagnostics);
        controller = new FairyGuiUiFormPopupModalController(registry, stack, surfaceHost, diagnostics);
        return router;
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
                nameof(FrameworkGuideBinding)),
            new FairyGuiUiFormDescriptor(
                PopupUiKey,
                UiLayer.Popup,
                PopupUiKey,
                "FrameworkNotice",
                "framework_notice_main",
                "FrameworkNoticeBinding"),
            new FairyGuiUiFormDescriptor(
                ModalUiKey,
                UiLayer.Overlay,
                ModalUiKey,
                "FrameworkConfirm",
                "framework_confirm_main",
                "FrameworkConfirmBinding")
        ]);
    }

    private static RecordingResourceService CreateResourceService(bool includeHome, bool includeGuide)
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
        FairyGuiUiFormPopupModalResult result,
        FairyGuiUiFormPopupModalStatus expectedStatus,
        string expectedCode)
    {
        TestAssert.Equal(expectedStatus, result.Status);
        TestAssert.True(result.Failed, "Expected failed popup/modal result: " + expectedStatus);
        AssertPopupModalDiagnostic(result.Diagnostics, expectedCode);
    }

    private static void AssertPopupModalDiagnostic(
        IReadOnlyList<FairyGuiUiFormPopupModalDiagnostic> diagnostics,
        string expectedCode)
    {
        TestAssert.True(diagnostics.Any(diagnostic => diagnostic.Code == expectedCode), "Expected popup/modal diagnostic: " + expectedCode);
        var diagnostic = diagnostics.First(diagnostic => diagnostic.Code == expectedCode);
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!diagnostic.BlocksCoreBoot, "Popup/modal diagnostics must not block reusable Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), "Popup/modal diagnostics should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Popup/modal diagnostics should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-013"), "Popup/modal diagnostics should trace UI contract boundary.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "Popup/modal diagnostics should trace diagnostics.");
        TestAssert.True(diagnostic.SuggestedAction.Label.Contains("popup/modal", StringComparison.Ordinal), "Popup/modal diagnostics should include a popup/modal action label.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.DocumentPath), "Popup/modal diagnostics should link evidence.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static IReadOnlyList<Type> PlainPopupModalPayloadTypes()
    {
        return
        [
            typeof(FairyGuiUiFormPopupModalController),
            typeof(FairyGuiUiFormPopupModalOpenRequest),
            typeof(FairyGuiUiFormPopupModalCloseRequest),
            typeof(FairyGuiUiFormPopupModalResult),
            typeof(FairyGuiUiFormPopupModalDiagnostic),
            typeof(FairyGuiUiFormModalBlockingState),
            typeof(FairyGuiUiFormPopupModalOperation),
            typeof(FairyGuiUiFormPopupModalStatus),
            typeof(FairyGuiUiFormModalBlockingSource)
        ];
    }

    private static IEnumerable<string> PopupModalSourceFiles()
    {
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormPopupModalModels.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormPopupModalController.cs");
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
            return Guid.Parse("dddddddd-dddd-dddd-dddd-" + text);
        };
    }

    private sealed class RecordingResourceService : IResourceService
    {
        private readonly ResourceCatalog _catalog;

        public RecordingResourceService(ResourceCatalog catalog)
        {
            _catalog = catalog;
        }

        public string ServiceName => "GF-RESOURCE";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public ResourceResolveResult Resolve(string resourceKey)
        {
            return _catalog.Resolve(resourceKey);
        }

        public T Load<T>(string resourceKey, ResourceLoadOptions? options = null)
            where T : class
        {
            throw new NotSupportedException("Popup/modal tests only resolve screen package keys.");
        }

        public Task<T> LoadAsync<T>(
            string resourceKey,
            ResourceLoadOptions? options,
            CancellationToken cancellationToken)
            where T : class
        {
            throw new NotSupportedException("Popup/modal tests only resolve screen package keys.");
        }

        public bool TryGetCached<T>(string resourceKey, out T resource)
            where T : class
        {
            resource = null!;
            return false;
        }

        public ResourceCacheLookupResult InspectCache(string resourceKey)
        {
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

    private sealed class RecordingPopupModalSurfaceHost : IFairyGuiUiFormSurfaceHost
    {
        public string HostName => "test.fairygui_popup_modal.host";

        public int ActiveSurfaceCount => 0;

        public FairyGuiUiFormSurfaceResult? NextCloseResult { get; set; }

        public List<UiHandle> CloseRequests { get; } = [];

        public Task<FairyGuiUiFormSurfaceResult> OpenAsync(
            FairyGuiUiFormSurfaceRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FairyGuiUiFormSurfaceResult.Opened());
        }

        public Task<FairyGuiUiFormSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            return Task.FromResult(NextCloseResult ?? FairyGuiUiFormSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
