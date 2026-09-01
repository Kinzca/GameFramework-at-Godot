using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class ProjectDefaultUiAudioInputWiringTests
{
    public static void DefaultInputEventsDriveExistingHomeGuideRoute()
    {
        DefaultFlowInputNavigationTests.RuntimeInputEventsDriveAlreadyOpenHomeGuideRoute();
    }

    public static void DefaultFlowUsesStory002LoadingAndOneHomeUiForm()
    {
        var descriptors = FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors();
        TestAssert.Equal(1, descriptors.Count(item => item.UiKey == DefaultStartupSettingsKeys.DefaultLoadingUiKey));
        TestAssert.Equal(1, descriptors.Count(item => item.UiKey == FrameworkHomeBinding.UiKey));

        var source = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "DefaultFlowStartupExtension.cs"));
        TestAssert.True(source.Contains("loadingAlreadyCompleted: true", StringComparison.Ordinal), "EnterMain must reuse Story 002 Loading completion.");
        TestAssert.True(source.Contains("DefaultFlowUiFormRouteStatus.Completed", StringComparison.Ordinal), "Audio consumption must wait for the Home route to complete.");
    }

    public static void InputSamplingIsOncePerFrameAndKeepsOneSnapshotVersion()
    {
        var host = new RecordingInputHost();
        var map = GodotNativeInputActionMap.CreateDefault();
        foreach (var actionName in map.GodotActionNamesByActionKey.Values)
        {
            host.States[actionName] = new GodotNativeInputHostActionState(false, false, false, 0f);
        }

        var adapter = new GodotNativeInputAdapter(map, host);
        adapter.InitializeAsync(new FrameworkContext(new ServiceRegistry(), new DiagnosticsService()), CancellationToken.None)
            .GetAwaiter().GetResult();
        var readsAfterInitialize = host.ReadCount;

        var first = adapter.UpdateFrame(1);
        var firstState = adapter.GetActionState(InputDefaultActionKeys.Confirm);
        var repeated = adapter.UpdateFrame(1);
        var repeatedState = adapter.GetActionState(InputDefaultActionKeys.Confirm);
        var readsAfterRepeat = host.ReadCount;
        var next = adapter.UpdateFrame(2);
        var stale = adapter.UpdateFrame(1);
        host.ThrowOnReadActionName = map.GodotActionNamesByActionKey[InputDefaultActionKeys.Confirm];
        var failed = adapter.UpdateFrame(3);
        var readsBeforeSnapshotCopy = host.ReadCount;
        _ = adapter.SampleSnapshot();

        TestAssert.Equal(InputFrameUpdateStatus.Updated, first.Status);
        TestAssert.Equal(InputFrameUpdateStatus.Reused, repeated.Status);
        TestAssert.Equal(first.SnapshotVersion, repeated.SnapshotVersion);
        TestAssert.True(ReferenceEquals(firstState, repeatedState), "Same-frame consumers must observe the same immutable action state instance.");
        TestAssert.Equal(readsAfterInitialize + map.ActionKeys.Count, readsAfterRepeat);
        TestAssert.Equal(first.SnapshotVersion + 1, next.SnapshotVersion);
        TestAssert.Equal(InputFrameUpdateStatus.Rejected, stale.Status);
        TestAssert.Equal(next.SnapshotVersion, stale.SnapshotVersion);
        TestAssert.Equal("gf.input.frame.stale", stale.ErrorCode);
        TestAssert.Equal(InputFrameUpdateStatus.Rejected, failed.Status);
        TestAssert.Equal(next.SnapshotVersion, failed.SnapshotVersion);
        TestAssert.Equal(readsBeforeSnapshotCopy, host.ReadCount);

        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var coreSource = string.Join("\n", Directory.EnumerateFiles(
                Path.Combine(repositoryRoot, "src", "GameFramework.Runtime.Core", "Runtime"),
                "*.cs")
            .Select(File.ReadAllText));
        var godotRuntimeSource = string.Join("\n", Directory.EnumerateFiles(
                Path.Combine(repositoryRoot, "src", "GameFramework.Runtime.Godot", "Runtime"),
                "*.cs")
            .Select(File.ReadAllText));
        TestAssert.Equal(1, godotRuntimeSource.Split("_runtime.UpdateInputFrame(", StringSplitOptions.None).Length - 1);
        TestAssert.True(!coreSource.Contains("GodotNativeInputAdapter", StringComparison.Ordinal), "Core must cache only IInputFrameUpdater, never the concrete Godot adapter.");
    }

    public static void DefaultAudioUsesBundledStableResourceAndUiSettings()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var assetPath = Path.Combine(repositoryRoot, "packages", "project_default", "payload", "assets", "audio", "default_ui_ready.tres");
        TestAssert.True(File.Exists(assetPath), "Project Default verification audio resource must exist.");
        TestAssert.True(File.ReadAllText(assetPath).Contains("AudioStreamWAV", StringComparison.Ordinal), "Verification resource must be a Godot AudioStreamWAV.");

        var definition = ProjectDefaultAudioCatalog.CreateAudioCatalog().Definitions.Single();
        var resourceEntry = ProjectDefaultAudioCatalog.CreateResourceEntry();
        TestAssert.Equal(ProjectDefaultAudioCatalog.UiReadyAudioKey, definition.AudioKey);
        TestAssert.Equal(ProjectDefaultAudioCatalog.UiReadyResourceKey, definition.ResourceKey);
        TestAssert.Equal(AudioGroup.Ui, definition.Group);
        TestAssert.Equal(ProjectDefaultAudioCatalog.UiReadyResourcePath, resourceEntry.Path);

        var settings = new SettingsService();
        settings.Set(AudioSettingsKeys.VolumeKey(AudioGroup.Ui), 0.35f);
        settings.Set(AudioSettingsKeys.MutedKey(AudioGroup.Ui), false);
        var playbackHost = new RecordingGodotAudioHost();
        var resourceAdapter = new LoadedResourceAdapter();
        var instanceIds = new Queue<Guid>(
        [
            Guid.Parse("44444444-4444-4444-4444-444444444441"),
            Guid.Parse("44444444-4444-4444-4444-444444444442")
        ]);
        var resource = new ResourceService(
            new ResourceCatalog([resourceEntry]),
            resourceAdapter);
        var audio = new ResourceBackedAudioService(
            ProjectDefaultAudioCatalog.CreateAudioCatalog(),
            new GodotNativeAudioPlaybackAdapter(
                resource,
                playbackHost,
                instanceIds.Dequeue));
        var registry = new ServiceRegistry();
        var diagnostics = new DiagnosticsService();
        var context = new FrameworkContext(registry, diagnostics);
        registry.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, true));
        registry.Register<ISettingsService>(settings, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, true));
        registry.Register<IResourceService>(resource, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, true));
        registry.Register<IAudioService>(audio, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, false, true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var result = audio.PlayUiAsync(ProjectDefaultAudioCatalog.UiReadyAudioKey, null, CancellationToken.None)
            .GetAwaiter().GetResult();

        TestAssert.True(result.Succeeded, "Bundled UI-ready audio must traverse GF-RESOURCE and the selected playback adapter.");
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal(ProjectDefaultAudioCatalog.UiReadyResourceKey, resourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ProjectDefaultAudioCatalog.UiReadyResourceKey, playbackHost.PlayRequests.Single().ResourceKey);
        TestAssert.Equal(0.35f, playbackHost.PlayRequests.Single().EffectiveVolume);
        TestAssert.Equal(0.35f, audio.GetGroupState(AudioGroup.Ui).NormalizedVolume);
        TestAssert.True(!audio.GetGroupState(AudioGroup.Ui).Muted, "UI audio mute must come from settings.");

        audio.SetVolumeAsync(AudioGroup.Ui, 0f, CancellationToken.None).GetAwaiter().GetResult();
        var zeroVolume = audio.PlayUiAsync(ProjectDefaultAudioCatalog.UiReadyAudioKey, null, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(zeroVolume.Succeeded, "Zero volume is a valid applied UI group value.");
        TestAssert.Equal(0f, playbackHost.PlayRequests[^1].EffectiveVolume);
        audio.SetVolumeAsync(AudioGroup.Ui, 1f, CancellationToken.None).GetAwaiter().GetResult();
        audio.SetMutedAsync(AudioGroup.Ui, true, CancellationToken.None).GetAwaiter().GetResult();
        var muted = audio.PlayUiAsync(ProjectDefaultAudioCatalog.UiReadyAudioKey, null, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, muted.Status);
        TestAssert.Equal("gf.audio.godot.group_muted", muted.ErrorCode);
        var unknown = audio.PlayUiAsync("audio.default.ui.unknown", null, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(!unknown.Succeeded, "Unknown audio keys must remain structured failures.");
        TestAssert.Equal(1, resourceAdapter.LoadCount);
    }

    public static void CapabilityFailuresNormalizeWithoutCrossCapabilityPollution()
    {
        foreach (var failedCapability in Enum.GetValues<FailureCapability>())
        {
            var harness = CreateIsolationHarness(failedCapability);
            harness.Runtime.BootAsync().GetAwaiter().GetResult();

            var input = harness.Runtime.UpdateInputFrame(1)!;
            var ui = harness.Runtime.GetService<IUiService>()
                .OpenAsync(
                    DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                    new UiOpenOptions(UiLayer.Loading),
                    CancellationToken.None)
                .GetAwaiter().GetResult();
            var audio = harness.Runtime.GetService<IAudioService>()
                .PlayUiAsync(ProjectDefaultAudioCatalog.UiReadyAudioKey, null, CancellationToken.None)
                .GetAwaiter().GetResult();

            var normalized = new[]
            {
                ProjectDefaultCapabilityOperationResult.FromUiOpen(ui),
                ProjectDefaultCapabilityOperationResult.FromAudioPlayback(audio),
                ProjectDefaultCapabilityOperationResult.FromInputFrame(input)
            };
            TestAssert.Equal(FrameworkBootState.Booted, harness.Runtime.BootState);
            TestAssert.Equal(1, normalized.Count(result => !result.Succeeded));
            TestAssert.Equal(failedCapability.ToString(), normalized.Single(result => !result.Succeeded).Capability);
            TestAssert.True(normalized.Where(result => result.Succeeded).All(result => string.IsNullOrWhiteSpace(result.ErrorCode)), "Unaffected capabilities must stay successful and clean.");
            TestAssert.True(normalized.Where(result => !result.Succeeded).All(result => !string.IsNullOrWhiteSpace(result.ErrorCode)), "The isolated failure must retain a stable error code.");
            harness.Runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    private static IsolationHarness CreateIsolationHarness(FailureCapability failedCapability)
    {
        var resource = new ResourceService(
            ProjectDefaultAudioCatalog.AddTo(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog()),
            new LoadedResourceAdapter());
        var uiHost = new RecordingLoadingUiHost(failOpen: failedCapability == FailureCapability.UI);
        var ui = new GodotLoadingUiAdapter(uiHost);
        var audio = new ResourceBackedAudioService(
            ProjectDefaultAudioCatalog.CreateAudioCatalog(),
            new RecordingAudioPlaybackAdapter(failPlay: failedCapability == FailureCapability.Audio));
        var inputHost = new RecordingInputHost();
        var inputMap = GodotNativeInputActionMap.CreateDefault();
        foreach (var actionName in inputMap.GodotActionNamesByActionKey.Values)
        {
            inputHost.States[actionName] = new GodotNativeInputHostActionState(false, false, false, 0f);
        }

        if (failedCapability == FailureCapability.Input)
        {
            inputHost.ThrowOnReadActionName = inputMap.GodotActionNamesByActionKey[InputDefaultActionKeys.Confirm];
        }

        var input = new GodotNativeInputAdapter(inputMap, inputHost);
        var runtime = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new DiagnosticsService()),
            resourceService: resource,
            uiService: ui,
            audioService: audio,
            inputService: input);
        return new IsolationHarness(runtime);
    }

    private sealed class RecordingInputHost : IGodotNativeInputHost
    {
        public string HostName => "test.story004.input";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public Dictionary<string, GodotNativeInputHostActionState> States { get; } = new(StringComparer.Ordinal);

        public int ReadCount { get; private set; }

        public string? ThrowOnReadActionName { get; set; }

        public bool HasAction(string godotActionName) => States.ContainsKey(godotActionName);

        public GodotNativeInputHostActionState ReadAction(string godotActionName)
        {
            ReadCount++;
            if (string.Equals(godotActionName, ThrowOnReadActionName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Story 004 forced input host failure.");
            }

            return States[godotActionName];
        }
    }

    private sealed class LoadedResourceAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.story004.resource";

        public int LoadCount { get; private set; }

        public ResourceLoadAdapterRequest? LastRequest { get; private set; }

        public Task<ResourceLoadAdapterResult> LoadAsync(ResourceLoadAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            LastRequest = request;
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new object()));
        }
    }

    private sealed class RecordingGodotAudioHost : IGodotNativeAudioPlaybackHost
    {
        public string HostName => "test.story004.godot_audio";

        public int ActivePlayerCount => PlayRequests.Count;

        public List<GodotNativeAudioPlaybackHostRequest> PlayRequests { get; } = [];

        public Task<GodotNativeAudioPlaybackHostResult> PlayAsync(
            GodotNativeAudioPlaybackHostRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PlayRequests.Add(request);
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.Started());
        }

        public Task<GodotNativeAudioPlaybackHostResult> StopAsync(Guid instanceId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.Stopped());
        }

        public Task<GodotNativeAudioPlaybackHostResult> ApplyGroupStateAsync(
            AudioGroupState state,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.StateApplied());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingAudioPlaybackAdapter : IAudioPlaybackAdapter
    {
        private readonly bool _failPlay;

        public RecordingAudioPlaybackAdapter(bool failPlay = false)
        {
            _failPlay = failPlay;
        }

        public string AdapterName => "test.story004.audio";

        public AudioPlaybackAdapterRequest? LastRequest { get; private set; }

        public Task<AudioPlaybackAdapterResult> PlayAsync(AudioPlaybackAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastRequest = request;
            return Task.FromResult(_failPlay
                ? AudioPlaybackAdapterResult.Failed("gf.audio.test_failed", "Story 004 forced audio failure.")
                : AudioPlaybackAdapterResult.Playing(Guid.Parse("44444444-4444-4444-4444-444444444444")));
        }

        public Task<AudioStopAdapterResult> StopAsync(AudioStopAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(AudioStopAdapterResult.Stopped());
        }
    }

    private sealed class RecordingLoadingUiHost : IGodotLoadingUiSurfaceHost
    {
        private readonly bool _failOpen;

        public RecordingLoadingUiHost(bool failOpen)
        {
            _failOpen = failOpen;
        }

        public string HostName => "test.story004.loading";

        public int ActiveConnectionCount { get; private set; }

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(UiHandle handle, object loadedResource, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = handle;
            _ = loadedResource;
            if (_failOpen)
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.Failed("gf.ui.test_failed", "Story 004 forced UI failure."));
            }

            ActiveConnectionCount++;
            return Task.FromResult(GodotLoadingUiSurfaceResult.Opened());
        }

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(UiHandle handle, GodotLoadingUiStatusSnapshot snapshot, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GodotLoadingUiSurfaceResult.Bound());
        }

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ActiveConnectionCount = Math.Max(0, ActiveConnectionCount - 1);
            return Task.FromResult(GodotLoadingUiSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ActiveConnectionCount = 0;
            return Task.CompletedTask;
        }
    }

    private enum FailureCapability
    {
        UI,
        Audio,
        Input
    }

    private sealed record IsolationHarness(FrameworkRootRuntime Runtime);
}
