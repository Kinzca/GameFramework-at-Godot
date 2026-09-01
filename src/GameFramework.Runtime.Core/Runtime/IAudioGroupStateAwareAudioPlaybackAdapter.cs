namespace GameFrameworkAtGodot.Core;

public interface IAudioGroupStateAwareAudioPlaybackAdapter
{
    void SetGroupStateProvider(Func<AudioGroup, AudioGroupState> groupStateProvider);

    Task<AudioCommandResult> ApplyGroupStateAsync(
        AudioGroupState state,
        AudioCommand command,
        CancellationToken cancellationToken);

    Task ShutdownAsync(CancellationToken cancellationToken);
}
