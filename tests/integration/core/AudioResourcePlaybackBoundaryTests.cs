using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class AudioResourcePlaybackBoundaryTests
{
    private const string ClickAudioKey = "audio.default.ui.click";
    private const string ClickResourceKey = "audio.resource.ui.click";

    public static void PlaybackResolvesThroughResourceKeyBeforeAdapter()
    {
        var resourceAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("click")));
        var playbackAdapter = new StubAudioPlaybackAdapter(_ =>
            AudioPlaybackAdapterResult.Playing(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")));
        var service = CreateInitializedService(
            resourceAdapter,
            playbackAdapter,
            [new AudioResourceDefinition(ClickAudioKey, ClickResourceKey, AudioGroup.Ui)],
            [AudioEntry(ClickResourceKey)]);

        var result = service.PlayUiAsync(ClickAudioKey, new AudioPlayOptions(volumeScale: 0.75f), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, result.Status);
        TestAssert.True(result.Handle is not null, "Resource-backed playback should return a framework handle.");
        TestAssert.Equal(1, resourceAdapter.LoadCount);
        TestAssert.Equal(1, playbackAdapter.PlayCount);
        TestAssert.Equal(ClickResourceKey, resourceAdapter.LastRequest!.ResourceKey);
        TestAssert.Equal(ClickResourceKey, playbackAdapter.LastPlayRequest!.ResourceKey);
        TestAssert.Equal(ClickAudioKey, playbackAdapter.LastPlayRequest.AudioKey);
        TestAssert.Equal(AudioGroup.Ui, playbackAdapter.LastPlayRequest.Group);
        TestAssert.Equal(ResourceLoadMode.Synchronous, playbackAdapter.LastPlayRequest.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.Session, playbackAdapter.LastPlayRequest.CachePolicy);
        TestAssert.True(!playbackAdapter.LastPlayRequest.ResourceKey.StartsWith("res://", StringComparison.Ordinal), "Adapter requests should receive resource keys, not raw paths.");
    }

    public static void RawResourcePathsAreRejectedBeforeResourceOrAdapterBoundary()
    {
        var resourceAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("unused")));
        var playbackAdapter = new StubAudioPlaybackAdapter(_ => AudioPlaybackAdapterResult.Playing());
        var diagnostics = new DiagnosticsService();
        var service = CreateInitializedService(
            resourceAdapter,
            playbackAdapter,
            [new AudioResourceDefinition(ClickAudioKey, ClickResourceKey, AudioGroup.Ui)],
            [AudioEntry(ClickResourceKey)],
            diagnostics);

        var result = service.PlayUiAsync("res://audio/click.ogg", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.InvalidKey, result.Status);
        TestAssert.Equal("gf.audio.key.invalid", result.ErrorCode);
        TestAssert.Equal(0, resourceAdapter.LoadCount);
        TestAssert.Equal(0, playbackAdapter.PlayCount);
        AssertDiagnostic(diagnostics, "gf.audio.key.invalid", "GF-AUDIO");
    }

    public static void ResourceBoundaryFailuresReturnExplicitStatusesWithoutAdapterPlayback()
    {
        var unknown = PlayWith(
            [new AudioResourceDefinition("audio.default.unknown_resource", "audio.resource.missing", AudioGroup.Sfx)],
            [AudioEntry(ClickResourceKey)],
            "audio.default.unknown_resource");
        var invalidCategory = PlayWith(
            [new AudioResourceDefinition("audio.default.invalid_category", "ui.default.loading", AudioGroup.Sfx)],
            [new ResourceCatalogEntry("ui.default.loading", ResourceCatalogCategory.Ui, "res://ui/default/loading.tscn", ResourceCatalogEntry.ControlExpectedType)],
            "audio.default.invalid_category");
        var typeMismatch = PlayWith(
            [new AudioResourceDefinition("audio.default.type_mismatch", "audio.resource.type_mismatch", AudioGroup.Sfx)],
            [AudioEntry("audio.resource.type_mismatch", expectedType: "Texture")],
            "audio.default.type_mismatch");
        var threaded = PlayWith(
            [new AudioResourceDefinition("audio.default.threaded", "audio.resource.threaded", AudioGroup.Sfx)],
            [AudioEntry("audio.resource.threaded", loadMode: ResourceLoadMode.Threaded)],
            "audio.default.threaded");
        var loadFailure = PlayWith(
            [new AudioResourceDefinition("audio.default.load_failure", "audio.resource.load_failure", AudioGroup.Sfx)],
            [AudioEntry("audio.resource.load_failure")],
            "audio.default.load_failure",
            _ => ResourceLoadAdapterResult.Failed("gf.resource.load.adapter_failed", "Audio fixture failed to load."));
        var groupMismatch = PlayWith(
            [new AudioResourceDefinition("audio.default.music_theme", "audio.resource.music_theme", AudioGroup.Music)],
            [AudioEntry("audio.resource.music_theme")],
            "audio.default.music_theme");

        TestAssert.Equal(AudioPlaybackStatus.UnknownKey, unknown.Result.Status);
        TestAssert.Equal(AudioPlaybackStatus.ResourceInvalid, invalidCategory.Result.Status);
        TestAssert.Equal(AudioPlaybackStatus.ResourceTypeMismatch, typeMismatch.Result.Status);
        TestAssert.Equal(AudioPlaybackStatus.ResourceLoadModeDisallowed, threaded.Result.Status);
        TestAssert.Equal(AudioPlaybackStatus.ResourceLoadFailed, loadFailure.Result.Status);
        TestAssert.Equal(AudioPlaybackStatus.GroupMismatch, groupMismatch.Result.Status);
        TestAssert.Equal(0, unknown.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, invalidCategory.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, typeMismatch.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, threaded.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, loadFailure.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, groupMismatch.PlaybackAdapter.PlayCount);
        TestAssert.Equal(0, groupMismatch.ResourceAdapter.LoadCount);
        AssertDiagnostic(unknown.Diagnostics, "gf.audio.resource.unknown", "GF-AUDIO");
        AssertDiagnostic(invalidCategory.Diagnostics, "gf.audio.resource.category_invalid", "GF-AUDIO");
        AssertDiagnostic(typeMismatch.Diagnostics, "gf.audio.resource.type_mismatch", "GF-AUDIO");
        AssertDiagnostic(threaded.Diagnostics, "gf.audio.resource.load_mode_disallowed", "GF-AUDIO");
        AssertDiagnostic(loadFailure.Diagnostics, "gf.audio.resource.load_failed", "GF-AUDIO");
        AssertDiagnostic(groupMismatch.Diagnostics, "gf.audio.group.mismatch", "GF-AUDIO");
    }

    public static void AdapterFailuresStayExplicitAndDoNotCorruptActiveHandles()
    {
        var diagnostics = new DiagnosticsService();
        var resourceAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("loaded")));
        var playbackAdapter = new StubAudioPlaybackAdapter(request =>
            request.AudioKey.EndsWith(".ok", StringComparison.Ordinal)
                ? AudioPlaybackAdapterResult.Playing(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"))
                : AudioPlaybackAdapterResult.Failed("gf.audio.adapter.failed", "Fake adapter failed playback."));
        var service = CreateInitializedService(
            resourceAdapter,
            playbackAdapter,
            [
                new AudioResourceDefinition("audio.default.ok", "audio.resource.ok", AudioGroup.Music),
                new AudioResourceDefinition("audio.default.fail", "audio.resource.fail", AudioGroup.Music)
            ],
            [
                AudioEntry("audio.resource.ok"),
                AudioEntry("audio.resource.fail")
            ],
            diagnostics);

        var ok = service.PlayMusicAsync("audio.default.ok", null, CancellationToken.None).GetAwaiter().GetResult();
        var failed = service.PlayMusicAsync("audio.default.fail", null, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, ok.Status);
        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, failed.Status);
        TestAssert.Equal("gf.audio.adapter.failed", failed.ErrorCode);
        TestAssert.Equal(1, service.ActiveHandles.Count);
        TestAssert.Equal(2, playbackAdapter.PlayCount);
        AssertDiagnostic(diagnostics, "gf.audio.adapter.failed", "GF-AUDIO");
    }

    public static void DuplicateAdapterInstanceIdIsRejectedWithoutReplacingActiveHandle()
    {
        var duplicateId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var diagnostics = new DiagnosticsService();
        var resourceAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("loaded")));
        var playbackAdapter = new StubAudioPlaybackAdapter(_ => AudioPlaybackAdapterResult.Playing(duplicateId));
        var service = CreateInitializedService(
            resourceAdapter,
            playbackAdapter,
            [
                new AudioResourceDefinition("audio.default.first", "audio.resource.first", AudioGroup.Sfx),
                new AudioResourceDefinition("audio.default.second", "audio.resource.second", AudioGroup.Sfx)
            ],
            [
                AudioEntry("audio.resource.first"),
                AudioEntry("audio.resource.second")
            ],
            diagnostics);

        var first = service.PlaySfxAsync("audio.default.first", null, CancellationToken.None).GetAwaiter().GetResult();
        var second = service.PlaySfxAsync("audio.default.second", null, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(AudioPlaybackStatus.Playing, first.Status);
        TestAssert.Equal(AudioPlaybackStatus.AdapterFailed, second.Status);
        TestAssert.Equal("gf.audio.adapter.duplicate_instance_id", second.ErrorCode);
        TestAssert.Equal(2, playbackAdapter.PlayCount);
        TestAssert.Equal(1, service.ActiveHandles.Count);
        TestAssert.Equal("audio.default.first", service.ActiveHandles.Single().AudioKey);
        AssertDiagnostic(diagnostics, "gf.audio.adapter.duplicate_instance_id", "GF-AUDIO");
    }

    public static void HandlesAndAdapterPayloadsRemainPlainAndUnknownStopIsExplicit()
    {
        var resourceAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("plain")));
        var playbackAdapter = new StubAudioPlaybackAdapter(_ =>
            AudioPlaybackAdapterResult.Playing(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc")));
        var diagnostics = new DiagnosticsService();
        var service = CreateInitializedService(
            resourceAdapter,
            playbackAdapter,
            [new AudioResourceDefinition(ClickAudioKey, ClickResourceKey, AudioGroup.Ui)],
            [AudioEntry(ClickResourceKey)],
            diagnostics);

        var started = service.PlayUiAsync(ClickAudioKey, null, CancellationToken.None).GetAwaiter().GetResult();
        var unknown = service.StopAsync(
                new AudioHandle(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), ClickAudioKey, AudioGroup.Ui),
                null,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var stopped = service.StopAsync(started.Handle!, new AudioStopOptions(immediate: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(started.Handle is not null, "Started playback should expose only a framework handle.");
        TestAssert.Equal(ClickAudioKey, started.Handle!.AudioKey);
        TestAssert.Equal(AudioGroup.Ui, started.Handle.Group);
        TestAssert.Equal(AudioStopStatus.UnknownHandle, unknown.Status);
        TestAssert.Equal(AudioStopStatus.Stopped, stopped.Status);
        TestAssert.Equal(1, playbackAdapter.StopCount);
        TestAssert.Equal(0, service.ActiveHandles.Count);
        AssertPublicApiIsPlain(typeof(AudioPlaybackAdapterRequest));
        AssertPublicApiIsPlain(typeof(AudioPlaybackAdapterResult));
        AssertPublicApiIsPlain(typeof(AudioStopAdapterRequest));
        AssertPublicApiIsPlain(typeof(AudioStopAdapterResult));
        AssertDiagnostic(diagnostics, "gf.audio.handle.unknown", "GF-AUDIO");
    }

    private static PlaybackFailureFixture PlayWith(
        IReadOnlyList<AudioResourceDefinition> audioDefinitions,
        IReadOnlyList<ResourceCatalogEntry> resourceEntries,
        string audioKey,
        Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult>? load = null)
    {
        var diagnostics = new DiagnosticsService();
        var resourceAdapter = new StubResourceLoadAdapter(load ?? (_ => ResourceLoadAdapterResult.Loaded(new FakeAudioClip("loaded"))));
        var playbackAdapter = new StubAudioPlaybackAdapter(_ => AudioPlaybackAdapterResult.Playing());
        var service = CreateInitializedService(resourceAdapter, playbackAdapter, audioDefinitions, resourceEntries, diagnostics);

        var result = service.PlaySfxAsync(audioKey, null, CancellationToken.None).GetAwaiter().GetResult();

        return new PlaybackFailureFixture(result, resourceAdapter, playbackAdapter, diagnostics);
    }

    private static ResourceBackedAudioService CreateInitializedService(
        StubResourceLoadAdapter resourceAdapter,
        StubAudioPlaybackAdapter playbackAdapter,
        IReadOnlyList<AudioResourceDefinition> audioDefinitions,
        IReadOnlyList<ResourceCatalogEntry> resourceEntries,
        DiagnosticsService? diagnostics = null)
    {
        diagnostics ??= new DiagnosticsService();
        var resourceService = new ResourceService(new ResourceCatalog(resourceEntries), resourceAdapter);
        var audioService = new ResourceBackedAudioService(new AudioResourceCatalog(audioDefinitions), playbackAdapter);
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
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return audioService;
    }

    private static ResourceCatalogEntry AudioEntry(
        string resourceKey,
        string expectedType = AudioResourceDefinition.DefaultExpectedResourceType,
        ResourceLoadMode loadMode = ResourceLoadMode.Synchronous)
    {
        return new ResourceCatalogEntry(
            resourceKey,
            ResourceCatalogCategory.Audio,
            "res://audio/test/" + resourceKey.Replace('.', '_') + ".ogg",
            expectedType,
            loadMode,
            ResourceCachePolicy.Session);
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        string systemId)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal(systemId, diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Audio resource playback boundary failures should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Diagnostics should include an actionable remediation.");
        TestAssert.True(!diagnostic.Context.Values.Any(value => value.StartsWith("res://", StringComparison.Ordinal)), "GF-AUDIO diagnostics should not echo raw resource paths.");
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

    private sealed record FakeAudioClip(string Name);

    private sealed record PlaybackFailureFixture(
        AudioPlaybackResult Result,
        StubResourceLoadAdapter ResourceAdapter,
        StubAudioPlaybackAdapter PlaybackAdapter,
        IDiagnosticsService Diagnostics);

    private sealed class StubResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public StubResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.audio";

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

    private sealed class StubAudioPlaybackAdapter : IAudioPlaybackAdapter
    {
        private readonly Func<AudioPlaybackAdapterRequest, AudioPlaybackAdapterResult> _play;

        public StubAudioPlaybackAdapter(Func<AudioPlaybackAdapterRequest, AudioPlaybackAdapterResult> play)
        {
            _play = play;
        }

        public string AdapterName => "test.audio.playback";

        public int PlayCount { get; private set; }

        public int StopCount { get; private set; }

        public AudioPlaybackAdapterRequest? LastPlayRequest { get; private set; }

        public Task<AudioPlaybackAdapterResult> PlayAsync(
            AudioPlaybackAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PlayCount++;
            LastPlayRequest = request;
            return Task.FromResult(_play(request));
        }

        public Task<AudioStopAdapterResult> StopAsync(
            AudioStopAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            StopCount++;
            return Task.FromResult(AudioStopAdapterResult.Stopped());
        }
    }
}
