namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level audio contract.
/// </summary>
public interface IAudioService : IFrameworkService
{
    /// <summary>Gets currently active playback handles.</summary>
    IReadOnlyList<AudioHandle> ActiveHandles { get; }

    /// <summary>Gets current plain settings state for every framework audio group.</summary>
    IReadOnlyList<AudioGroupState> GroupStates { get; }

    /// <summary>Gets current plain settings state for one framework audio group.</summary>
    AudioGroupState GetGroupState(AudioGroup group);

    /// <summary>Plays a music audio key.</summary>
    Task<AudioPlaybackResult> PlayMusicAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Plays a sound-effect audio key.</summary>
    Task<AudioPlaybackResult> PlaySfxAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Plays a user-interface audio key.</summary>
    Task<AudioPlaybackResult> PlayUiAsync(
        string audioKey,
        AudioPlayOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Stops an active playback handle.</summary>
    Task<AudioStopResult> StopAsync(
        AudioHandle handle,
        AudioStopOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Pauses an active playback handle.</summary>
    Task<AudioCommandResult> PauseAsync(
        AudioHandle handle,
        CancellationToken cancellationToken);

    /// <summary>Resumes a paused playback handle.</summary>
    Task<AudioCommandResult> ResumeAsync(
        AudioHandle handle,
        CancellationToken cancellationToken);

    /// <summary>Sets normalized volume for an audio group.</summary>
    Task<AudioCommandResult> SetVolumeAsync(
        AudioGroup group,
        float normalizedVolume,
        CancellationToken cancellationToken);

    /// <summary>Sets mute state for an audio group.</summary>
    Task<AudioCommandResult> SetMutedAsync(
        AudioGroup group,
        bool muted,
        CancellationToken cancellationToken);
}
