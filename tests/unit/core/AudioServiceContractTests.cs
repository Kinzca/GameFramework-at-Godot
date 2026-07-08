using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class AudioServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "AudioServer",
        "AudioStreamPlayer",
        "Node",
        "ResourceLoader",
        "PackedScene",
        "FairyGUI",
        "SoundManager",
        "ProjectDefault"
    ];

    public static void AudioContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IAudioService)), "IAudioService should be lifecycle-compatible.");
        RequireMethod(typeof(IAudioService), nameof(IAudioService.PlayMusicAsync), typeof(Task<AudioPlaybackResult>), typeof(string), typeof(AudioPlayOptions), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.PlaySfxAsync), typeof(Task<AudioPlaybackResult>), typeof(string), typeof(AudioPlayOptions), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.PlayUiAsync), typeof(Task<AudioPlaybackResult>), typeof(string), typeof(AudioPlayOptions), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.StopAsync), typeof(Task<AudioStopResult>), typeof(AudioHandle), typeof(AudioStopOptions), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.PauseAsync), typeof(Task<AudioCommandResult>), typeof(AudioHandle), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.ResumeAsync), typeof(Task<AudioCommandResult>), typeof(AudioHandle), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.SetVolumeAsync), typeof(Task<AudioCommandResult>), typeof(AudioGroup), typeof(float), typeof(CancellationToken));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.SetMutedAsync), typeof(Task<AudioCommandResult>), typeof(AudioGroup), typeof(bool), typeof(CancellationToken));
        RequireProperty(typeof(IAudioService), nameof(IAudioService.ActiveHandles), typeof(IReadOnlyList<AudioHandle>));
        RequireProperty(typeof(IAudioService), nameof(IAudioService.GroupStates), typeof(IReadOnlyList<AudioGroupState>));
        RequireMethod(typeof(IAudioService), nameof(IAudioService.GetGroupState), typeof(AudioGroupState), typeof(AudioGroup));

        RequireProperty(typeof(AudioKey), nameof(AudioKey.Value), typeof(string));
        RequireProperty(typeof(AudioHandle), nameof(AudioHandle.InstanceId), typeof(Guid));
        RequireProperty(typeof(AudioHandle), nameof(AudioHandle.AudioKey), typeof(string));
        RequireProperty(typeof(AudioHandle), nameof(AudioHandle.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioGroupState), nameof(AudioGroupState.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioGroupState), nameof(AudioGroupState.NormalizedVolume), typeof(float));
        RequireProperty(typeof(AudioGroupState), nameof(AudioGroupState.Muted), typeof(bool));
        RequireProperty(typeof(AudioGroupState), nameof(AudioGroupState.VolumeSettingKey), typeof(string));
        RequireProperty(typeof(AudioGroupState), nameof(AudioGroupState.MutedSettingKey), typeof(string));
        RequireProperty(typeof(AudioPlayOptions), nameof(AudioPlayOptions.Loop), typeof(bool));
        RequireProperty(typeof(AudioPlayOptions), nameof(AudioPlayOptions.VolumeScale), typeof(float));
        RequireProperty(typeof(AudioStopOptions), nameof(AudioStopOptions.Immediate), typeof(bool));
        RequireProperty(typeof(AudioStopOptions), nameof(AudioStopOptions.Reason), typeof(string));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Succeeded), typeof(bool));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Status), typeof(AudioPlaybackStatus));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.AudioKey), typeof(string));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Handle), typeof(AudioHandle));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.ErrorCode), typeof(string));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Message), typeof(string));
        RequireProperty(typeof(AudioPlaybackResult), nameof(AudioPlaybackResult.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(AudioStopResult), nameof(AudioStopResult.Status), typeof(AudioStopStatus));
        RequireProperty(typeof(AudioStopResult), nameof(AudioStopResult.Handle), typeof(AudioHandle));
        RequireProperty(typeof(AudioCommandResult), nameof(AudioCommandResult.Command), typeof(AudioCommand));
        RequireProperty(typeof(AudioCommandResult), nameof(AudioCommandResult.Status), typeof(AudioCommandStatus));
        RequireProperty(typeof(AudioCommandResult), nameof(AudioCommandResult.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioCommandResult), nameof(AudioCommandResult.Volume), typeof(float));
        RequireProperty(typeof(AudioCommandResult), nameof(AudioCommandResult.Muted), typeof(bool));
        RequireProperty(typeof(AudioGroupVolumeChangedEvent), nameof(AudioGroupVolumeChangedEvent.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioGroupVolumeChangedEvent), nameof(AudioGroupVolumeChangedEvent.NormalizedVolume), typeof(float));
        RequireProperty(typeof(AudioGroupVolumeChangedEvent), nameof(AudioGroupVolumeChangedEvent.Muted), typeof(bool));
        RequireProperty(typeof(AudioGroupVolumeChangedEvent), nameof(AudioGroupVolumeChangedEvent.Source), typeof(AudioSettingsChangeSource));
        RequireProperty(typeof(AudioGroupVolumeChangedEvent), nameof(AudioGroupVolumeChangedEvent.Status), typeof(AudioCommandStatus));
        RequireProperty(typeof(AudioGroupMutedChangedEvent), nameof(AudioGroupMutedChangedEvent.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioGroupMutedChangedEvent), nameof(AudioGroupMutedChangedEvent.NormalizedVolume), typeof(float));
        RequireProperty(typeof(AudioGroupMutedChangedEvent), nameof(AudioGroupMutedChangedEvent.Muted), typeof(bool));
        RequireProperty(typeof(AudioGroupMutedChangedEvent), nameof(AudioGroupMutedChangedEvent.Source), typeof(AudioSettingsChangeSource));
        RequireProperty(typeof(AudioGroupMutedChangedEvent), nameof(AudioGroupMutedChangedEvent.Status), typeof(AudioCommandStatus));
        RequireProperty(typeof(AudioResourceDefinition), nameof(AudioResourceDefinition.AudioKey), typeof(string));
        RequireProperty(typeof(AudioResourceDefinition), nameof(AudioResourceDefinition.ResourceKey), typeof(string));
        RequireProperty(typeof(AudioResourceDefinition), nameof(AudioResourceDefinition.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioResourceDefinition), nameof(AudioResourceDefinition.ExpectedResourceType), typeof(string));
        RequireProperty(typeof(AudioResourceResolveResult), nameof(AudioResourceResolveResult.Status), typeof(AudioResourceResolveStatus));
        RequireProperty(typeof(AudioResourceResolveResult), nameof(AudioResourceResolveResult.AudioKey), typeof(string));
        RequireProperty(typeof(AudioResourceResolveResult), nameof(AudioResourceResolveResult.ResourceKey), typeof(string));
        RequireProperty(typeof(AudioResourceResolveResult), nameof(AudioResourceResolveResult.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioResourceResolveResult), nameof(AudioResourceResolveResult.ExpectedResourceType), typeof(string));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.AudioKey), typeof(string));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.ResourceKey), typeof(string));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.Group), typeof(AudioGroup));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.Options), typeof(AudioPlayOptions));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(AudioPlaybackAdapterRequest), nameof(AudioPlaybackAdapterRequest.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(AudioPlaybackAdapterResult), nameof(AudioPlaybackAdapterResult.Status), typeof(AudioPlaybackAdapterStatus));
        RequireProperty(typeof(AudioPlaybackAdapterResult), nameof(AudioPlaybackAdapterResult.InstanceId), typeof(Guid));
        RequireProperty(typeof(AudioPlaybackAdapterResult), nameof(AudioPlaybackAdapterResult.ErrorCode), typeof(string));
        RequireProperty(typeof(AudioPlaybackAdapterResult), nameof(AudioPlaybackAdapterResult.Message), typeof(string));
        RequireProperty(typeof(AudioStopAdapterRequest), nameof(AudioStopAdapterRequest.Handle), typeof(AudioHandle));
        RequireProperty(typeof(AudioStopAdapterRequest), nameof(AudioStopAdapterRequest.Options), typeof(AudioStopOptions));
        RequireProperty(typeof(AudioStopAdapterResult), nameof(AudioStopAdapterResult.Status), typeof(AudioStopAdapterStatus));
        RequireProperty(typeof(AudioStopAdapterResult), nameof(AudioStopAdapterResult.ErrorCode), typeof(string));
        RequireProperty(typeof(AudioStopAdapterResult), nameof(AudioStopAdapterResult.Message), typeof(string));

        TestAssert.Equal("audio.default.click", new AudioKey(" audio.default.click ").Value);
        TestAssert.Equal("audio.master_volume", AudioSettingsKeys.VolumeKey(AudioGroup.Master));
        TestAssert.Equal("audio.ui_muted", AudioSettingsKeys.MutedKey(AudioGroup.Ui));
        TestAssert.True(AudioSettingsKeys.DefaultGroups.Contains(AudioGroup.Voice), "Default audio groups should include Voice.");
        TestAssert.True(AudioSettingsKeys.DefaultGroups is not AudioGroup[], "Default audio groups should not expose mutable backing storage.");
        TestAssert.True(!AudioKey.TryNormalize("Audio.Default.Click", out _), "Uppercase audio keys should be rejected deterministically.");
        TestAssert.Throws<ArgumentException>(() => new AudioKey("audio.default.click/../escape"));
        TestAssert.Throws<ArgumentException>(() => new AudioHandle(Guid.Empty, "audio.default.click", AudioGroup.Ui));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new AudioHandle(Guid.NewGuid(), "audio.default.click", (AudioGroup)999));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new AudioPlayOptions(volumeScale: 1.1f));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => AudioSettingsKeys.VolumeKey((AudioGroup)999));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new AudioGroupState(AudioGroup.Ui, -0.1f, false, "audio.ui_volume", "audio.ui_muted"));

        foreach (var type in AudioPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void AudioResultsRejectInvalidInvariants()
    {
        var handle = new AudioHandle(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), "audio.default.click", AudioGroup.Ui);

        RequireNoPublicSetter(typeof(AudioPlayOptions), nameof(AudioPlayOptions.Loop));
        RequireNoPublicSetter(typeof(AudioPlayOptions), nameof(AudioPlayOptions.VolumeScale));
        RequireNoPublicSetter(typeof(AudioStopOptions), nameof(AudioStopOptions.Immediate));
        RequireNoPublicSetter(typeof(AudioStopOptions), nameof(AudioStopOptions.Reason));

        var playing = AudioPlaybackResult.Playing(handle, TimeSpan.FromMilliseconds(2));
        var invalidPlayback = AudioPlaybackResult.InvalidKey("Audio.Bad", AudioGroup.Ui, TimeSpan.Zero);
        var fallbackPlayback = AudioPlaybackResult.Fallback(handle.AudioKey, handle.Group, TimeSpan.Zero);
        var stopped = AudioStopResult.Stopped(handle, TimeSpan.Zero);
        var unknownStop = AudioStopResult.UnknownHandle(handle, TimeSpan.Zero);
        var applied = AudioCommandResult.Applied(AudioCommand.SetVolume, handle: null, AudioGroup.Ui, 0.5f, muted: null, TimeSpan.Zero);
        var unsupported = AudioCommandResult.Unsupported(AudioCommand.Pause, handle, handle.Group, TimeSpan.Zero);

        TestAssert.True(playing.Succeeded, "Playback success result should report Succeeded.");
        TestAssert.Equal(handle, playing.Handle);
        TestAssert.True(!invalidPlayback.Succeeded, "Invalid playback should fail without throwing.");
        TestAssert.Equal("[redacted]", invalidPlayback.AudioKey);
        TestAssert.Equal(AudioPlaybackStatus.Fallback, fallbackPlayback.Status);
        TestAssert.True(stopped.Succeeded, "Stop success result should report Succeeded.");
        TestAssert.Equal(AudioStopStatus.UnknownHandle, unknownStop.Status);
        TestAssert.True(applied.Succeeded, "Applied command should report Succeeded.");
        TestAssert.Equal(AudioCommandStatus.Unsupported, unsupported.Status);
        TestAssert.Equal("gf.audio.command.unsupported", unsupported.ErrorCode);

        TestAssert.Throws<ArgumentException>(() => new AudioPlaybackResult(
            AudioPlaybackStatus.Playing,
            handle.AudioKey,
            handle: null,
            handle.Group,
            errorCode: null,
            "Audio playback started.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new AudioPlaybackResult(
            AudioPlaybackStatus.Playing,
            handle.AudioKey,
            handle,
            handle.Group,
            "gf.audio.invalid_success",
            "Audio playback started.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new AudioPlaybackResult(
            AudioPlaybackStatus.Failed,
            handle.AudioKey,
            handle: null,
            handle.Group,
            errorCode: null,
            "Audio failed.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new AudioStopResult(
            AudioStopStatus.Stopped,
            handle.AudioKey,
            handle: null,
            errorCode: null,
            "Audio stopped.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new AudioCommandResult(
            AudioCommand.SetVolume,
            AudioCommandStatus.Fallback,
            handle,
            AudioGroup.Ui,
            0.5f,
            muted: null,
            "gf.audio.adapter.unavailable",
            "No adapter.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => AudioCommandResult.Applied(
            AudioCommand.Pause,
            handle: null,
            handle.Group,
            volume: null,
            muted: null,
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => AudioCommandResult.Applied(
            AudioCommand.Resume,
            handle,
            AudioGroup.Music,
            volume: null,
            muted: null,
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => AudioCommandResult.Applied(
            AudioCommand.SetVolume,
            handle: null,
            handle.Group,
            volume: null,
            muted: null,
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => AudioCommandResult.Applied(
            AudioCommand.SetMuted,
            handle: null,
            handle.Group,
            volume: null,
            muted: null,
            TimeSpan.Zero));
    }

    public static void FallbackAudioServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackAudioService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IAudioService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var invalid = service.PlaySfxAsync("Audio.Bad", new AudioPlayOptions(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var missingAdapter = service.PlayMusicAsync("audio.default.music", new AudioPlayOptions(loop: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var volume = service.SetVolumeAsync(AudioGroup.Master, 0.8f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidVolume = service.SetVolumeAsync(AudioGroup.Music, 2f, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var handle = new AudioHandle(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), "audio.default.click", AudioGroup.Ui);
        var stop = service.StopAsync(handle, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var pause = service.PauseAsync(handle, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(AudioPlaybackStatus.InvalidKey, invalid.Status);
        TestAssert.Equal(AudioPlaybackStatus.Fallback, missingAdapter.Status);
        TestAssert.Equal(AudioCommandStatus.Fallback, volume.Status);
        TestAssert.Equal(AudioCommandStatus.InvalidValue, invalidVolume.Status);
        TestAssert.Equal(AudioStopStatus.UnknownHandle, stop.Status);
        TestAssert.Equal(AudioCommandStatus.Unsupported, pause.Status);
        TestAssert.Equal(0, service.ActiveHandles.Count);
        AssertDiagnostic(diagnostics, "gf.audio.key.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.audio.adapter.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.audio.volume.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.audio.handle.unknown", FrameworkDiagnosticSeverity.Info, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.audio.command.unsupported", FrameworkDiagnosticSeverity.Info, blocksBoot: false);
    }

    public static void AudioContractSourceAvoidsMiddlewareLeakage()
    {
        foreach (var path in AudioContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden audio boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> AudioPublicTypes()
    {
        yield return typeof(IAudioService);
        yield return typeof(AudioKey);
        yield return typeof(AudioGroup);
        yield return typeof(AudioCommand);
        yield return typeof(AudioHandle);
        yield return typeof(AudioGroupState);
        yield return typeof(AudioSettingsKeys);
        yield return typeof(AudioSettingsChangeSource);
        yield return typeof(AudioGroupVolumeChangedEvent);
        yield return typeof(AudioGroupMutedChangedEvent);
        yield return typeof(AudioPlayOptions);
        yield return typeof(AudioStopOptions);
        yield return typeof(AudioPlaybackStatus);
        yield return typeof(AudioStopStatus);
        yield return typeof(AudioCommandStatus);
        yield return typeof(AudioPlaybackResult);
        yield return typeof(AudioStopResult);
        yield return typeof(AudioCommandResult);
        yield return typeof(AudioResourceDefinition);
        yield return typeof(AudioResourceCatalog);
        yield return typeof(AudioResourceResolveStatus);
        yield return typeof(AudioResourceResolveResult);
        yield return typeof(IAudioPlaybackAdapter);
        yield return typeof(AudioPlaybackAdapterStatus);
        yield return typeof(AudioPlaybackAdapterRequest);
        yield return typeof(AudioPlaybackAdapterResult);
        yield return typeof(AudioStopAdapterStatus);
        yield return typeof(AudioStopAdapterRequest);
        yield return typeof(AudioStopAdapterResult);
        yield return typeof(ResourceBackedAudioService);
    }

    private static IEnumerable<string> AudioContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IAudioService.cs"),
            Path.Combine(runtime, "AudioKey.cs"),
            Path.Combine(runtime, "AudioGroup.cs"),
            Path.Combine(runtime, "AudioCommand.cs"),
            Path.Combine(runtime, "AudioHandle.cs"),
            Path.Combine(runtime, "AudioGroupState.cs"),
            Path.Combine(runtime, "AudioSettingsKeys.cs"),
            Path.Combine(runtime, "AudioSettingsChangeSource.cs"),
            Path.Combine(runtime, "AudioGroupVolumeChangedEvent.cs"),
            Path.Combine(runtime, "AudioGroupMutedChangedEvent.cs"),
            Path.Combine(runtime, "AudioPlayOptions.cs"),
            Path.Combine(runtime, "AudioStopOptions.cs"),
            Path.Combine(runtime, "AudioPlaybackStatus.cs"),
            Path.Combine(runtime, "AudioStopStatus.cs"),
            Path.Combine(runtime, "AudioCommandStatus.cs"),
            Path.Combine(runtime, "AudioPlaybackResult.cs"),
            Path.Combine(runtime, "AudioStopResult.cs"),
            Path.Combine(runtime, "AudioCommandResult.cs"),
            Path.Combine(runtime, "AudioResourceDefinition.cs"),
            Path.Combine(runtime, "AudioResourceCatalog.cs"),
            Path.Combine(runtime, "AudioResourceResolveStatus.cs"),
            Path.Combine(runtime, "AudioResourceResolveResult.cs"),
            Path.Combine(runtime, "IAudioPlaybackAdapter.cs"),
            Path.Combine(runtime, "AudioPlaybackAdapterStatus.cs"),
            Path.Combine(runtime, "AudioPlaybackAdapterRequest.cs"),
            Path.Combine(runtime, "AudioPlaybackAdapterResult.cs"),
            Path.Combine(runtime, "AudioStopAdapterStatus.cs"),
            Path.Combine(runtime, "AudioStopAdapterRequest.cs"),
            Path.Combine(runtime, "AudioStopAdapterResult.cs"),
            Path.Combine(runtime, "FallbackAudioService.cs"),
            Path.Combine(runtime, "ResourceBackedAudioService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-AUDIO", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Audio fallback diagnostics should include an actionable remediation.");
        return diagnostic;
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static void RequireNoPublicSetter(Type owner, string name)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        TestAssert.True(property!.SetMethod is null, $"{owner.Name}.{name} should not expose a public setter.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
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

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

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

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
