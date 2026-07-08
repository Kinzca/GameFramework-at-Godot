namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a completed camera shake.
/// </summary>
public sealed record CameraShakeCompletedEvent
{
    /// <summary>Creates a camera shake completed event payload.</summary>
    public CameraShakeCompletedEvent(string shakeKey, string? cameraKey, TimeSpan elapsed)
    {
        ShakeKey = GameFrameworkAtGodot.Core.CameraKey.Require(shakeKey);
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the normalized shake key.</summary>
    public string ShakeKey { get; }

    /// <summary>Gets the active camera key when known.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the elapsed shake time.</summary>
    public TimeSpan Elapsed { get; }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera shake completed event camera key is invalid.", nameof(cameraKey));
    }
}
