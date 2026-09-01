using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiUiFormAdapterLifecycleTests
{
    public static void AdapterOpensRegisteredUiFormThroughRegistryAndResourceService()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey)));
        var host = new RecordingFairyGuiUiFormSurfaceHost();
        var adapter = CreateInitializedAdapter(host, resourceAdapter, out var diagnostics, out var eventBus, out _);
        var openedEvents = new List<UiOpenedEvent>();
        var closedEvents = new List<UiClosedEvent>();
        var failedEvents = new List<UiOpenFailedEvent>();
        var owner = new object();
        eventBus.Subscribe<UiOpenedEvent>(owner, openedEvents.Add);
        eventBus.Subscribe<UiClosedEvent>(owner, closedEvents.Add);
        eventBus.Subscribe<UiOpenFailedEvent>(owner, failedEvents.Add);

        var opened = adapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(opened.Succeeded, opened.Message);
        TestAssert.Equal(UiOpenStatus.Opened, opened.Status);
        TestAssert.Equal("ui.fairygui.home", opened.UiKey);
        TestAssert.True(opened.Handle is not null, "Successful UIForm open should include a UiHandle.");
        TestAssert.True(adapter.IsOpen("ui.fairygui.home"), "Adapter should report the opened UIForm by key.");
        TestAssert.Equal(1, adapter.OpenHandles.Count);
        TestAssert.Equal(1, adapter.ActiveHostSurfaceCount);
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal("ui.fairygui.home", resourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, resourceAdapter.LastRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, resourceAdapter.LastRequest.ExpectedType);
        TestAssert.True(resourceAdapter.LastRequest.ReportProgress, "UIForm package loads should request progress reporting.");
        TestAssert.Equal(1, host.OpenRequests.Count);
        TestAssert.Equal("ui.fairygui.home", host.OpenRequests[0].UiKey);
        TestAssert.Equal("FrameworkHome", host.OpenRequests[0].PackageName);
        TestAssert.Equal("framework_home_main", host.OpenRequests[0].ComponentName);
        TestAssert.Equal("FrameworkHomeBinding", host.OpenRequests[0].GeneratedBindingTypeName);
        TestAssert.Equal(resourceAdapter.LastRequest.ResourcePath, host.OpenRequests[0].PackageResourcePath);
        TestAssert.True(host.OpenRequests[0].LoadedPackageResource is LoadedFairyGuiPackage, "Host should receive the GF-RESOURCE loaded package object.");
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.LoadingPackage);
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.Opening);
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.Opened);
        TestAssert.Equal(1, openedEvents.Count);
        TestAssert.Equal(0, closedEvents.Count);
        TestAssert.Equal(0, failedEvents.Count);
        TestAssert.True(
            diagnostics.Recent().All(record => record.SystemId != "GF-UI"),
            "Happy path UIForm open should not emit GF-UI diagnostics.");
    }

    public static void AdapterCloseRetryShutdownAndFailedOpenCleanupAreIdempotent()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey)));
        var host = new RecordingFairyGuiUiFormSurfaceHost();
        var adapter = CreateInitializedAdapter(host, resourceAdapter, out var diagnostics, out var eventBus, out var resourceService);
        var closedEvents = new List<UiClosedEvent>();
        var owner = new object();
        eventBus.Subscribe<UiClosedEvent>(owner, closedEvents.Add);

        var opened = adapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var closed = adapter
            .CloseAsync(opened.Handle!, new UiCloseOptions(immediate: true, reason: "unit-test"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var repeated = adapter
            .CloseAsync(opened.Handle!, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.Equal(UiCloseStatus.Closed, closed.Status);
        TestAssert.Equal(UiCloseStatus.UnknownHandle, repeated.Status);
        TestAssert.Equal("gf.ui.handle.unknown", repeated.ErrorCode);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, adapter.ActiveHostSurfaceCount);
        TestAssert.Equal(1, closedEvents.Count);
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.Closing);
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.Closed);
        AssertUiDiagnostic(diagnostics, "gf.ui.handle.unknown");

        host.NextOpenResult = FairyGuiUiFormSurfaceResult.MissingComponent("framework_guide_main");
        host.AddSurfaceBeforeFailedOpen = true;
        var failedOpen = adapter
            .OpenAsync("ui.fairygui.guide", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var cacheAfterFailedOpen = resourceService.InspectCache("ui.fairygui.guide");

        TestAssert.True(!failedOpen.Succeeded, "Missing component should fail open without owning a handle.");
        TestAssert.Equal("gf.ui.fairygui.component_missing", failedOpen.ErrorCode);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, adapter.ActiveHostSurfaceCount);
        TestAssert.True(host.CloseRequests.Any(handle => handle.UiKey == "ui.fairygui.guide"), "Failed-open rollback should ask host to close the partial surface.");
        TestAssert.Equal(ResourceCacheLookupStatus.Released, cacheAfterFailedOpen.Status);
        AssertUiDiagnostic(diagnostics, "gf.ui.fairygui.component_missing");
        host.NextOpenResult = null;
        host.AddSurfaceBeforeFailedOpen = false;

        var retryable = adapter
            .OpenAsync("ui.fairygui.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        host.NextCloseResult = FairyGuiUiFormSurfaceResult.Failed(
            "gf.ui.fairygui.host_close_failed.test",
            "Test UIForm host close failed.");
        var closeFailed = adapter
            .CloseAsync(retryable.Handle!, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(UiCloseStatus.Failed, closeFailed.Status);
        TestAssert.True(adapter.IsOpen("ui.fairygui.loading"), "Failed close should keep the handle retryable.");
        TestAssert.Equal(1, adapter.OpenHandles.Count);
        TestAssert.Equal(1, adapter.ActiveHostSurfaceCount);
        var closeFailureDiagnostic = AssertUiDiagnostic(diagnostics, "gf.ui.fairygui.host_close_failed.test");
        TestAssert.Equal(UiLayer.Loading.ToString(), closeFailureDiagnostic.Context["layer"]);

        host.NextCloseResult = null;
        var retriedClose = adapter
            .CloseAsync(retryable.Handle!, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(retriedClose.Succeeded, retriedClose.Message);
        TestAssert.Equal(0, adapter.OpenHandles.Count);

        var shutdownOpen = adapter
            .OpenAsync("ui.fairygui.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(shutdownOpen.Succeeded, shutdownOpen.Message);
        adapter.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, adapter.ActiveHostSurfaceCount);
        TestAssert.Equal(1, host.ShutdownCount);
        AssertLifecycle(adapter, FairyGuiUiFormLifecycleState.Disposed);
    }

    public static void AdapterFailedOpenRollbackIgnoresCanceledRequestToken()
    {
        using var cancellation = new CancellationTokenSource();
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey)));
        var host = new RecordingFairyGuiUiFormSurfaceHost
        {
            NextOpenResult = FairyGuiUiFormSurfaceResult.MissingComponent("framework_guide_main"),
            AddSurfaceBeforeFailedOpen = true,
            BeforeOpenReturn = cancellation.Cancel
        };
        var adapter = CreateInitializedAdapter(host, resourceAdapter, out _, out _, out var resourceService);

        var failed = adapter
            .OpenAsync("ui.fairygui.guide", new UiOpenOptions(UiLayer.Screen), cancellation.Token)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(UiOpenStatus.Failed, failed.Status);
        TestAssert.Equal("gf.ui.fairygui.component_missing", failed.ErrorCode);
        TestAssert.Equal(0, adapter.ActiveHostSurfaceCount);
        TestAssert.Equal(1, host.CloseRequests.Count);
        TestAssert.True(
            host.CloseTokenCanBeCanceled.Single() == false,
            "Failed-open rollback must use an uncancelable cleanup token.");
        TestAssert.Equal(ResourceCacheLookupStatus.Released, resourceService.InspectCache("ui.fairygui.guide").Status);
    }

    public static void AdapterReportsActionableFailureBoundaries()
    {
        var unknownHost = new RecordingFairyGuiUiFormSurfaceHost();
        var unknownAdapter = CreateInitializedAdapter(unknownHost, out var unknownDiagnostics);
        var unknown = unknownAdapter
            .OpenAsync("ui.fairygui.unknown", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal(UiOpenStatus.Failed, unknown.Status);
        TestAssert.Equal("gf.ui.fairygui.uiform.unknown_key", unknown.ErrorCode);
        TestAssert.Equal(0, unknownHost.OpenRequests.Count);
        AssertUiDiagnostic(unknownDiagnostics, "gf.ui.fairygui.uiform.unknown_key");

        var pluginHost = new RecordingFairyGuiUiFormSurfaceHost
        {
            NextOpenResult = FairyGuiUiFormSurfaceResult.PluginUnavailable()
        };
        var pluginAdapter = CreateInitializedAdapter(pluginHost, out var pluginDiagnostics);
        var pluginMissing = pluginAdapter
            .OpenAsync("ui.fairygui.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.plugin_missing", pluginMissing.ErrorCode);
        AssertUiDiagnostic(pluginDiagnostics, "gf.ui.fairygui.plugin_missing");

        var packageHost = new RecordingFairyGuiUiFormSurfaceHost
        {
            NextOpenResult = FairyGuiUiFormSurfaceResult.MissingPackage("FrameworkHome")
        };
        var packageAdapter = CreateInitializedAdapter(packageHost, out var packageDiagnostics);
        var packageMissing = packageAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.package_missing", packageMissing.ErrorCode);
        TestAssert.Equal(0, packageAdapter.OpenHandles.Count);
        TestAssert.Equal(0, packageAdapter.ActiveHostSurfaceCount);
        AssertUiDiagnostic(packageDiagnostics, "gf.ui.fairygui.package_missing");

        var bindingHost = new RecordingFairyGuiUiFormSurfaceHost
        {
            NextOpenResult = FairyGuiUiFormSurfaceResult.BindingMismatch("FrameworkHomeBinding")
        };
        var bindingAdapter = CreateInitializedAdapter(bindingHost, out var bindingDiagnostics);
        var bindingMismatch = bindingAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.binding_mismatch", bindingMismatch.ErrorCode);
        AssertUiDiagnostic(bindingDiagnostics, "gf.ui.fairygui.binding_mismatch");

        var loadFailAdapter = CreateInitializedAdapter(
            new RecordingFairyGuiUiFormSurfaceHost(),
            new RecordingResourceLoadAdapter(_ => ResourceLoadAdapterResult.Failed(
                "gf.resource.load.fairygui.test_failed",
                "Test FairyGUI package load failed.")),
            out var loadFailDiagnostics,
            out _,
            out _);
        var loadFailed = loadFailAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.package_load_failed", loadFailed.ErrorCode);
        AssertUiDiagnostic(loadFailDiagnostics, "gf.ui.fairygui.package_load_failed");

        var categoryAdapter = CreateInitializedAdapter(
            new RecordingFairyGuiUiFormSurfaceHost(),
            new RecordingResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey))),
            out var categoryDiagnostics,
            out _,
            out _,
            CreateCatalogWithHomeEntry(ResourceCatalogCategory.Generic, ResourceCatalogEntry.BytesExpectedType));
        var categoryMismatch = categoryAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.package_category_mismatch", categoryMismatch.ErrorCode);
        AssertUiDiagnostic(categoryDiagnostics, "gf.ui.fairygui.package_category_mismatch");

        var expectedTypeAdapter = CreateInitializedAdapter(
            new RecordingFairyGuiUiFormSurfaceHost(),
            new RecordingResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey))),
            out var typeDiagnostics,
            out _,
            out _,
            CreateCatalogWithHomeEntry(ResourceCatalogCategory.Ui, ResourceCatalogEntry.ControlExpectedType));
        var expectedTypeMismatch = expectedTypeAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal("gf.ui.fairygui.package_expected_type_mismatch", expectedTypeMismatch.ErrorCode);
        AssertUiDiagnostic(typeDiagnostics, "gf.ui.fairygui.package_expected_type_mismatch");

        var duplicateAdapter = CreateInitializedAdapter(new RecordingFairyGuiUiFormSurfaceHost(), out var duplicateDiagnostics);
        var first = duplicateAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var duplicate = duplicateAdapter
            .OpenAsync("ui.fairygui.home", new UiOpenOptions(UiLayer.Screen), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidHandle = duplicateAdapter
            .CloseAsync(new UiHandle(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-000000000001"), "ui.fairygui.home", UiLayer.Screen), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.Equal(UiOpenStatus.AlreadyOpen, duplicate.Status);
        TestAssert.Equal("gf.ui.already_open", duplicate.ErrorCode);
        TestAssert.Equal(UiCloseStatus.UnknownHandle, invalidHandle.Status);
        TestAssert.Equal("gf.ui.handle.unknown", invalidHandle.ErrorCode);
        AssertUiDiagnostic(duplicateDiagnostics, "gf.ui.already_open");
        AssertUiDiagnostic(duplicateDiagnostics, "gf.ui.handle.unknown");
    }

    public static void AdapterKeepsFallbackUiUsableWhenFairyGuiFailsOrAbsent()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var fallback = root.GetService<IUiService>();
        var fallbackResult = fallback
            .OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(fallback is FallbackUiService, "Core-only boot should keep the fallback UI service when FairyGUI adapter is absent.");
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackResult.Status);
        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();

        var failingAdapter = CreateInitializedAdapter(
            new RecordingFairyGuiUiFormSurfaceHost { NextOpenResult = FairyGuiUiFormSurfaceResult.PluginUnavailable() },
            out var diagnostics);
        var failed = failingAdapter
            .OpenAsync("ui.fairygui.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal("gf.ui.fairygui.plugin_missing", failed.ErrorCode);
        AssertUiDiagnostic(diagnostics, "gf.ui.fairygui.plugin_missing");
        TestAssert.True(
            diagnostics.Recent().Where(record => record.Code == "gf.ui.fairygui.plugin_missing").All(record => !record.BlocksBoot),
            "FairyGUI adapter failures must not block Core-only boot.");
    }

    public static void AdapterPayloadsStayPlainAndCoreContractsRemainFairyGuiFree()
    {
        foreach (var type in PlainAdapterPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }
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

        foreach (var relative in PlainAdapterSourceFiles())
        {
            var source = File.ReadAllText(Path.Combine(root, relative));
            foreach (var token in new[] { "using Godot", "global::FairyGUI", "FairyGUI.", "PackedScene", "ResourceLoader", "SceneTree", "Variant" })
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{relative} should not expose concrete Godot/FairyGUI runtime tokens.");
            }
        }
    }

    public static void EvidenceDocumentsAdapterLifecycleCoverage()
    {
        var evidence = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "fairygui-uiform-lifecycle.md"));

        TestAssert.True(evidence.Contains("Story 002", StringComparison.Ordinal), "Evidence should identify the Story 002 scope.");
        TestAssert.True(evidence.Contains("FAIRYGUI_UIFORM_STORY_002_ADAPTER_LIFECYCLE_PASS", StringComparison.Ordinal), "Evidence should include the Story 002 result marker.");
        TestAssert.True(evidence.Contains("FairyGuiUiFormAdapterLifecycleTests", StringComparison.Ordinal), "Evidence should link the adapter lifecycle tests.");
        TestAssert.True(evidence.Contains("Adapter lifecycle/open-close", StringComparison.Ordinal), "Evidence should describe adapter lifecycle coverage.");
        TestAssert.True(evidence.Contains("GF-RESOURCE package key", StringComparison.Ordinal), "Evidence should document resource-backed package loading.");
        TestAssert.True(evidence.Contains("Fallback UI", StringComparison.Ordinal), "Evidence should document fallback behavior.");
        TestAssert.True(evidence.Contains("Live FairyGUI runtime UIForm rendering", StringComparison.Ordinal), "Evidence should track live rendering coverage honestly.");
        TestAssert.True(evidence.Contains("NOT RUN", StringComparison.Ordinal), "Evidence must not claim unrun FairyGUI runtime coverage as PASS.");
    }

    private static FairyGuiUiFormAdapter CreateInitializedAdapter(
        RecordingFairyGuiUiFormSurfaceHost host,
        out DiagnosticsService diagnostics)
    {
        return CreateInitializedAdapter(
            host,
            new RecordingResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new LoadedFairyGuiPackage(request.ResourceKey))),
            out diagnostics,
            out _,
            out _);
    }

    private static FairyGuiUiFormAdapter CreateInitializedAdapter(
        RecordingFairyGuiUiFormSurfaceHost host,
        RecordingResourceLoadAdapter resourceAdapter,
        out DiagnosticsService diagnostics,
        out EventBus eventBus,
        out ResourceService resourceService,
        ResourceCatalog? catalog = null)
    {
        var registration = FairyGuiUiFormRegistry.TryCreate(CreateValidDescriptors(), out var registry);
        TestAssert.True(registration.Succeeded, "Test UIForm registry should be valid.");
        diagnostics = new DiagnosticsService();
        eventBus = new EventBus();
        resourceService = new ResourceService(catalog ?? CreatePackageCatalog(), resourceAdapter);
        var adapter = new FairyGuiUiFormAdapter(registry!, host, CreateSequentialGuidFactory());
        var services = new ServiceRegistry();
        services.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IResourceService>(
            resourceService,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(
            adapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return adapter;
    }

    private static ResourceCatalog CreateCatalogWithHomeEntry(ResourceCatalogCategory category, string expectedType)
    {
        return new ResourceCatalog(
        [
            new ResourceCatalogEntry(
                "ui.fairygui.home",
                category,
                "res://addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes",
                expectedType,
                ResourceLoadMode.DeferredSynchronous,
                ResourceCachePolicy.Session,
                ResourceCatalogSource.EditorAuthored,
                "fairygui-home-package",
                "FairyGUI Home Package")
        ]);
    }

    private static ResourceCatalog CreatePackageCatalog()
    {
        return new ResourceCatalog(
        [
            CreatePackageEntry("ui.fairygui.loading", "FrameworkLoading", "FairyGUI Loading Package"),
            CreatePackageEntry("ui.fairygui.home", "FrameworkHome", "FairyGUI Home Package"),
            CreatePackageEntry("ui.fairygui.guide", "FrameworkGuide", "FairyGUI Guide Package")
        ]);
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

    private static IReadOnlyList<FairyGuiUiFormDescriptor> CreateValidDescriptors()
    {
        return
        [
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.loading",
                UiLayer.Loading,
                "ui.fairygui.loading",
                "FrameworkLoading",
                "framework_load_main",
                "FrameworkLoadingBinding"),
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.home",
                UiLayer.Screen,
                "ui.fairygui.home",
                "FrameworkHome",
                "framework_home_main",
                "FrameworkHomeBinding"),
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.guide",
                UiLayer.Screen,
                "ui.fairygui.guide",
                "FrameworkGuide",
                "framework_guide_main",
                "FrameworkGuideBinding")
        ];
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("cccccccc-cccc-cccc-cccc-" + text);
        };
    }

    private static void AssertLifecycle(FairyGuiUiFormAdapter adapter, FairyGuiUiFormLifecycleState state)
    {
        TestAssert.True(
            adapter.LifecycleSnapshots.Any(snapshot => snapshot.State == state),
            "Expected UIForm lifecycle state: " + state);
    }

    private static FrameworkDiagnosticRecord AssertUiDiagnostic(DiagnosticsService diagnostics, string code)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal(FrameworkDiagnosticRecord.InferSystemId(code), diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), $"{code} should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), $"{code} should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), $"{code} should link setup issue traceability.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include an actionable remediation.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }

        return diagnostic;
    }

    private static IReadOnlyList<Type> PlainAdapterPayloadTypes()
    {
        return
        [
            typeof(FairyGuiUiFormAdapter),
            typeof(IFairyGuiUiFormSurfaceHost),
            typeof(FairyGuiUiFormSurfaceRequest),
            typeof(FairyGuiUiFormSurfaceResult),
            typeof(FairyGuiUiFormSurfaceStatus),
            typeof(FairyGuiUiFormLifecycleSnapshot),
            typeof(UiOpenResult),
            typeof(UiCloseResult),
            typeof(UiOpenedEvent),
            typeof(UiClosedEvent),
            typeof(UiOpenFailedEvent)
        ];
    }

    private static IEnumerable<string> PlainAdapterSourceFiles()
    {
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "FairyGuiUiFormAdapter.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "IFairyGuiUiFormSurfaceHost.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormSurfaceRequest.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormSurfaceResult.cs");
        yield return Path.Combine("packages", "runtime_fairygui", "payload", "src", "GameFramework.Runtime.FairyGui", "Runtime", "FairyGuiUiFormLifecycleSnapshot.cs");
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

    private sealed record LoadedFairyGuiPackage(string ResourceKey);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public RecordingResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.fairygui_uiform";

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

    private sealed class RecordingFairyGuiUiFormSurfaceHost : IFairyGuiUiFormSurfaceHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.fairygui_uiform.host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public FairyGuiUiFormSurfaceResult? NextOpenResult { get; set; }

        public FairyGuiUiFormSurfaceResult? NextCloseResult { get; set; }

        public bool AddSurfaceBeforeFailedOpen { get; set; }

        public Action? BeforeOpenReturn { get; set; }

        public List<FairyGuiUiFormSurfaceRequest> OpenRequests { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public List<bool> CloseTokenCanBeCanceled { get; } = [];

        public int ShutdownCount { get; private set; }

        public Task<FairyGuiUiFormSurfaceResult> OpenAsync(
            FairyGuiUiFormSurfaceRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenRequests.Add(request);
            var result = NextOpenResult ?? FairyGuiUiFormSurfaceResult.Opened();
            if (result.Succeeded || AddSurfaceBeforeFailedOpen)
            {
                _openInstanceIds.Add(request.Handle.InstanceId);
            }

            BeforeOpenReturn?.Invoke();

            return Task.FromResult(result);
        }

        public Task<FairyGuiUiFormSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            CloseTokenCanBeCanceled.Add(cancellationToken.CanBeCanceled);
            if (!_openInstanceIds.Contains(handle.InstanceId))
            {
                return Task.FromResult(FairyGuiUiFormSurfaceResult.UnknownInstance());
            }

            var result = NextCloseResult ?? FairyGuiUiFormSurfaceResult.Closed();
            if (result.Succeeded)
            {
                _openInstanceIds.Remove(handle.InstanceId);
            }

            return Task.FromResult(result);
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShutdownCount++;
            _openInstanceIds.Clear();
            return Task.CompletedTask;
        }
    }
}
