using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotLoadingUiAdapterTests
{
    public static void AdapterOpensAndClosesLoadingUiByResourceKeyThroughUiService()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedUiResource(request.ResourceKey)));
        var host = new RecordingLoadingUiSurfaceHost();
        var adapter = CreateInitializedAdapter(host, resourceAdapter, out var diagnostics, out var eventBus);
        var openedEvents = new List<UiOpenedEvent>();
        var closedEvents = new List<UiClosedEvent>();
        var failedEvents = new List<UiOpenFailedEvent>();
        var owner = new object();
        eventBus.Subscribe<UiOpenedEvent>(owner, openedEvents.Add);
        eventBus.Subscribe<UiClosedEvent>(owner, closedEvents.Add);
        eventBus.Subscribe<UiOpenFailedEvent>(owner, failedEvents.Add);

        var opened = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var closed = adapter
            .CloseAsync(opened.Handle!, new UiCloseOptions(immediate: true, reason: "test-close"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(opened.Succeeded, opened.Message);
        TestAssert.Equal(UiOpenStatus.Opened, opened.Status);
        TestAssert.Equal(GodotLoadingUiAdapter.DefaultLoadingUiKey, opened.UiKey);
        TestAssert.Equal(UiLayer.Loading, opened.Layer);
        TestAssert.True(adapter.IsOpen(GodotLoadingUiAdapter.DefaultLoadingUiKey) == false, "Adapter should no longer report the UI open after close.");
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal(GodotLoadingUiAdapter.DefaultLoadingUiKey, resourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, resourceAdapter.LastRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, resourceAdapter.LastRequest.ExpectedType);
        TestAssert.True(resourceAdapter.LastRequest.ReportProgress, "Loading UI adapter should request progress-capable resource loading.");
        TestAssert.Equal(1, host.OpenRequests.Count);
        TestAssert.True(host.OpenResources.Single() is LoadedUiResource, "Host should receive the loaded GF-RESOURCE object.");
        TestAssert.Equal(1, host.CloseRequests.Count);
        TestAssert.Equal(0, adapter.ActiveHostConnectionCount);
        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.Equal(UiCloseStatus.Closed, closed.Status);
        TestAssert.Equal(opened.Handle, closed.Handle);
        TestAssert.Equal(1, openedEvents.Count);
        TestAssert.Equal(1, closedEvents.Count);
        TestAssert.Equal(0, failedEvents.Count);
        TestAssert.Equal(GodotLoadingUiAdapter.DefaultLoadingUiKey, openedEvents[0].UiKey);
        TestAssert.Equal(GodotLoadingUiAdapter.DefaultLoadingUiKey, closedEvents[0].UiKey);
        TestAssert.True(
            diagnostics.Recent().All(record => record.SystemId != "GF-UI"),
            "Happy-path open/close should not emit GF-UI diagnostics.");
    }

    public static void AdapterBindsAllStartupStatusPhasesToPlainSnapshots()
    {
        var host = new RecordingLoadingUiSurfaceHost();
        var adapter = CreateInitializedAdapter(host, out _);
        var opened = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var handle = opened.Handle!;

        foreach (var phase in Enum.GetValues<DefaultLoadingStatusPhase>())
        {
            var model = phase switch
            {
                DefaultLoadingStatusPhase.Degraded => DefaultLoadingStatusPresenter.Present(
                    phase,
                    CreateDiagnostic(
                        FrameworkDiagnosticSeverity.Warning,
                        "gf.ui.loading.degraded.test",
                        blocksBoot: false)),
                DefaultLoadingStatusPhase.Error => DefaultLoadingStatusPresenter.Present(
                    phase,
                    CreateDiagnostic(
                        FrameworkDiagnosticSeverity.Error,
                        "gf.ui.loading.error.test",
                        blocksBoot: true)),
                _ => DefaultLoadingStatusPresenter.Present(phase)
            };
            var bound = adapter.BindStatusAsync(handle, model, CancellationToken.None).GetAwaiter().GetResult();

            TestAssert.True(bound.Succeeded, bound.Message);
            TestAssert.Equal(GodotLoadingUiStatusBindingStatus.Bound, bound.Status);
            TestAssert.Equal(phase, bound.Snapshot!.Phase);
            TestAssert.Equal(handle.UiKey, bound.Snapshot.UiKey);
            TestAssert.Equal(handle.InstanceId, bound.Snapshot.InstanceId);
            TestAssert.True(bound.Snapshot.DetailLines.Count > 0, "Snapshots should carry readable detail lines.");
        }

        TestAssert.Equal(Enum.GetValues<DefaultLoadingStatusPhase>().Length, host.BoundSnapshots.Count);
        TestAssert.True(adapter.TryGetStatusSnapshot(handle, out var latest), "Adapter should retain the latest plain status snapshot by handle.");
        TestAssert.Equal(DefaultLoadingStatusPhase.Error, latest!.Phase);
        TestAssert.True(
            host.BoundSnapshots.Any(snapshot =>
                snapshot.Phase == DefaultLoadingStatusPhase.SceneLoading &&
                snapshot.ProgressText.Contains("Resource / Scene loading", StringComparison.Ordinal)),
            "Current Project Default model uses SceneLoading as the resource/scene loading state.");
        TestAssert.True(
            host.BoundSnapshots.Any(snapshot =>
                snapshot.Phase == DefaultLoadingStatusPhase.Degraded &&
                snapshot.DegradedText.Contains("gf.ui.loading.degraded.test", StringComparison.Ordinal) &&
                snapshot.CommandHint == "Review action"),
            "Degraded snapshots should expose diagnostic details and an action hint.");
        TestAssert.True(
            host.BoundSnapshots.Any(snapshot =>
                snapshot.Phase == DefaultLoadingStatusPhase.Error &&
                snapshot.ErrorText.Contains("gf.ui.loading.error.test", StringComparison.Ordinal) &&
                snapshot.BlocksStartup),
            "Error snapshots should expose blocking diagnostics without throwing.");
        AssertSnapshotIsPlain(latest);
    }

    public static void AdapterReportsFailureCasesAsNonBlockingDiagnostics()
    {
        var missingHost = new RecordingLoadingUiSurfaceHost();
        var missingAdapter = CreateInitializedAdapter(missingHost, out var missingDiagnostics);
        var missing = missingAdapter
            .OpenAsync("ui.default.missing", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!missing.Succeeded, "Missing UI keys should fail without opening a surface.");
        TestAssert.Equal(UiOpenStatus.Failed, missing.Status);
        TestAssert.Equal("gf.resource.key.unknown", missing.ErrorCode);
        TestAssert.Equal(0, missingHost.OpenRequests.Count);
        AssertUiDiagnostic(missingDiagnostics, "gf.resource.key.unknown");

        var loadFailHost = new RecordingLoadingUiSurfaceHost();
        var loadFailAdapter = CreateInitializedAdapter(
            loadFailHost,
            new RecordingResourceLoadAdapter(_ => ResourceLoadAdapterResult.Failed(
                "gf.resource.load.test_failed",
                "Test resource load failed.")),
            out var loadFailDiagnostics,
            out _);
        var loadFailed = loadFailAdapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!loadFailed.Succeeded, "Resource load failure should fail the open request.");
        TestAssert.Equal("gf.ui.loading.resource_load_failed", loadFailed.ErrorCode);
        TestAssert.Equal(0, loadFailHost.OpenRequests.Count);
        AssertUiDiagnostic(loadFailDiagnostics, "gf.ui.loading.resource_load_failed");

        var invalidHost = new RecordingLoadingUiSurfaceHost
        {
            NextOpenResult = GodotLoadingUiSurfaceResult.InvalidResource("Loaded Loading UI resource is not a supported Control surface.")
        };
        var invalidAdapter = CreateInitializedAdapter(invalidHost, out var invalidDiagnostics);
        var invalid = invalidAdapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!invalid.Succeeded, "Invalid loaded resources should fail without blocking boot.");
        TestAssert.Equal("gf.ui.loading.invalid_resource", invalid.ErrorCode);
        TestAssert.Equal(1, invalidHost.OpenRequests.Count);
        AssertUiDiagnostic(invalidDiagnostics, "gf.ui.loading.invalid_resource");

        var duplicateHost = new RecordingLoadingUiSurfaceHost();
        var duplicateAdapter = CreateInitializedAdapter(duplicateHost, out var duplicateDiagnostics);
        var first = duplicateAdapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var duplicate = duplicateAdapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var closed = duplicateAdapter.CloseAsync(first.Handle!, null, CancellationToken.None).GetAwaiter().GetResult();
        var closeAfterRelease = duplicateAdapter.CloseAsync(first.Handle!, null, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.Equal(UiOpenStatus.AlreadyOpen, duplicate.Status);
        TestAssert.Equal("gf.ui.already_open", duplicate.ErrorCode);
        TestAssert.Equal(1, duplicateHost.OpenRequests.Count);
        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.Equal(UiCloseStatus.UnknownHandle, closeAfterRelease.Status);
        TestAssert.Equal("gf.ui.handle.unknown", closeAfterRelease.ErrorCode);
        AssertUiDiagnostic(duplicateDiagnostics, "gf.ui.already_open");
        AssertUiDiagnostic(duplicateDiagnostics, "gf.ui.handle.unknown");
    }

    public static void AdapterRollsBackHostOpenFailureAndResourceCache()
    {
        var resourceAdapter = new RecordingResourceLoadAdapter(
            request => ResourceLoadAdapterResult.Loaded(new LoadedUiResource(request.ResourceKey)));
        var host = new RecordingLoadingUiSurfaceHost
        {
            NextOpenResult = GodotLoadingUiSurfaceResult.InvalidResource(
                "Loaded Loading UI resource is not a supported Control surface.")
        };
        var adapter = CreateInitializedAdapter(host, resourceAdapter, out var diagnostics, out _, out var resourceService);

        var opened = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var cache = resourceService.InspectCache(GodotLoadingUiAdapter.DefaultLoadingUiKey);

        TestAssert.True(!opened.Succeeded, "Host open failure should fail the UI open request.");
        TestAssert.Equal("gf.ui.loading.invalid_resource", opened.ErrorCode);
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal(1, host.OpenRequests.Count);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(ResourceCacheLookupStatus.Released, cache.Status);
        AssertUiDiagnostic(diagnostics, "gf.ui.loading.invalid_resource");
    }

    public static void AdapterCloseFailureKeepsHandleForRetryAndShutdownCleansLeftovers()
    {
        var host = new RecordingLoadingUiSurfaceHost();
        var adapter = CreateInitializedAdapter(host, out var diagnostics, out var eventBus);
        var closedEvents = new List<UiClosedEvent>();
        var owner = new object();
        eventBus.Subscribe<UiClosedEvent>(owner, closedEvents.Add);

        var opened = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        host.NextCloseResult = GodotLoadingUiSurfaceResult.Failed(
            "gf.ui.loading.host_close_failed.test",
            "Test host close failed.");
        var failed = adapter.CloseAsync(opened.Handle!, null, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(UiCloseStatus.Failed, failed.Status);
        TestAssert.True(adapter.IsOpen(GodotLoadingUiAdapter.DefaultLoadingUiKey), "Failed host close should keep the handle retryable.");
        TestAssert.Equal(1, adapter.OpenHandles.Count);
        TestAssert.Equal(1, host.ActiveConnectionCount);
        TestAssert.Equal(0, closedEvents.Count);
        AssertUiDiagnostic(diagnostics, "gf.ui.loading.host_close_failed.test");

        host.NextCloseResult = null;
        var retried = adapter.CloseAsync(opened.Handle!, null, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(retried.Succeeded, retried.Message);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.Equal(1, closedEvents.Count);

        var second = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(second.Succeeded, second.Message);
        host.NextCloseResult = GodotLoadingUiSurfaceResult.Failed(
            "gf.ui.loading.shutdown_close_failed.test",
            "Test host shutdown close failed.");

        adapter.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.Equal(1, host.ShutdownCount);
        TestAssert.Equal(1, closedEvents.Count);
        AssertUiDiagnostic(diagnostics, "gf.ui.loading.shutdown_close_failed.test");
    }

    public static void AdapterLifecycleCleanupIsRepeatableAndDoesNotDuplicateConnections()
    {
        var host = new RecordingLoadingUiSurfaceHost();
        var adapter = CreateInitializedAdapter(host, out _);

        var first = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.BindStatusAsync(first.Handle!, DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.Booting), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.CloseAsync(first.Handle!, null, CancellationToken.None).GetAwaiter().GetResult();

        var second = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.BindStatusAsync(second.Handle!, DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.SceneLoading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.CloseByKeyAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var third = adapter
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.BindStatusAsync(third.Handle!, DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.EnteringMain), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        adapter.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(3, host.OpenRequests.Count);
        TestAssert.Equal(3, host.BoundSnapshots.Count);
        TestAssert.Equal(3, host.CloseRequests.Count);
        TestAssert.Equal(1, host.ShutdownCount);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.True(!adapter.IsOpen(GodotLoadingUiAdapter.DefaultLoadingUiKey), "Shutdown should clear adapter open state.");
    }

    public static void AdapterPublicPayloadsStayPlainAndGodotFacingTypesStayInControlHostOnly()
    {
        foreach (var type in PlainAdapterPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }
        }

        var root = TestRepository.FindRepositoryRoot();
        foreach (var relative in PlainAdapterSourceFiles())
        {
            var source = File.ReadAllText(Path.Combine(root, relative));
            foreach (var token in new[] { "using Godot", "Control", "PackedScene", "ResourceLoader", "SceneTree", "Variant", "FairyGUI", "UIForm" })
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{relative} should not expose concrete Godot/FairyGUI/UIForm runtime tokens.");
            }
        }

        var controlHost = File.ReadAllText(Path.Combine(
            root,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "GodotLoadingUiControlHost.cs"));
        TestAssert.True(controlHost.Contains("using Godot", StringComparison.Ordinal), "Concrete Godot UI surface should stay isolated in the Control host.");
        TestAssert.True(controlHost.Contains("PackedScene", StringComparison.Ordinal), "PackedScene should only be handled by the isolated Godot Control host.");
    }

    public static void EvidenceDocumentsAdapterLifecycleAndRuntimeCoverageBoundaries()
    {
        var evidence = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-4-loading-ui-adapter.md"));

        TestAssert.True(evidence.Contains("Story 003", StringComparison.Ordinal), "Evidence should identify the Story 003 scope.");
        TestAssert.True(evidence.Contains("GodotLoadingUiAdapterTests", StringComparison.Ordinal), "Evidence should link the adapter-level automated tests.");
        TestAssert.True(evidence.Contains("Adapter lifecycle/status binding", StringComparison.Ordinal), "Evidence should describe the adapter lifecycle coverage.");
        TestAssert.True(evidence.Contains("Godot editor manual play", StringComparison.Ordinal), "Evidence should track editor play coverage honestly.");
        TestAssert.True(evidence.Contains("Godot headless", StringComparison.Ordinal), "Evidence should track headless coverage honestly.");
        TestAssert.True(evidence.Contains("GdUnit", StringComparison.Ordinal), "Evidence should track GdUnit coverage honestly.");
        TestAssert.True(evidence.Contains("Live UI rendering", StringComparison.Ordinal), "Evidence should track live rendering coverage honestly.");
        TestAssert.True(evidence.Contains("NOT RUN", StringComparison.Ordinal), "Evidence must not claim unrun Godot runtime coverage as PASS.");
        TestAssert.True(evidence.Contains("SceneLoading covers resource/scene loading", StringComparison.Ordinal), "Evidence should document the current merged resource/scene loading phase.");
    }

    private static GodotLoadingUiAdapter CreateInitializedAdapter(
        RecordingLoadingUiSurfaceHost host,
        out DiagnosticsService diagnostics)
    {
        return CreateInitializedAdapter(
            host,
            new RecordingResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new LoadedUiResource(request.ResourceKey))),
            out diagnostics,
            out _);
    }

    private static GodotLoadingUiAdapter CreateInitializedAdapter(
        RecordingLoadingUiSurfaceHost host,
        out DiagnosticsService diagnostics,
        out EventBus eventBus)
    {
        return CreateInitializedAdapter(
            host,
            new RecordingResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new LoadedUiResource(request.ResourceKey))),
            out diagnostics,
            out eventBus);
    }

    private static GodotLoadingUiAdapter CreateInitializedAdapter(
        RecordingLoadingUiSurfaceHost host,
        RecordingResourceLoadAdapter resourceAdapter,
        out DiagnosticsService diagnostics,
        out EventBus eventBus)
    {
        return CreateInitializedAdapter(host, resourceAdapter, out diagnostics, out eventBus, out _);
    }

    private static GodotLoadingUiAdapter CreateInitializedAdapter(
        RecordingLoadingUiSurfaceHost host,
        RecordingResourceLoadAdapter resourceAdapter,
        out DiagnosticsService diagnostics,
        out EventBus eventBus,
        out ResourceService resourceService)
    {
        diagnostics = new DiagnosticsService();
        eventBus = new EventBus();
        resourceService = new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog(), resourceAdapter);
        var adapter = new GodotLoadingUiAdapter(host, instanceIdFactory: CreateSequentialGuidFactory());
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IResourceService>(
            resourceService,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IUiService>(
            adapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var context = new FrameworkContext(registry, diagnostics);
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return adapter;
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-" + text);
        };
    }

    private static FrameworkDiagnosticRecord CreateDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        bool blocksBoot)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-UI",
            "Loading UI test diagnostic",
            "Loading UI adapter status binding test diagnostic.",
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Review action",
                    "Inspect the Loading UI adapter test diagnostic.")
            ],
            context:
            new Dictionary<string, string>
            {
                ["ui_key"] = GodotLoadingUiAdapter.DefaultLoadingUiKey
            },
            relatedAdrIds: ["ADR-0009"],
            relatedTraceabilityIds: ["TR-systems-index-013"],
            DateTimeOffset.UnixEpoch,
            blocksBoot,
            FrameworkDiagnosticAudience.Developer);
    }

    private static void AssertUiDiagnostic(DiagnosticsService diagnostics, string code)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal(FrameworkDiagnosticRecord.InferSystemId(code), diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), $"{code} should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0005"), $"{code} should link ADR-0005.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), $"{code} should link ADR-0016.");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertSnapshotIsPlain(GodotLoadingUiStatusSnapshot snapshot)
    {
        foreach (var value in snapshot.DetailLines.Concat(snapshot.ActionLines).Append(snapshot.Message).Append(snapshot.Title))
        {
            AssertSanitized(value);
        }

        foreach (var memberType in PublicMemberTypes(typeof(GodotLoadingUiStatusSnapshot)))
        {
            AssertNoForbiddenRuntimeType(typeof(GodotLoadingUiStatusSnapshot), memberType);
        }
    }

    private static IReadOnlyList<Type> PlainAdapterPayloadTypes()
    {
        return
        [
            typeof(GodotLoadingUiAdapter),
            typeof(IGodotLoadingUiSurfaceHost),
            typeof(GodotLoadingUiSurfaceStatus),
            typeof(GodotLoadingUiSurfaceResult),
            typeof(GodotLoadingUiStatusSnapshot),
            typeof(GodotLoadingUiStatusBindingStatus),
            typeof(GodotLoadingUiStatusBindingResult),
            typeof(UiOpenResult),
            typeof(UiCloseResult),
            typeof(UiOpenedEvent),
            typeof(UiClosedEvent),
            typeof(UiOpenFailedEvent)
        ];
    }

    private static IEnumerable<string> PlainAdapterSourceFiles()
    {
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "GodotLoadingUiAdapter.cs");
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "IGodotLoadingUiSurfaceHost.cs");
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "GodotLoadingUiSurfaceResult.cs");
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "GodotLoadingUiStatusSnapshot.cs");
        yield return Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "GodotLoadingUiStatusBindingResult.cs");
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
                !effectiveType.Name.Contains("FairyGUI", StringComparison.Ordinal) &&
                !effectiveType.Name.Contains("UIForm", StringComparison.Ordinal),
                $"{owner.Name} exposes deferred UI middleware type {effectiveType.FullName}.");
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

    private sealed record LoadedUiResource(string ResourceKey);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public RecordingResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.loading_ui";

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

    private sealed class RecordingLoadingUiSurfaceHost : IGodotLoadingUiSurfaceHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.loading_ui.host";

        public int ActiveConnectionCount => _openInstanceIds.Count;

        public GodotLoadingUiSurfaceResult? NextOpenResult { get; set; }

        public GodotLoadingUiSurfaceResult? NextBindResult { get; set; }

        public GodotLoadingUiSurfaceResult? NextCloseResult { get; set; }

        public List<UiHandle> OpenRequests { get; } = [];

        public List<object> OpenResources { get; } = [];

        public List<GodotLoadingUiStatusSnapshot> BoundSnapshots { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public int ShutdownCount { get; private set; }

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(
            UiHandle handle,
            object loadedResource,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenRequests.Add(handle);
            OpenResources.Add(loadedResource);

            var result = NextOpenResult ?? GodotLoadingUiSurfaceResult.Opened();
            if (result.Succeeded)
            {
                _openInstanceIds.Add(handle.InstanceId);
            }

            return Task.FromResult(result);
        }

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(
            UiHandle handle,
            GodotLoadingUiStatusSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openInstanceIds.Contains(handle.InstanceId))
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
            }

            var result = NextBindResult ?? GodotLoadingUiSurfaceResult.Bound();
            if (result.Succeeded)
            {
                BoundSnapshots.Add(snapshot);
            }

            return Task.FromResult(result);
        }

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            if (!_openInstanceIds.Contains(handle.InstanceId))
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
            }

            var result = NextCloseResult ?? GodotLoadingUiSurfaceResult.Closed();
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
