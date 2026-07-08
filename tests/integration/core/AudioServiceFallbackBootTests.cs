using GameFrameworkAtGodot.Core;

internal static class AudioServiceFallbackBootTests
{
    public static void RootRegistersFallbackAudioServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var audioService = root.GetService<IAudioService>();
        var descriptor = Descriptor(root, typeof(IAudioService));
        var playback = audioService.PlayMusicAsync("audio.default.music", new AudioPlayOptions(loop: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.audio.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(audioService is FallbackAudioService, "Root should expose a Core fallback audio service when Project Default is absent.");
        TestAssert.Equal(typeof(FallbackAudioService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback audio service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Replaceable audio slots stay non-required so Project Default can replace them through current registry rules.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback audio service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback audio service should initialize after diagnostics.");
        TestAssert.Equal(AudioPlaybackStatus.Fallback, playback.Status);
        TestAssert.True(!playback.Succeeded, "Fallback audio playback should be diagnostic no-op when no concrete adapter is registered.");
        TestAssert.Equal("GF-AUDIO", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete audio adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IAudioService)).State);
    }

    public static void ProjectDefaultAudioAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingAudioService("GF-DEFAULT-AUDIO");
        var root = new FrameworkRootRuntime([new AudioAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IAudioService>();
        var descriptor = Descriptor(root, typeof(IAudioService));
        var playback = resolved.PlaySfxAsync("audio.default.click", new AudioPlayOptions(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default audio adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingAudioService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackAudioService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default audio adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(AudioPlaybackStatus.Playing, playback.Status);
        TestAssert.True(playback.Succeeded, "Tracking adapter should prove the replacement can service audio playback calls.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void AudioAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<IAudioService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IAudioService>(new TrackingAudioService("GF-LATE-AUDIO"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<IAudioService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackAudioService), Descriptor(root, typeof(IAudioService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IAudioService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteAudioAdapterIsMissing()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var invalid = root.GetService<IAudioService>()
            .PlaySfxAsync("Audio.Bad", new AudioPlayOptions(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(AudioPlaybackStatus.InvalidKey, invalid.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-AUDIO"),
            "Fallback audio diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(IAudioService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave IAudioService ready even without a concrete adapter.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class AudioAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IAudioService _service;

        public AudioAdapterStartupExtension(IAudioService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.audio.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            _ = procedureService;
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["audio.default.click"],
                "Project Default audio adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingAudioService : IAudioService
    {
        private readonly List<AudioHandle> _activeHandles = [];

        public TrackingAudioService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public IReadOnlyList<AudioHandle> ActiveHandles => _activeHandles.ToArray();

        public IReadOnlyList<AudioGroupState> GroupStates => AudioSettingsKeys.DefaultGroups
            .Select(GetGroupState)
            .ToArray();

        public AudioGroupState GetGroupState(AudioGroup group)
        {
            return new AudioGroupState(
                group,
                AudioSettingsKeys.DefaultVolume,
                AudioSettingsKeys.DefaultMuted,
                AudioSettingsKeys.VolumeKey(group),
                AudioSettingsKeys.MutedKey(group));
        }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _activeHandles.Clear();
            return Task.CompletedTask;
        }

        public Task<AudioPlaybackResult> PlayMusicAsync(
            string audioKey,
            AudioPlayOptions? options,
            CancellationToken cancellationToken)
        {
            return PlayAsync(audioKey, AudioGroup.Music, options, cancellationToken);
        }

        public Task<AudioPlaybackResult> PlaySfxAsync(
            string audioKey,
            AudioPlayOptions? options,
            CancellationToken cancellationToken)
        {
            return PlayAsync(audioKey, AudioGroup.Sfx, options, cancellationToken);
        }

        public Task<AudioPlaybackResult> PlayUiAsync(
            string audioKey,
            AudioPlayOptions? options,
            CancellationToken cancellationToken)
        {
            return PlayAsync(audioKey, AudioGroup.Ui, options, cancellationToken);
        }

        public Task<AudioStopResult> StopAsync(
            AudioHandle handle,
            AudioStopOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(handle);
            _ = options;
            _activeHandles.RemoveAll(candidate => candidate.InstanceId == handle.InstanceId);
            return Task.FromResult(AudioStopResult.Stopped(handle, TimeSpan.Zero));
        }

        public Task<AudioCommandResult> PauseAsync(AudioHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(handle);
            return Task.FromResult(AudioCommandResult.Applied(AudioCommand.Pause, handle, handle.Group, volume: null, muted: null, TimeSpan.Zero));
        }

        public Task<AudioCommandResult> ResumeAsync(AudioHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(handle);
            return Task.FromResult(AudioCommandResult.Applied(AudioCommand.Resume, handle, handle.Group, volume: null, muted: null, TimeSpan.Zero));
        }

        public Task<AudioCommandResult> SetVolumeAsync(
            AudioGroup group,
            float normalizedVolume,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(AudioCommandResult.Applied(AudioCommand.SetVolume, handle: null, group, normalizedVolume, muted: null, TimeSpan.Zero));
        }

        public Task<AudioCommandResult> SetMutedAsync(
            AudioGroup group,
            bool muted,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(AudioCommandResult.Applied(AudioCommand.SetMuted, handle: null, group, volume: null, muted, TimeSpan.Zero));
        }

        private Task<AudioPlaybackResult> PlayAsync(
            string audioKey,
            AudioGroup group,
            AudioPlayOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            var handle = new AudioHandle(Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), audioKey, group);
            _activeHandles.Add(handle);
            return Task.FromResult(AudioPlaybackResult.Playing(handle, TimeSpan.Zero));
        }
    }
}
