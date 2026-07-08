namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a successful camera activation.
/// </summary>
public sealed record CameraActivatedEvent
{
    /// <summary>Creates a camera activated event payload.</summary>
    public CameraActivatedEvent(string cameraKey, string? targetKey, CameraPose pose, TimeSpan elapsed)
    {
        CameraKey = GameFrameworkAtGodot.Core.CameraKey.Require(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Pose = pose ?? throw new ArgumentNullException(nameof(pose));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the normalized active camera key.</summary>
    public string CameraKey { get; }

    /// <summary>Gets the normalized target key when activation also selected a target.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the plain camera pose after activation.</summary>
    public CameraPose Pose { get; }

    /// <summary>Gets the elapsed activation time.</summary>
    public TimeSpan Elapsed { get; }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera activated event target key is invalid.", nameof(targetKey));
    }
}
