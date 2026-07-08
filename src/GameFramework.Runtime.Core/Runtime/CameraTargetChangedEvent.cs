namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a camera target change.
/// </summary>
public sealed record CameraTargetChangedEvent
{
    /// <summary>Creates a camera target changed event payload.</summary>
    public CameraTargetChangedEvent(string? cameraKey, string? previousTargetKey, string? targetKey, string diagnosticCode, string message)
    {
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        PreviousTargetKey = NormalizeOptionalTargetKey(previousTargetKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        DiagnosticCode = CameraDiagnosticText.RequireCode(diagnosticCode, nameof(diagnosticCode));
        Message = CameraDiagnosticText.SanitizeMessage(message, nameof(message));
    }

    /// <summary>Gets the active camera key when known.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the previous target key when one was active.</summary>
    public string? PreviousTargetKey { get; }

    /// <summary>Gets the new target key when one was selected.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the stable diagnostic code associated with the target change.</summary>
    public string DiagnosticCode { get; }

    /// <summary>Gets a plain human-readable target change message.</summary>
    public string Message { get; }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera target changed event camera key is invalid.", nameof(cameraKey));
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey)
            ? normalizedKey
            : throw new ArgumentException("Camera target changed event target key is invalid.", nameof(targetKey));
    }

}
