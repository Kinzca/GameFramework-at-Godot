namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain camera shake request.
/// </summary>
public sealed record CameraShakeRequest
{
    /// <summary>Creates a camera shake request.</summary>
    public CameraShakeRequest(string shakeKey, float strength, TimeSpan duration)
    {
        if (!CameraKey.TryNormalize(shakeKey, out var normalizedKey))
        {
            throw new ArgumentException(
                "Camera shake keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
                nameof(shakeKey));
        }

        if (float.IsNaN(strength) || strength <= 0f || float.IsInfinity(strength))
        {
            throw new ArgumentOutOfRangeException(nameof(strength), "Camera shake strength must be positive and finite.");
        }

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Camera shake duration must be positive.");
        }

        ShakeKey = normalizedKey;
        Strength = strength;
        Duration = duration;
    }

    /// <summary>Gets the stable shake key.</summary>
    public string ShakeKey { get; }

    /// <summary>Gets normalized adapter-neutral shake strength.</summary>
    public float Strength { get; }

    /// <summary>Gets requested shake duration.</summary>
    public TimeSpan Duration { get; }
}
