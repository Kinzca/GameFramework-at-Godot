namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a failed camera blend.
/// </summary>
public sealed record CameraBlendFailedEvent
{
    /// <summary>Creates a camera blend failed event payload.</summary>
    public CameraBlendFailedEvent(
        string? cameraKey,
        string? targetKey,
        CameraCommandStatus status,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status) || status == CameraCommandStatus.Applied)
        {
            throw new ArgumentException("Camera blend failed events require a non-success camera command status.", nameof(status));
        }

        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Status = status;
        ErrorCode = CameraDiagnosticText.RequireCode(errorCode, nameof(errorCode));
        Message = CameraDiagnosticText.SanitizeMessage(message, nameof(message));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the active camera key when known.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the active target key when known.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the failed command status.</summary>
    public CameraCommandStatus Status { get; }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string ErrorCode { get; }

    /// <summary>Gets a plain human-readable failure message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed blend time.</summary>
    public TimeSpan Elapsed { get; }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey) ? normalizedKey : "[redacted]";
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey) ? normalizedKey : "[redacted]";
    }

}
