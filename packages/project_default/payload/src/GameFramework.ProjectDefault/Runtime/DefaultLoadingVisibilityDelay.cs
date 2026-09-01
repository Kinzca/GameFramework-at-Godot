namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Runtime Loading UI visibility delay backed by the platform task scheduler.
/// </summary>
public sealed class DefaultLoadingVisibilityDelay : IDefaultLoadingVisibilityDelay
{
    /// <inheritdoc />
    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (duration <= TimeSpan.Zero)
        {
            return Task.CompletedTask;
        }

        return Task.Delay(duration, cancellationToken);
    }
}
