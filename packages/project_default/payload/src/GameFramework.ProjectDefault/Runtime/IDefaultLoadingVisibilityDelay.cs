namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default delay boundary used to keep Loading UI observable without making tests sleep.
/// </summary>
public interface IDefaultLoadingVisibilityDelay
{
    /// <summary>Delays for the requested observable Loading UI duration.</summary>
    Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken);
}
