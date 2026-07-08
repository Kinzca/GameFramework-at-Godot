namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for activating a camera key.
/// </summary>
public sealed record CameraActivationOptions
{
    /// <summary>Creates camera activation options.</summary>
    public CameraActivationOptions(bool force = false, TimeSpan? blendDuration = null)
    {
        if (blendDuration is { } duration && duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(blendDuration), "Camera blend duration cannot be negative.");
        }

        Force = force;
        BlendDuration = blendDuration;
    }

    /// <summary>Gets whether the activation should bypass adapter-local guards.</summary>
    public bool Force { get; }

    /// <summary>Gets the requested blend duration.</summary>
    public TimeSpan? BlendDuration { get; }
}
