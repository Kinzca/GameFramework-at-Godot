namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Audio service that resolves audio keys through GF-RESOURCE before adapter playback.
/// </summary>
public sealed class ResourceBackedAudioService : IAudioService
{
    private readonly object _sync = new();
    private readonly AudioResourceCatalog _audioCatalog;
    private readonly IAudioPlaybackAdapter _adapter;
    private readonly FallbackAudioService _settingsBackplane = new();
    private readonly Dictionary<Guid, ActiveAudioEntry> _activeHandles = new();
    private IResourceService? _resourceService;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();

    /// <summary>Creates a resource-backed audio service.</summary>
    public ResourceBackedAudioService(AudioResourceCatalog audioCatalog, IAudioPlaybackAdapter adapter)
    {
        _audioCatalog = audioCatalog ?? throw new ArgumentNullException(nameof(audioCatalog));
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
    }

    /// <inheritdoc />
    public string ServiceName => "GF-AUDIO";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IResourceService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(ISettingsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<AudioHandle> ActiveHandles
    {
        get
        {
            lock (_sync)
            {
                return _activeHandles.Values.Select(entry => entry.Handle).ToArray();
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<AudioGroupState> GroupStates => _settingsBackplane.GroupStates;

    /// <inheritdoc />
    public AudioGroupState GetGroupState(AudioGroup group)
    {
        return _settingsBackplane.GetGroupState(group);
    }

    /// <inheritdoc />
    public async Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        _resourceService = context.Services.Get<IResourceService>();
        await _settingsBackplane.InitializeAsync(context, cancellationToken).ConfigureAwait(false);
        if (_adapter is IAudioGroupStateAwareAudioPlaybackAdapter groupStateAwareAdapter)
        {
            groupStateAwareAdapter.SetGroupStateProvider(_settingsBackplane.GetGroupState);
        }
    }

    /// <inheritdoc />
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await StopActiveHandlesDuringShutdownAsync(cancellationToken).ConfigureAwait(false);
        if (_adapter is IAudioGroupStateAwareAudioPlaybackAdapter groupStateAwareAdapter)
        {
            await groupStateAwareAdapter.ShutdownAsync(cancellationToken).ConfigureAwait(false);
        }

        lock (_sync)
        {
            _activeHandles.Clear();
        }

        await _settingsBackplane.ShutdownAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlayMusicAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayResourceBackedAsync(audioKey, AudioGroup.Music, options, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlaySfxAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayResourceBackedAsync(audioKey, AudioGroup.Sfx, options, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioPlaybackResult> PlayUiAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        return PlayResourceBackedAsync(audioKey, AudioGroup.Ui, options, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AudioStopResult> StopAsync(
        AudioHandle handle,
        AudioStopOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(handle);
        var startedAt = DateTimeOffset.UtcNow;

        ActiveAudioEntry active;
        lock (_sync)
        {
            if (!_activeHandles.TryGetValue(handle.InstanceId, out active!))
            {
                var unknown = AudioStopResult.UnknownHandle(handle, ElapsedSince(startedAt));
                EmitStopDiagnostic(
                    unknown.ErrorCode!,
                    "Audio stop rejected",
                    unknown.Message,
                    handle.AudioKey,
                    handle.InstanceId,
                    FrameworkDiagnosticSeverity.Info,
                    extraContext: null);
                return unknown;
            }
        }

        AudioStopAdapterResult adapterResult;
        try
        {
            adapterResult = await _adapter.StopAsync(
                    new AudioStopAdapterRequest(handle, options ?? new AudioStopOptions()),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var failed = new AudioStopResult(
                AudioStopStatus.Failed,
                handle.AudioKey,
                handle: null,
                "gf.audio.adapter.exception",
                "Audio playback adapter threw while stopping playback.",
                ElapsedSince(startedAt));
            EmitStopDiagnostic(
                failed.ErrorCode!,
                "Audio stop adapter threw",
                failed.Message,
                handle.AudioKey,
                handle.InstanceId,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name,
                    ["resource_key"] = active.ResourceKey
                });
            return failed;
        }

        if (!adapterResult.Succeeded)
        {
            var failedStatus = adapterResult.Status == AudioStopAdapterStatus.Unsupported
                ? AudioStopStatus.Unsupported
                : AudioStopStatus.Failed;
            var failed = new AudioStopResult(
                failedStatus,
                handle.AudioKey,
                handle: null,
                adapterResult.ErrorCode ?? "gf.audio.adapter.failed",
                adapterResult.Message,
                ElapsedSince(startedAt));
            EmitStopDiagnostic(
                failed.ErrorCode!,
                "Audio stop adapter failed",
                failed.Message,
                handle.AudioKey,
                handle.InstanceId,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["adapter_status"] = adapterResult.Status.ToString(),
                    ["resource_key"] = active.ResourceKey
                });
            return failed;
        }

        lock (_sync)
        {
            _activeHandles.Remove(handle.InstanceId);
        }

        return AudioStopResult.Stopped(handle, ElapsedSince(startedAt));
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> PauseAsync(AudioHandle handle, CancellationToken cancellationToken)
    {
        return _settingsBackplane.PauseAsync(handle, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> ResumeAsync(AudioHandle handle, CancellationToken cancellationToken)
    {
        return _settingsBackplane.ResumeAsync(handle, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> SetVolumeAsync(
        AudioGroup group,
        float normalizedVolume,
        CancellationToken cancellationToken)
    {
        return ApplyVolumeAsync(group, normalizedVolume, cancellationToken);
    }

    /// <inheritdoc />
    public Task<AudioCommandResult> SetMutedAsync(
        AudioGroup group,
        bool muted,
        CancellationToken cancellationToken)
    {
        return ApplyMutedAsync(group, muted, cancellationToken);
    }

    private async Task<AudioCommandResult> ApplyVolumeAsync(
        AudioGroup group,
        float normalizedVolume,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = DateTimeOffset.UtcNow;
        if (!Enum.IsDefined(group) || float.IsNaN(normalizedVolume) || normalizedVolume < 0f || normalizedVolume > 1f)
        {
            return _settingsBackplane.ApplyVolumeState(
                group,
                normalizedVolume,
                AudioCommandStatus.InvalidValue,
                "gf.audio.volume.invalid",
                "Audio command value is invalid.",
                ElapsedSince(startedAt));
        }

        var current = _settingsBackplane.GetGroupState(group);
        var desired = new AudioGroupState(
            group,
            normalizedVolume,
            current.Muted,
            current.VolumeSettingKey,
            current.MutedSettingKey);
        var adapterResult = await ApplyGroupStateToAdapterAsync(desired, AudioCommand.SetVolume, startedAt, cancellationToken).ConfigureAwait(false);
        var committed = _settingsBackplane.ApplyVolumeState(
            group,
            normalizedVolume,
            adapterResult.Status,
            adapterResult.ErrorCode,
            adapterResult.Message,
            adapterResult.Elapsed);
        EmitCommandDiagnosticIfFailed(committed, group);
        return committed;
    }

    private async Task<AudioCommandResult> ApplyMutedAsync(
        AudioGroup group,
        bool muted,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = DateTimeOffset.UtcNow;
        if (!Enum.IsDefined(group))
        {
            return _settingsBackplane.ApplyMutedState(
                group,
                muted,
                AudioCommandStatus.InvalidGroup,
                "gf.audio.group.invalid",
                "Audio group is invalid.",
                ElapsedSince(startedAt));
        }

        var current = _settingsBackplane.GetGroupState(group);
        var desired = new AudioGroupState(
            group,
            current.NormalizedVolume,
            muted,
            current.VolumeSettingKey,
            current.MutedSettingKey);
        var adapterResult = await ApplyGroupStateToAdapterAsync(desired, AudioCommand.SetMuted, startedAt, cancellationToken).ConfigureAwait(false);
        var committed = _settingsBackplane.ApplyMutedState(
            group,
            muted,
            adapterResult.Status,
            adapterResult.ErrorCode,
            adapterResult.Message,
            adapterResult.Elapsed);
        EmitCommandDiagnosticIfFailed(committed, group);
        return committed;
    }

    private async Task<AudioCommandResult> ApplyGroupStateToAdapterAsync(
        AudioGroupState state,
        AudioCommand command,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken)
    {
        if (_adapter is not IAudioGroupStateAwareAudioPlaybackAdapter groupStateAwareAdapter)
        {
            return AudioCommandResult.Fallback(
                command,
                state.Group,
                command == AudioCommand.SetVolume ? state.NormalizedVolume : null,
                command == AudioCommand.SetMuted ? state.Muted : null,
                ElapsedSince(startedAt));
        }

        try
        {
            return await groupStateAwareAdapter.ApplyGroupStateAsync(state, command, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AudioCommandResult(
                command,
                AudioCommandStatus.Failed,
                handle: null,
                state.Group,
                command == AudioCommand.SetVolume ? state.NormalizedVolume : null,
                command == AudioCommand.SetMuted ? state.Muted : null,
                "gf.audio.adapter.exception",
                "Audio playback adapter threw while applying group state: " + ex.GetType().Name + ".",
                ElapsedSince(startedAt));
        }
    }

    private async Task StopActiveHandlesDuringShutdownAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ActiveAudioEntry> activeEntries;
        lock (_sync)
        {
            activeEntries = _activeHandles.Values.ToArray();
        }

        foreach (var entry in activeEntries)
        {
            try
            {
                var result = await _adapter.StopAsync(
                        new AudioStopAdapterRequest(entry.Handle, new AudioStopOptions(immediate: true)),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (!result.Succeeded)
                {
                    EmitStopDiagnostic(
                        result.ErrorCode ?? "gf.audio.adapter.shutdown_stop_failed",
                        "Audio shutdown stop failed",
                        result.Message,
                        entry.Handle.AudioKey,
                        entry.Handle.InstanceId,
                        FrameworkDiagnosticSeverity.Warning,
                        new Dictionary<string, string>
                        {
                            ["adapter_name"] = _adapter.AdapterName,
                            ["resource_key"] = entry.ResourceKey
                        });
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                EmitStopDiagnostic(
                    "gf.audio.adapter.shutdown_exception",
                    "Audio shutdown adapter threw",
                    "Audio playback adapter threw while stopping active playback during shutdown.",
                    entry.Handle.AudioKey,
                    entry.Handle.InstanceId,
                    FrameworkDiagnosticSeverity.Warning,
                    new Dictionary<string, string>
                    {
                        ["adapter_name"] = _adapter.AdapterName,
                        ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name,
                        ["resource_key"] = entry.ResourceKey
                    });
            }
        }
    }

    private async Task<AudioPlaybackResult> PlayResourceBackedAsync(
        string audioKey,
        AudioGroup group,
        AudioPlayOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = DateTimeOffset.UtcNow;
        var effectiveOptions = options ?? new AudioPlayOptions();

        var audioResolution = _audioCatalog.Resolve(audioKey, group);
        if (!audioResolution.Succeeded)
        {
            var failure = CreateAudioResolutionFailure(audioKey, group, audioResolution, startedAt);
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio key resolution failed",
                failure.Message,
                failure.AudioKey,
                resourceKey: null,
                FrameworkDiagnosticSeverity.Warning,
                extraContext: new Dictionary<string, string>
                {
                    ["audio_resolution_status"] = audioResolution.Status.ToString()
                });
            return failure;
        }

        var resourceService = _resourceService ?? throw new InvalidOperationException("Resource-backed audio service has not been initialized.");
        var resourceKey = audioResolution.ResourceKey!;
        var resourceResolution = resourceService.Resolve(resourceKey);
        if (!resourceResolution.Succeeded)
        {
            var failure = AudioPlaybackResult.UnknownKey(
                audioResolution.AudioKey,
                group,
                resourceResolution.ErrorCode ?? "gf.audio.resource.unknown",
                "Audio resource key is not present in the active resource catalog.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                "gf.audio.resource.unknown",
                "Audio resource key resolution failed",
                failure.Message,
                failure.AudioKey,
                resourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["resource_resolution_status"] = resourceResolution.Status.ToString()
                });
            return failure;
        }

        var catalogFailure = ValidateResolvedResource(audioResolution, resourceResolution, group, startedAt);
        if (catalogFailure is not null)
        {
            return catalogFailure;
        }

        try
        {
            _ = await resourceService.LoadAsync<object>(
                    resourceKey,
                    new ResourceLoadOptions(resourceResolution.LoadMode, resourceResolution.CachePolicy),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var failure = AudioPlaybackResult.ResourceLoadFailed(
                audioResolution.AudioKey,
                group,
                "gf.audio.resource.load_failed",
                "Audio resource failed to load before adapter playback.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio resource load failed",
                failure.Message,
                failure.AudioKey,
                resourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name,
                    ["resource_load_mode"] = resourceResolution.LoadMode!.Value.ToString()
                });
            return failure;
        }

        var request = new AudioPlaybackAdapterRequest(
            audioResolution.AudioKey,
            resourceKey,
            group,
            effectiveOptions,
            resourceResolution.LoadMode!.Value,
            resourceResolution.CachePolicy!.Value);
        AudioPlaybackAdapterResult adapterResult;
        try
        {
            adapterResult = await _adapter.PlayAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var failure = AudioPlaybackResult.AdapterFailed(
                audioResolution.AudioKey,
                group,
                "gf.audio.adapter.exception",
                "Audio playback adapter threw after resource load.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio playback adapter threw",
                failure.Message,
                failure.AudioKey,
                resourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name
                });
            return failure;
        }

        if (!adapterResult.Succeeded)
        {
            var failure = AudioPlaybackResult.AdapterFailed(
                audioResolution.AudioKey,
                group,
                adapterResult.ErrorCode ?? "gf.audio.adapter.failed",
                adapterResult.Message,
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio playback adapter failed",
                failure.Message,
                failure.AudioKey,
                resourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["adapter_name"] = _adapter.AdapterName,
                    ["adapter_status"] = adapterResult.Status.ToString()
                });
            return failure;
        }

        var handleId = adapterResult.InstanceId.GetValueOrDefault(Guid.NewGuid());
        var handle = new AudioHandle(handleId, audioResolution.AudioKey, group);
        lock (_sync)
        {
            if (_activeHandles.ContainsKey(handle.InstanceId))
            {
                var failure = AudioPlaybackResult.AdapterFailed(
                    audioResolution.AudioKey,
                    group,
                    "gf.audio.adapter.duplicate_instance_id",
                    "Audio playback adapter returned a duplicate instance id.",
                    ElapsedSince(startedAt));
                EmitPlaybackDiagnostic(
                    failure.ErrorCode!,
                    "Audio playback adapter returned duplicate handle id",
                    failure.Message,
                    failure.AudioKey,
                    resourceKey,
                    FrameworkDiagnosticSeverity.Warning,
                    new Dictionary<string, string>
                    {
                        ["adapter_name"] = _adapter.AdapterName,
                        ["handle_id"] = handle.InstanceId.ToString("D")
                    });
                return failure;
            }

            _activeHandles.Add(handle.InstanceId, new ActiveAudioEntry(handle, resourceKey));
        }

        return AudioPlaybackResult.Playing(handle, ElapsedSince(startedAt));
    }

    private static AudioPlaybackResult CreateAudioResolutionFailure(
        string audioKey,
        AudioGroup group,
        AudioResourceResolveResult audioResolution,
        DateTimeOffset startedAt)
    {
        return audioResolution.Status switch
        {
            AudioResourceResolveStatus.InvalidAudioKey => AudioPlaybackResult.InvalidKey(
                audioKey,
                group,
                ElapsedSince(startedAt)),
            AudioResourceResolveStatus.GroupMismatch => AudioPlaybackResult.GroupMismatch(
                audioResolution.AudioKey,
                group,
                audioResolution.ErrorCode ?? "gf.audio.group.mismatch",
                audioResolution.Message,
                ElapsedSince(startedAt)),
            _ => AudioPlaybackResult.UnknownKey(
                audioResolution.AudioKey,
                group,
                audioResolution.ErrorCode ?? "gf.audio.key.unknown",
                audioResolution.Message,
                ElapsedSince(startedAt))
        };
    }

    private AudioPlaybackResult? ValidateResolvedResource(
        AudioResourceResolveResult audioResolution,
        ResourceResolveResult resourceResolution,
        AudioGroup group,
        DateTimeOffset startedAt)
    {
        if (resourceResolution.Category != ResourceCatalogCategory.Audio)
        {
            var failure = AudioPlaybackResult.ResourceInvalid(
                audioResolution.AudioKey,
                group,
                "gf.audio.resource.category_invalid",
                "Resolved resource catalog entry is not an audio resource.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio resource catalog entry rejected",
                failure.Message,
                failure.AudioKey,
                audioResolution.ResourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["resource_category"] = resourceResolution.Category?.ToString() ?? "null"
                });
            return failure;
        }

        if (!string.Equals(resourceResolution.ExpectedType, audioResolution.ExpectedResourceType, StringComparison.Ordinal))
        {
            var failure = AudioPlaybackResult.ResourceTypeMismatch(
                audioResolution.AudioKey,
                group,
                "gf.audio.resource.type_mismatch",
                "Resolved resource catalog entry type does not match the audio definition.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio resource catalog type mismatch",
                failure.Message,
                failure.AudioKey,
                audioResolution.ResourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["expected_audio_type"] = audioResolution.ExpectedResourceType ?? string.Empty,
                    ["catalog_expected_type"] = resourceResolution.ExpectedType ?? string.Empty
                });
            return failure;
        }

        if (resourceResolution.LoadMode == ResourceLoadMode.Threaded)
        {
            var failure = AudioPlaybackResult.ResourceLoadModeDisallowed(
                audioResolution.AudioKey,
                group,
                "gf.audio.resource.load_mode_disallowed",
                "Threaded audio resource loading is deferred to a later concrete adapter story.",
                ElapsedSince(startedAt));
            EmitPlaybackDiagnostic(
                failure.ErrorCode!,
                "Audio resource load mode rejected",
                failure.Message,
                failure.AudioKey,
                audioResolution.ResourceKey,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["resource_load_mode"] = resourceResolution.LoadMode?.ToString() ?? "null"
                });
            return failure;
        }

        return null;
    }

    private void EmitPlaybackDiagnostic(
        string code,
        string title,
        string message,
        string audioKey,
        string? resourceKey,
        FrameworkDiagnosticSeverity severity,
        IReadOnlyDictionary<string, string>? extraContext)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["audio_key"] = audioKey,
            ["adapter_name"] = _adapter.AdapterName,
            ["service"] = ServiceName
        };

        if (!string.IsNullOrWhiteSpace(resourceKey))
        {
            context["resource_key"] = resourceKey;
        }

        if (extraContext is not null)
        {
            foreach (var pair in extraContext)
            {
                context[pair.Key] = pair.Value;
            }
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context,
            AudioDiagnosticActions(),
            ["ADR-0007", "ADR-0009", "ADR-0016"],
            ["TR-systems-index-007", "TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitStopDiagnostic(
        string code,
        string title,
        string message,
        string audioKey,
        Guid handleId,
        FrameworkDiagnosticSeverity severity,
        IReadOnlyDictionary<string, string>? extraContext)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["audio_key"] = audioKey,
            ["handle_id"] = handleId.ToString("D"),
            ["adapter_name"] = _adapter.AdapterName,
            ["service"] = ServiceName
        };

        if (extraContext is not null)
        {
            foreach (var pair in extraContext)
            {
                context[pair.Key] = pair.Value;
            }
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context,
            AudioDiagnosticActions(),
            ["ADR-0009", "ADR-0016"],
            ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void EmitCommandDiagnosticIfFailed(AudioCommandResult result, AudioGroup group)
    {
        if (result.Status is AudioCommandStatus.Applied
            or AudioCommandStatus.InvalidGroup
            or AudioCommandStatus.InvalidValue)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            result.Status == AudioCommandStatus.Fallback
                ? FrameworkDiagnosticSeverity.Info
                : FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.audio.command.failed",
            "Audio group state adapter command failed",
            result.Message,
            blocksBoot: false,
            new Dictionary<string, string>
            {
                ["audio_group"] = group.ToString(),
                ["adapter_name"] = _adapter.AdapterName,
                ["command"] = result.Command.ToString(),
                ["command_status"] = result.Status.ToString(),
                ["service"] = ServiceName
            },
            AudioDiagnosticActions(),
            ["ADR-0009", "ADR-0016"],
            ["TR-systems-index-014", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private static TimeSpan ElapsedSince(DateTimeOffset startedAt)
    {
        var elapsed = DateTimeOffset.UtcNow - startedAt;
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> AudioDiagnosticActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect audio resource boundary",
                "Verify the audio key mapping, resource catalog entry, load mode, and adapter result before retrying playback.",
                command: null,
                documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
        ];
    }

    private sealed record ActiveAudioEntry(AudioHandle Handle, string ResourceKey);
}
