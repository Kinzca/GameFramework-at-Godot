using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotNativeAudioAdapterTests
{
    private const string ClickAudioKey = "audio.default.ui.click";
    private const string ClickResourceKey = "audio.resource.ui.click";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-audio-godot-native-adapter.md";

    public static void GodotNativeAdapterStaysBehindCoreBoundary()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var file in Directory.EnumerateFiles(runtimeRoot, "*.cs"))
        {
            var source = File.ReadAllText(file);
            RejectContains(source, "AudioStreamPlayer", file);
            RejectContains(source, "AudioServer", file);
            RejectContains(source, "SoundManager", file);
            RejectContains(source, "using GameFrameworkAtGodot.ProjectDefault", file);
        }

        AssertPublicApiIsPlain(typeof(IAudioService));
        AssertPublicApiIsPlain(typeof(IAudioPlaybackAdapter));
        AssertPublicApiIsPlain(typeof(AudioPlaybackAdapterRequest));
        AssertPublicApiIsPlain(typeof(AudioPlaybackAdapterResult));
        AssertPublicApiIsPlain(typeof(AudioStopAdapterRequest));
        AssertPublicApiIsPlain(typeof(AudioStopAdapterResult));
    }

    public static void GodotNativeAdapterPlaysResourceBackedAudioAndReturnsStableHandle()
    {
        var instanceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var fixture = CreateInitializedFixture(instanceIdFactory: () => instanceId);

        var result = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, new AudioPlayOptions(loop: true, volumeScale: 0.75f), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, result.Status);
        TestAssert.Equal(instanceId, result.Handle!.InstanceId);
        TestAssert.Equal(ClickAudioKey, result.Handle.AudioKey);
        TestAssert.Equal(AudioGroup.Ui, result.Handle.Group);
        TestAssert.Equal(1, fixture.ResourceAdapter.LoadCount);
        TestAssert.Equal(1, fixture.Host.PlayRequests.Count);
        TestAssert.Equal(ClickResourceKey, fixture.ResourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ClickResourceKey, fixture.Host.PlayRequests[0].ResourceKey);
        TestAssert.True(fixture.Host.PlayRequests[0].Loop, "Loop option should be preserved for the Godot host.");
        AssertNear(0.75f, fixture.Host.PlayRequests[0].VolumeScale, "Per-play volume scale should be preserved for runtime updates.");
        TestAssert.True(
            ReferenceEquals(fixture.LoadedResource, fixture.Host.PlayRequests[0].LoadedResource),
            "Godot-native adapter should consume the resource object loaded through GF-RESOURCE cache.");
        TestAssert.True(
            !fixture.Host.PlayRequests[0].ResourceKey.StartsWith("res://", StringComparison.Ordinal),
            "Host request should retain the stable resource key, not a raw path.");
        AssertNear(0.75f, fixture.Host.PlayRequests[0].EffectiveVolume, "Per-play volume should be applied.");
    }

    public static void GodotNativeAdapterAppliesGroupVolumeAndMuteState()
    {
        var fixture = CreateInitializedFixture();
        var volume = fixture.AudioService
            .SetVolumeAsync(AudioGroup.Ui, 0.25f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var started = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, new AudioPlayOptions(volumeScale: 0.5f), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var muted = fixture.AudioService
            .SetMutedAsync(AudioGroup.Ui, true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var blocked = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, new AudioPlayOptions(volumeScale: 1f), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioCommandStatus.Applied, volume.Status);
        TestAssert.Equal(AudioCommandStatus.Applied, muted.Status);
        TestAssert.Equal(AudioPlaybackStatus.Playing, started.Status);
        AssertNear(0.125f, fixture.Host.PlayRequests[0].EffectiveVolume, "Group and per-play volume should be multiplied.");
        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, blocked.Status);
        TestAssert.Equal("gf.audio.godot.group_muted", blocked.ErrorCode);
        TestAssert.Equal(1, fixture.Host.PlayRequests.Count);
        AssertDiagnostic(fixture.Diagnostics, "gf.audio.godot.group_muted", "GF-AUDIO");
    }

    public static void GodotNativeAdapterUpdatesActivePlaybackWhenSettingsChange()
    {
        var instanceId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var fixture = CreateInitializedFixture(instanceIdFactory: () => instanceId);
        var started = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, new AudioPlayOptions(volumeScale: 0.5f), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var volume = fixture.AudioService
            .SetVolumeAsync(AudioGroup.Ui, 0.4f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var muted = fixture.AudioService
            .SetMutedAsync(AudioGroup.Ui, true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var unmuted = fixture.AudioService
            .SetMutedAsync(AudioGroup.Ui, false, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, started.Status);
        TestAssert.Equal(AudioCommandStatus.Applied, volume.Status);
        TestAssert.Equal(AudioCommandStatus.Applied, muted.Status);
        TestAssert.Equal(AudioCommandStatus.Applied, unmuted.Status);
        AssertNear(0.2f, fixture.Host.ActiveVolumesAfterVolume[instanceId], "Active player should receive group volume updates.");
        AssertNear(0f, fixture.Host.ActiveVolumesAfterMute[instanceId], "Muted group should silence active players without stopping them.");
        AssertNear(0.2f, fixture.Host.ActiveVolumes[instanceId], "Unmuted group should restore the latest group volume.");
        TestAssert.True(
            !fixture.Diagnostics.Recent().Any(record => record.Code == "gf.audio.adapter.unavailable"),
            "Concrete Godot adapter commands should not emit fallback adapter-unavailable diagnostics.");
    }

    public static void GodotNativeAdapterStopReleaseIsDeterministic()
    {
        var fixture = CreateInitializedFixture(
            instanceIdFactory: () => Guid.Parse("22222222-2222-2222-2222-222222222222"));
        var started = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var stopped = fixture.AudioService
            .StopAsync(started.Handle!, new AudioStopOptions(immediate: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var secondStop = fixture.AudioService
            .StopAsync(started.Handle!, new AudioStopOptions(immediate: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioStopStatus.Stopped, stopped.Status);
        TestAssert.Equal(AudioStopStatus.UnknownHandle, secondStop.Status);
        TestAssert.Equal(1, fixture.Host.StopRequests.Count);
        TestAssert.Equal(0, fixture.Host.ActivePlayerCount);
        TestAssert.Equal(0, fixture.AudioService.ActiveHandles.Count);
        AssertDiagnostic(fixture.Diagnostics, "gf.audio.handle.unknown", "GF-AUDIO");
    }

    public static void GodotNativeAdapterShutdownReleasesActiveHostPlayers()
    {
        var fixture = CreateInitializedFixture();
        var started = fixture.AudioService
            .PlayUiAsync(ClickAudioKey, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        fixture.AudioService.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, started.Status);
        TestAssert.Equal(1, fixture.Host.StopRequests.Count);
        TestAssert.Equal(1, fixture.Host.ShutdownCount);
        TestAssert.Equal(0, fixture.Host.ActivePlayerCount);
        TestAssert.Equal(0, fixture.AudioService.ActiveHandles.Count);
    }

    public static void GodotNativeAdapterReportsUnavailableAndCacheFailureWithoutFalseSuccess()
    {
        var unavailableFixture = CreateInitializedFixture(
            playResult: _ => GodotNativeAudioPlaybackHostResult.Unavailable("Godot audio tree is not available in this runtime."));
        var unavailable = unavailableFixture.AudioService
            .PlayUiAsync(ClickAudioKey, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var uncachedFixture = CreateInitializedFixture(
            resourceEntries:
            [
                new ResourceCatalogEntry(
                    ClickResourceKey,
                    ResourceCatalogCategory.Audio,
                    "res://audio/test/click.ogg",
                    AudioResourceDefinition.DefaultExpectedResourceType,
                    ResourceLoadMode.Synchronous,
                    ResourceCachePolicy.None)
            ]);
        var uncached = uncachedFixture.AudioService
            .PlayUiAsync(ClickAudioKey, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, unavailable.Status);
        TestAssert.Equal("gf.audio.godot.host_unavailable", unavailable.ErrorCode);
        TestAssert.Equal(0, unavailableFixture.AudioService.ActiveHandles.Count);
        AssertDiagnostic(unavailableFixture.Diagnostics, "gf.audio.godot.host_unavailable", "GF-AUDIO");
        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, uncached.Status);
        TestAssert.Equal("gf.audio.godot.resource_not_cached", uncached.ErrorCode);
        TestAssert.Equal(0, uncachedFixture.Host.PlayRequests.Count);
        AssertDiagnostic(uncachedFixture.Diagnostics, "gf.audio.godot.resource_not_cached", "GF-AUDIO");
    }

    public static void GodotNativeAudioEvidenceSeparatesAutomatedAndManualCoverage()
    {
        var evidence = File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), ToSystemPath(EvidenceRelativePath)));
        RequireEvidence(evidence, "Automated C# adapter tests: PASS");
        RequireEvidence(evidence, "Godot editor audible playback: NOT RUN");
        RequireEvidence(evidence, "Godot headless audible playback: NOT RUN");
        RequireEvidence(evidence, "Manual playback: NOT RUN");
        RequireEvidence(evidence, "AudioStreamPlayer");
        RequireEvidence(evidence, "AudioServer.GetBusIndex");
        RequireEvidence(evidence, "no SoundManager");
        RequireEvidence(evidence, "no AudioEffectSpectrumAnalyzer.tap_back_pos");
    }

    private static GodotAudioFixture CreateInitializedFixture(
        Func<Guid>? instanceIdFactory = null,
        Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult>? load = null,
        Func<GodotNativeAudioPlaybackHostRequest, GodotNativeAudioPlaybackHostResult>? playResult = null,
        IReadOnlyList<ResourceCatalogEntry>? resourceEntries = null)
    {
        var diagnostics = new DiagnosticsService();
        var loadedResource = new FakeGodotAudioResource("click");
        var resourceAdapter = new RecordingResourceLoadAdapter(load ?? (_ => ResourceLoadAdapterResult.Loaded(loadedResource)));
        var resourceService = new ResourceService(
            new ResourceCatalog(resourceEntries ?? [AudioEntry(ClickResourceKey)]),
            resourceAdapter);
        var host = new RecordingGodotAudioPlaybackHost(playResult);
        var adapter = new GodotNativeAudioPlaybackAdapter(resourceService, host, instanceIdFactory);
        var audioService = new ResourceBackedAudioService(
            new AudioResourceCatalog([new AudioResourceDefinition(ClickAudioKey, ClickResourceKey, AudioGroup.Ui)]),
            adapter);
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IResourceService>(
            resourceService,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IAudioService>(
            audioService,
            new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new GodotAudioFixture(audioService, resourceAdapter, host, diagnostics, loadedResource);
    }

    private static ResourceCatalogEntry AudioEntry(string resourceKey)
    {
        return new ResourceCatalogEntry(
            resourceKey,
            ResourceCatalogCategory.Audio,
            "res://audio/test/" + resourceKey.Replace('.', '_') + ".ogg",
            AudioResourceDefinition.DefaultExpectedResourceType,
            ResourceLoadMode.Synchronous,
            ResourceCachePolicy.Session);
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        string systemId)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal(systemId, diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Godot-native audio adapter diagnostics should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Diagnostics should include an actionable remediation.");
        TestAssert.True(
            !diagnostic.Context.Values.Any(value => value.StartsWith("res://", StringComparison.Ordinal)),
            "GF-AUDIO diagnostics should not echo raw resource paths.");
        return diagnostic;
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(
                !fullName.StartsWith("Godot.", StringComparison.Ordinal) &&
                !fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase),
                $"{type.Name} should not expose engine or middleware type {fullName}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void RejectContains(string source, string token, string path)
    {
        TestAssert.True(!source.Contains(token, StringComparison.Ordinal), $"{path} should not contain {token}.");
    }

    private static void RequireEvidence(string source, string token)
    {
        TestAssert.True(source.Contains(token, StringComparison.Ordinal), "Evidence should contain: " + token);
    }

    private static void AssertNear(float expected, float actual, string message)
    {
        TestAssert.True(Math.Abs(expected - actual) < 0.0001f, message + $" Expected {expected}, got {actual}.");
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private sealed record FakeGodotAudioResource(string Name);

    private sealed record GodotAudioFixture(
        ResourceBackedAudioService AudioService,
        RecordingResourceLoadAdapter ResourceAdapter,
        RecordingGodotAudioPlaybackHost Host,
        IDiagnosticsService Diagnostics,
        object LoadedResource);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public RecordingResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.audio.godot";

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

    private sealed class RecordingGodotAudioPlaybackHost : IGodotNativeAudioPlaybackHost
    {
        private readonly Func<GodotNativeAudioPlaybackHostRequest, GodotNativeAudioPlaybackHostResult>? _playResult;

        public RecordingGodotAudioPlaybackHost(
            Func<GodotNativeAudioPlaybackHostRequest, GodotNativeAudioPlaybackHostResult>? playResult = null)
        {
            _playResult = playResult;
        }

        public string HostName => "test.godot.audio.host";

        public int ActivePlayerCount { get; private set; }

        public List<GodotNativeAudioPlaybackHostRequest> PlayRequests { get; } = [];

        public List<Guid> StopRequests { get; } = [];

        public List<AudioGroupState> AppliedGroupStates { get; } = [];

        public Dictionary<Guid, float> ActiveVolumes { get; } = new();

        public Dictionary<Guid, float> ActiveVolumesAfterVolume { get; } = new();

        public Dictionary<Guid, float> ActiveVolumesAfterMute { get; } = new();

        public int ShutdownCount { get; private set; }

        private Dictionary<Guid, ActiveHostEntry> ActiveEntries { get; } = new();

        public Task<GodotNativeAudioPlaybackHostResult> PlayAsync(
            GodotNativeAudioPlaybackHostRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PlayRequests.Add(request);
            var result = _playResult?.Invoke(request) ?? GodotNativeAudioPlaybackHostResult.Started();
            if (result.Status == GodotNativeAudioPlaybackHostStatus.Started)
            {
                ActivePlayerCount++;
                ActiveEntries[request.InstanceId] = new ActiveHostEntry(request.Group, request.VolumeScale);
                ActiveVolumes[request.InstanceId] = request.EffectiveVolume;
            }

            return Task.FromResult(result);
        }

        public Task<GodotNativeAudioPlaybackHostResult> StopAsync(
            Guid instanceId,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StopRequests.Add(instanceId);
            if (ActivePlayerCount > 0)
            {
                ActivePlayerCount--;
                ActiveEntries.Remove(instanceId);
                ActiveVolumes.Remove(instanceId);
                return Task.FromResult(GodotNativeAudioPlaybackHostResult.Stopped());
            }

            return Task.FromResult(GodotNativeAudioPlaybackHostResult.AlreadyStopped());
        }

        public Task<GodotNativeAudioPlaybackHostResult> ApplyGroupStateAsync(
            AudioGroupState state,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            AppliedGroupStates.Add(state);
            foreach (var (instanceId, entry) in ActiveEntries)
            {
                if (entry.Group != state.Group)
                {
                    continue;
                }

                ActiveVolumes[instanceId] = state.Muted
                    ? 0f
                    : state.NormalizedVolume * entry.VolumeScale;
                if (state.Muted)
                {
                    ActiveVolumesAfterMute[instanceId] = ActiveVolumes[instanceId];
                }
                else
                {
                    ActiveVolumesAfterVolume[instanceId] = ActiveVolumes[instanceId];
                }
            }

            return Task.FromResult(GodotNativeAudioPlaybackHostResult.StateApplied());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShutdownCount++;
            ActivePlayerCount = 0;
            ActiveEntries.Clear();
            ActiveVolumes.Clear();
            return Task.CompletedTask;
        }

        private sealed record ActiveHostEntry(AudioGroup Group, float VolumeScale);
    }
}
