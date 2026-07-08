namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback audio service that preserves boot when no concrete adapter is installed.
/// </summary>
public sealed class FallbackAudioService : IAudioService
{
    private static readonly IReadOnlyList<AudioHandle> EmptyHandles = Array.Empty<AudioHandle>();
    private readonly object _sync = new();
    private readonly Dictionary<AudioGroup, AudioGroupState> _groupStates = CreateDefaultGroupStates();
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private ISettingsService? _settingsService;
    private IEventBus? _eventBus;

    /// <inheritdoc />
    public string ServiceName => "GF-AUDIO";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(ISettingsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<AudioHandle> ActiveHandles => EmptyHandles;

    /// <inheritdoc />
    public IReadOnlyList<AudioGroupState> GroupStates
    {
        get
        {
            lock (_sync)
            {
                return AudioSettingsKeys.DefaultGroups
                    .Select(group => _groupStates[group])
                    .ToArray();
            }
        }
    }

    /// <inheritdoc />
    public AudioGroupState GetGroupState(AudioGroup group)
    {
        EnsureGroup(group);
        lock (_sync)
        {
            return _groupStates[group];
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _settingsService = context.Services.TryGet<ISettingsService>(out var settings) ? settings : null;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus) ? eventBus : null;
        LoadGroupStatesFromSettings();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlayMusicAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayFallbackAsync(audioKey, AudioGroup.Music, options, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlaySfxAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayFallbackAsync(audioKey, AudioGroup.Sfx, options, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlayUiAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayFallbackAsync(audioKey, AudioGroup.Ui, options, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioStopResult> StopAsync(
        AudioHandle handle,
        AudioStopOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);
        _ = options;

        var result = AudioStopResult.UnknownHandle(handle, TimeSpan.Zero);
        EmitHandleDiagnostic(result.ErrorCode!, "Audio stop fallback no-op", result.Message, handle.AudioKey, handle.InstanceId);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> PauseAsync(AudioHandle handle, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);

        var result = AudioCommandResult.Unsupported(AudioCommand.Pause, handle, handle.Group, TimeSpan.Zero);
        EmitCommandDiagnostic(result.ErrorCode!, "Audio command unsupported", result.Message, handle.AudioKey, handle.InstanceId, AudioCommand.Pause);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> ResumeAsync(AudioHandle handle, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);

        var result = AudioCommandResult.Unsupported(AudioCommand.Resume, handle, handle.Group, TimeSpan.Zero);
        EmitCommandDiagnostic(result.ErrorCode!, "Audio command unsupported", result.Message, handle.AudioKey, handle.InstanceId, AudioCommand.Resume);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> SetVolumeAsync(
        AudioGroup group,
        float normalizedVolume,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(group))
        {
            var invalidGroup = AudioCommandResult.InvalidGroup(AudioCommand.SetVolume, TimeSpan.Zero);
            EmitGroupDiagnostic(invalidGroup.ErrorCode!, "Audio group rejected", invalidGroup.Message, group, AudioCommand.SetVolume);
            return Task.FromResult(invalidGroup);
        }

        if (float.IsNaN(normalizedVolume) || normalizedVolume < 0f || normalizedVolume > 1f)
        {
            var invalidValue = AudioCommandResult.InvalidValue(AudioCommand.SetVolume, group, normalizedVolume, TimeSpan.Zero);
            EmitGroupDiagnostic(invalidValue.ErrorCode!, "Audio volume rejected", invalidValue.Message, group, AudioCommand.SetVolume);
            return Task.FromResult(invalidValue);
        }

        var state = ApplyVolume(group, normalizedVolume);
        var result = AudioCommandResult.Fallback(AudioCommand.SetVolume, group, normalizedVolume, muted: null, TimeSpan.Zero);
        PublishVolumeChanged(state, result.Status, AudioSettingsChangeSource.Command);
        EmitAdapterUnavailable(group, AudioCommand.SetVolume, result.Message);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> SetMutedAsync(
        AudioGroup group,
        bool muted,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(group))
        {
            var invalidGroup = AudioCommandResult.InvalidGroup(AudioCommand.SetMuted, TimeSpan.Zero);
            EmitGroupDiagnostic(invalidGroup.ErrorCode!, "Audio group rejected", invalidGroup.Message, group, AudioCommand.SetMuted);
            return Task.FromResult(invalidGroup);
        }

        var state = ApplyMuted(group, muted);
        var result = AudioCommandResult.Fallback(AudioCommand.SetMuted, group, volume: null, muted, TimeSpan.Zero);
        PublishMutedChanged(state, result.Status, AudioSettingsChangeSource.Command);
        EmitAdapterUnavailable(group, AudioCommand.SetMuted, result.Message);
        return Task.FromResult(result);
    }

    internal AudioCommandResult ApplyVolumeState(
        AudioGroup group,
        float normalizedVolume,
        AudioCommandStatus status,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(group))
        {
            var invalidGroup = AudioCommandResult.InvalidGroup(AudioCommand.SetVolume, elapsed);
            EmitGroupDiagnostic(invalidGroup.ErrorCode!, "Audio group rejected", invalidGroup.Message, group, AudioCommand.SetVolume);
            return invalidGroup;
        }

        if (float.IsNaN(normalizedVolume) || normalizedVolume < 0f || normalizedVolume > 1f)
        {
            var invalidValue = AudioCommandResult.InvalidValue(AudioCommand.SetVolume, group, normalizedVolume, elapsed);
            EmitGroupDiagnostic(invalidValue.ErrorCode!, "Audio volume rejected", invalidValue.Message, group, AudioCommand.SetVolume);
            return invalidValue;
        }

        var state = ApplyVolume(group, normalizedVolume);
        var result = new AudioCommandResult(
            AudioCommand.SetVolume,
            status,
            handle: null,
            group,
            normalizedVolume,
            muted: null,
            errorCode,
            message,
            elapsed);
        PublishVolumeChanged(state, result.Status, AudioSettingsChangeSource.Command);
        return result;
    }

    internal AudioCommandResult ApplyMutedState(
        AudioGroup group,
        bool muted,
        AudioCommandStatus status,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(group))
        {
            var invalidGroup = AudioCommandResult.InvalidGroup(AudioCommand.SetMuted, elapsed);
            EmitGroupDiagnostic(invalidGroup.ErrorCode!, "Audio group rejected", invalidGroup.Message, group, AudioCommand.SetMuted);
            return invalidGroup;
        }

        var state = ApplyMuted(group, muted);
        var result = new AudioCommandResult(
            AudioCommand.SetMuted,
            status,
            handle: null,
            group,
            volume: null,
            muted,
            errorCode,
            message,
            elapsed);
        PublishMutedChanged(state, result.Status, AudioSettingsChangeSource.Command);
        return result;
    }

    private void LoadGroupStatesFromSettings()
    {
        foreach (var group in AudioSettingsKeys.DefaultGroups)
        {
            var volume = ReadVolumeSetting(group);
            var muted = ReadMutedSetting(group);
            UpdateState(group, volume, muted);
        }
    }

    private float ReadVolumeSetting(AudioGroup group)
    {
        var key = AudioSettingsKeys.VolumeKey(group);
        if (_settingsService is null || !_settingsService.TryGet<object?>(key, out var raw))
        {
            _settingsService?.Set(key, AudioSettingsKeys.DefaultVolume);
            return AudioSettingsKeys.DefaultVolume;
        }

        if (TryConvertVolume(raw, out var volume))
        {
            return volume;
        }

        _settingsService.Set(key, AudioSettingsKeys.DefaultVolume);
        EmitInvalidSetting(
            "gf.audio.settings.volume.invalid",
            "Audio volume setting recovered",
            "Audio volume setting was missing, malformed, or outside the 0..1 range; default volume was applied.",
            key,
            group,
            raw);
        return AudioSettingsKeys.DefaultVolume;
    }

    private bool ReadMutedSetting(AudioGroup group)
    {
        var key = AudioSettingsKeys.MutedKey(group);
        if (_settingsService is null || !_settingsService.TryGet<object?>(key, out var raw))
        {
            _settingsService?.Set(key, AudioSettingsKeys.DefaultMuted);
            return AudioSettingsKeys.DefaultMuted;
        }

        if (raw is bool muted)
        {
            return muted;
        }

        _settingsService.Set(key, AudioSettingsKeys.DefaultMuted);
        EmitInvalidSetting(
            "gf.audio.settings.muted.invalid",
            "Audio mute setting recovered",
            "Audio mute setting was malformed; default mute state was applied.",
            key,
            group,
            raw);
        return AudioSettingsKeys.DefaultMuted;
    }

    private AudioGroupState ApplyVolume(AudioGroup group, float normalizedVolume)
    {
        AudioGroupState updated;
        lock (_sync)
        {
            var current = _groupStates[group];
            updated = new AudioGroupState(
                group,
                normalizedVolume,
                current.Muted,
                current.VolumeSettingKey,
                current.MutedSettingKey);
            _groupStates[group] = updated;
        }

        _settingsService?.Set(updated.VolumeSettingKey, normalizedVolume);
        return updated;
    }

    private AudioGroupState ApplyMuted(AudioGroup group, bool muted)
    {
        AudioGroupState updated;
        lock (_sync)
        {
            var current = _groupStates[group];
            updated = new AudioGroupState(
                group,
                current.NormalizedVolume,
                muted,
                current.VolumeSettingKey,
                current.MutedSettingKey);
            _groupStates[group] = updated;
        }

        _settingsService?.Set(updated.MutedSettingKey, muted);
        return updated;
    }

    private void UpdateState(AudioGroup group, float normalizedVolume, bool muted)
    {
        var state = new AudioGroupState(
            group,
            normalizedVolume,
            muted,
            AudioSettingsKeys.VolumeKey(group),
            AudioSettingsKeys.MutedKey(group));

        lock (_sync)
        {
            _groupStates[group] = state;
        }
    }

    private void PublishVolumeChanged(
        AudioGroupState state,
        AudioCommandStatus status,
        AudioSettingsChangeSource source)
    {
        _eventBus?.Publish(new AudioGroupVolumeChangedEvent(
            state.Group,
            state.NormalizedVolume,
            state.Muted,
            source,
            status));
    }

    private void PublishMutedChanged(
        AudioGroupState state,
        AudioCommandStatus status,
        AudioSettingsChangeSource source)
    {
        _eventBus?.Publish(new AudioGroupMutedChangedEvent(
            state.Group,
            state.NormalizedVolume,
            state.Muted,
            source,
            status));
    }

    private static bool TryConvertVolume(object? raw, out float volume)
    {
        switch (raw)
        {
            case float value when value >= 0f && value <= 1f:
                volume = value;
                return true;
            case double value when value >= 0d && value <= 1d:
                volume = (float)value;
                return true;
            case decimal value when value >= 0m && value <= 1m:
                volume = (float)value;
                return true;
            case int value when value is >= 0 and <= 1:
                volume = value;
                return true;
            case long value when value is >= 0L and <= 1L:
                volume = value;
                return true;
            default:
                volume = AudioSettingsKeys.DefaultVolume;
                return false;
        }
    }

    private static void EnsureGroup(AudioGroup group)
    {
        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.");
        }
    }

    private static Dictionary<AudioGroup, AudioGroupState> CreateDefaultGroupStates()
    {
        return AudioSettingsKeys.DefaultGroups.ToDictionary(
            group => group,
            group => new AudioGroupState(
                group,
                AudioSettingsKeys.DefaultVolume,
                AudioSettingsKeys.DefaultMuted,
                AudioSettingsKeys.VolumeKey(group),
                AudioSettingsKeys.MutedKey(group)));
    }

    private Task<AudioPlaybackResult> PlayFallbackAsync(
        string audioKey,
        AudioGroup group,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = options ?? new AudioPlayOptions();

        if (!AudioKey.TryNormalize(audioKey, out var normalizedKey))
        {
            var invalid = AudioPlaybackResult.InvalidKey(audioKey, group, TimeSpan.Zero);
            EmitInvalidKey(invalid.AudioKey, "Audio playback rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        var result = AudioPlaybackResult.Fallback(normalizedKey, group, TimeSpan.Zero);
        EmitAdapterUnavailable(normalizedKey, group, "Audio playback fallback no-op", result.Message);
        return Task.FromResult(result);
    }

    private void EmitInvalidKey(string audioKey, string title, string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.audio.key.invalid",
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_key"] = audioKey,
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Use a stable audio key",
                    "Pass a lowercase dotted audio key registered by the active audio adapter or resource catalog.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitAdapterUnavailable(string audioKey, AudioGroup group, string title, string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.audio.adapter.unavailable",
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_key"] = audioKey,
                ["audio_group"] = group.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register audio adapter",
                    "Install or register a Project Default audio adapter before startup procedures need audible feedback.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitAdapterUnavailable(AudioGroup group, AudioCommand command, string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.audio.adapter.unavailable",
            "Audio command fallback no-op",
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_group"] = group.ToString(),
                ["command"] = command.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register audio adapter",
                    "Install or register a Project Default audio adapter before startup procedures need audible feedback.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitHandleDiagnostic(string code, string title, string message, string audioKey, Guid handleId)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Info,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_key"] = audioKey,
                ["handle_id"] = handleId.ToString("D"),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect audio lifecycle",
                    "Verify that callers stop only handles returned by the active audio adapter.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017"]);
    }

