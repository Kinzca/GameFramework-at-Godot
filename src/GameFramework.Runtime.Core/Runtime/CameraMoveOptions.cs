namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for moving a camera to a pose.
/// </summary>
public sealed record CameraMoveOptions
{
    /// <summary>Creates camera move options.</summary>
    public CameraMoveOptions(TimeSpan? duration = null, bool keepTarget = false)
    {
        if (duration is { } effectiveDuration && effectiveDuration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Camera move duration cannot be negative.");
        }

        Duration = duration;
        KeepTarget = keepTarget;
    }

    /// <summary>Gets the requested move duration.</summary>
    public TimeSpan? Duration { get; }

    /// <summary>Gets whether the active follow target should remain associated.</summary>
    public bool KeepTarget { get; }
}
