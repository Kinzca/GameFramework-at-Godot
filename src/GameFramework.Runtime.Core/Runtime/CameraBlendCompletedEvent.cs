namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a completed camera blend.
/// </summary>
public sealed record CameraBlendCompletedEvent
{
    /// <summary>Creates a camera blend completed event payload.</summary>
    public CameraBlendCompletedEvent(string? cameraKey, string? targetKey, CameraPose pose, TimeSpan elapsed)
    {
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Pose = pose ?? throw new ArgumentNullException(nameof(pose));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the active camera key when known.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the active target key when known.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the plain camera pose at blend completion.</summary>
    public CameraPose Pose { get; }

    /// <summary>Gets the elapsed blend time.</summary>
    public TimeSpan Elapsed { get; }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera blend completed event camera key is invalid.", nameof(cameraKey));
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera blend completed event target key is invalid.", nameof(targetKey));
    }
}
