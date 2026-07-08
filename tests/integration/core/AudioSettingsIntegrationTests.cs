using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class AudioSettingsIntegrationTests
{
    public static void AudioDefaultGroupSettingsLoadFromDefaultsAndSettingsService()
    {
        var root = BootRoot();
        var audio = root.GetService<IAudioService>();
        var settings = root.GetService<ISettingsService>();

        TestAssert.Equal(AudioSettingsKeys.DefaultGroups.Count, audio.GroupStates.Count);
        foreach (var group in AudioSettingsKeys.DefaultGroups)
        {
            var state = audio.GetGroupState(group);
            AssertGroupState(state, group, AudioSettingsKeys.DefaultVolume, AudioSettingsKeys.DefaultMuted);
            AssertSetting(settings, AudioSettingsKeys.VolumeKey(group), AudioSettingsKeys.DefaultVolume);
            AssertSetting(settings, AudioSettingsKeys.MutedKey(group), AudioSettingsKeys.DefaultMuted);
        }

        TestAssert.Equal(0, root.GetService<IDiagnosticsService>().Recent().Count(record => record.SystemId == "GF-AUDIO"));
    }

    public static void AudioGroupSettingsRoundTripThroughSettingsBoundary()
    {
        var store = new MemorySettingsStore();
        var firstRoot = BootRoot(new SettingsService(store));
        var firstAudio = firstRoot.GetService<IAudioService>();
        var firstSettings = firstRoot.GetService<ISettingsService>();

        var volume = firstAudio.SetVolumeAsync(AudioGroup.Sfx, 0.42f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var muted = firstAudio.SetMutedAsync(AudioGroup.Sfx, true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var save = firstSettings.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(AudioCommandStatus.Fallback, volume.Status);
        TestAssert.Equal(AudioCommandStatus.Fallback, muted.Status);
        TestAssert.True(save.Succeeded, "Audio settings should save through the configured settings boundary.");
        AssertSetting(firstSettings, AudioSettingsKeys.VolumeKey(AudioGroup.Sfx), 0.42f);
        AssertSetting(firstSettings, AudioSettingsKeys.MutedKey(AudioGroup.Sfx), true);

        var secondRoot = BootRoot(new SettingsService(store));
        var secondAudio = secondRoot.GetService<IAudioService>();

        AssertGroupState(secondAudio.GetGroupState(AudioGroup.Sfx), AudioGroup.Sfx, 0.42f, muted: true);
        AssertSetting(secondRoot.GetService<ISettingsService>(), AudioSettingsKeys.VolumeKey(AudioGroup.Sfx), 0.42f);
        AssertSetting(secondRoot.GetService<ISettingsService>(), AudioSettingsKeys.MutedKey(AudioGroup.Sfx), true);
    }

    public static void InvalidAudioSettingsRecoverToDefaultsWithDiagnostics()
    {
        var store = new MemorySettingsStore(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [AudioSettingsKeys.VolumeKey(AudioGroup.Music)] = 2f,
            [AudioSettingsKeys.MutedKey(AudioGroup.Music)] = "yes",
            [AudioSettingsKeys.VolumeKey(AudioGroup.Sfx)] = 0.25d,
            [AudioSettingsKeys.MutedKey(AudioGroup.Sfx)] = true
        });
        var root = BootRoot(new SettingsService(store));
        var audio = root.GetService<IAudioService>();
        var settings = root.GetService<ISettingsService>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        AssertGroupState(audio.GetGroupState(AudioGroup.Music), AudioGroup.Music, AudioSettingsKeys.DefaultVolume, AudioSettingsKeys.DefaultMuted);
        AssertGroupState(audio.GetGroupState(AudioGroup.Sfx), AudioGroup.Sfx, 0.25f, muted: true);
        AssertSetting(settings, AudioSettingsKeys.VolumeKey(AudioGroup.Music), AudioSettingsKeys.DefaultVolume);
        AssertSetting(settings, AudioSettingsKeys.MutedKey(AudioGroup.Music), AudioSettingsKeys.DefaultMuted);

        var volumeDiagnostic = diagnostics.Recent().Single(record => record.Code == "gf.audio.settings.volume.invalid");
        var mutedDiagnostic = diagnostics.Recent().Single(record => record.Code == "gf.audio.settings.muted.invalid");
        AssertAudioSettingsDiagnostic(volumeDiagnostic, AudioGroup.Music);
        AssertAudioSettingsDiagnostic(mutedDiagnostic, AudioGroup.Music);
        TestAssert.True(
            !diagnostics.Recent().Any(record => record.BlocksBoot && record.SystemId == "GF-AUDIO"),
            "Invalid audio settings should recover without blocking Core boot.");
    }

    public static void AudioSettingChangesPublishPlainEventsWithoutSoundManager()
    {
        var root = BootRoot();
        var audio = root.GetService<IAudioService>();
        var eventBus = root.GetService<IEventBus>();
        var owner = new object();
        AudioGroupVolumeChangedEvent? volumeEvent = null;
        AudioGroupMutedChangedEvent? mutedEvent = null;

        eventBus.Subscribe<AudioGroupVolumeChangedEvent>(owner, evt => volumeEvent = evt);
        eventBus.Subscribe<AudioGroupMutedChangedEvent>(owner, evt => mutedEvent = evt);

        var volume = audio.SetVolumeAsync(AudioGroup.Ui, 0.66f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var muted = audio.SetMutedAsync(AudioGroup.Ui, true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioCommandStatus.Fallback, volume.Status);
        TestAssert.Equal(AudioCommandStatus.Fallback, muted.Status);
        TestAssert.True(volumeEvent is not null, "Audio volume changes should publish typed events when an event bus is available.");
        TestAssert.True(mutedEvent is not null, "Audio mute changes should publish typed events when an event bus is available.");
        AssertVolumeEvent(volumeEvent!, AudioGroup.Ui, 0.66f, muted: false, AudioCommandStatus.Fallback);
        AssertMutedEvent(mutedEvent!, AudioGroup.Ui, 0.66f, muted: true, AudioCommandStatus.Fallback);

        foreach (var type in new[] { typeof(AudioGroupVolumeChangedEvent), typeof(AudioGroupMutedChangedEvent), typeof(AudioGroupState) })
        {
            AssertPlainPublicSurface(type);
        }
    }

    private static FrameworkRootRuntime BootRoot(ISettingsService? settingsService = null)
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService);
        root.BootAsync().GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        return root;
    }

    private static void AssertGroupState(AudioGroupState state, AudioGroup group, float volume, bool muted)
    {
        TestAssert.Equal(group, state.Group);
        AssertVolume(volume, state.NormalizedVolume);
        TestAssert.Equal(muted, state.Muted);
        TestAssert.Equal(AudioSettingsKeys.VolumeKey(group), state.VolumeSettingKey);
        TestAssert.Equal(AudioSettingsKeys.MutedKey(group), state.MutedSettingKey);
    }

    private static void AssertSetting(ISettingsService settings, string key, float expected)
    {
        TestAssert.True(settings.TryGet<float>(key, out var value), $"Expected setting {key} to exist as a float.");
        AssertVolume(expected, value);
    }

    private static void AssertSetting(ISettingsService settings, string key, bool expected)
    {
        TestAssert.True(settings.TryGet<bool>(key, out var value), $"Expected setting {key} to exist as a bool.");
        TestAssert.Equal(expected, value);
    }

    private static void AssertVolumeEvent(
        AudioGroupVolumeChangedEvent evt,
        AudioGroup group,
        float volume,
        bool muted,
        AudioCommandStatus status)
    {
        TestAssert.Equal(group, evt.Group);
        AssertVolume(volume, evt.NormalizedVolume);
        TestAssert.Equal(muted, evt.Muted);
        TestAssert.Equal(AudioSettingsChangeSource.Command, evt.Source);
        TestAssert.Equal(status, evt.Status);
    }

    private static void AssertMutedEvent(
        AudioGroupMutedChangedEvent evt,
        AudioGroup group,
        float volume,
        bool muted,
        AudioCommandStatus status)
    {
        TestAssert.Equal(group, evt.Group);
        AssertVolume(volume, evt.NormalizedVolume);
        TestAssert.Equal(muted, evt.Muted);
        TestAssert.Equal(AudioSettingsChangeSource.Command, evt.Source);
        TestAssert.Equal(status, evt.Status);
    }

    private static void AssertAudioSettingsDiagnostic(FrameworkDiagnosticRecord diagnostic, AudioGroup group)
    {
        TestAssert.Equal("GF-AUDIO", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Audio settings recovery diagnostics should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Audio settings diagnostics should include an actionable remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0008"), "Audio settings diagnostics should link the settings ADR.");
        TestAssert.Equal(group.ToString(), diagnostic.Context["audio_group"]);
    }

    private static void AssertVolume(float expected, float actual)
    {
        TestAssert.True(Math.Abs(expected - actual) <= 0.0001f, $"Expected volume {expected:0.###}, got {actual:0.###}.");
    }

    private static void AssertPlainPublicSurface(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var name = memberType.FullName ?? memberType.Name;
            TestAssert.True(!name.StartsWith("Godot.", StringComparison.Ordinal), $"{type.Name} should not expose Godot type {name}.");
            TestAssert.True(!name.Contains("SoundManager", StringComparison.OrdinalIgnoreCase), $"{type.Name} should not expose SoundManager type {name}.");
            TestAssert.True(!name.Contains("ProjectDefault", StringComparison.Ordinal), $"{type.Name} should not expose Project Default type {name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        }
    }

    private sealed class MemorySettingsStore : ISettingsPersistenceStore
    {
        private readonly Dictionary<string, object?> _values;

        public MemorySettingsStore(IReadOnlyDictionary<string, object?>? values = null)
        {
            _values = values?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                ?? new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SettingsStoreLoadResult(
                SettingsLoadResult.Success(TimeSpan.Zero),
                new Dictionary<string, object?>(_values, StringComparer.Ordinal)));
        }

        public Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Clear();
            foreach (var (key, value) in values)
            {
                _values[key] = value;
            }

            return Task.FromResult(SettingsSaveResult.Success(TimeSpan.Zero));
        }
    }
}
