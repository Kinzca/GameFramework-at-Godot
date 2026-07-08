namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for following a target key.
/// </summary>
public sealed record CameraFollowOptions
{
    /// <summary>Creates camera follow options.</summary>
    public CameraFollowOptions(bool snap = false, TimeSpan? blendDuration = null)
    {
        if (blendDuration is { } duration && duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(blendDuration), "Camera follow blend duration cannot be negative.");
        }

        Snap = snap;
        BlendDuration = blendDuration;
    }

    /// <summary>Gets whether the follow should snap immediately.</summary>
    public bool Snap { get; }

    /// <summary>Gets the requested blend duration.</summary>
    public TimeSpan? BlendDuration { get; }
}
