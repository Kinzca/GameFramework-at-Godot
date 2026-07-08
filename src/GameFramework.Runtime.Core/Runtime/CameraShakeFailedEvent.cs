namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a failed camera shake.
/// </summary>
public sealed record CameraShakeFailedEvent
{
    /// <summary>Creates a camera shake failed event payload.</summary>
    public CameraShakeFailedEvent(
        string shakeKey,
        string? cameraKey,
        CameraCommandStatus status,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status) || status == CameraCommandStatus.Applied)
        {
            throw new ArgumentException("Camera shake failed events require a non-success camera command status.", nameof(status));
        }

        ShakeKey = GameFrameworkAtGodot.Core.CameraKey.TryNormalize(shakeKey, out var normalizedShakeKey) ? normalizedShakeKey : "[redacted]";
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        Status = status;
        ErrorCode = CameraDiagnosticText.RequireCode(errorCode, nameof(errorCode));
        Message = CameraDiagnosticText.SanitizeMessage(message, nameof(message));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the normalized shake key or a redacted placeholder.</summary>
    public string ShakeKey { get; }

    /// <summary>Gets the active camera key when known.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the failed command status.</summary>
    public CameraCommandStatus Status { get; }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string ErrorCode { get; }

    /// <summary>Gets a plain human-readable failure message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed shake time.</summary>
    public TimeSpan Elapsed { get; }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey) ? normalizedKey : "[redacted]";
    }

}