    private void EmitCommandDiagnostic(string code, string title, string message, string audioKey, Guid handleId, AudioCommand command)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Info,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_key"] = audioKey,
                ["handle_id"] = handleId.ToString("D"),
                ["command"] = command.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect audio adapter support",
                    "Verify that the active audio adapter supports this framework command before relying on it.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017"]);
    }

    private void EmitGroupDiagnostic(string code, string title, string message, AudioGroup group, AudioCommand command)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["audio_group"] = group.ToString(),
                ["command"] = command.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Use a supported audio group",
                    "Pass one of the framework-defined audio groups and a normalized 0..1 value for volume commands.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0016", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017"]);
    }

    private void EmitInvalidSetting(
        string code,
        string title,
        string message,
        string settingKey,
        AudioGroup group,
        object? rawValue)
    {
        var context = new Dictionary<string, string>
        {
            ["settings_key"] = settingKey,
            ["audio_group"] = group.ToString(),
            ["service"] = ServiceName,
            ["recovered_volume"] = AudioSettingsKeys.DefaultVolume.ToString("0.###"),
            ["recovered_muted"] = AudioSettingsKeys.DefaultMuted.ToString()
        };

        if (rawValue is not null)
        {
            context["value_type"] = rawValue.GetType().Name;
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            code,
            title,
            message,
            blocksBoot: false,
            context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Reset audio setting",
                    "Remove or rewrite the invalid audio setting value using normalized 0..1 volume and boolean mute values.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md")
            ],
            relatedAdrIds: ["ADR-0008", "ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }
}
