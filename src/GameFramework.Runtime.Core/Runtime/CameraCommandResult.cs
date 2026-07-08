namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by camera operations.
/// </summary>
public sealed record CameraCommandResult
{
    private const string RedactedKey = "[redacted]";

    /// <summary>Creates a camera command result.</summary>
    public CameraCommandResult(
        CameraCommandStatus status,
        string? cameraKey,
        string? targetKey,
        CameraPose? pose,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Camera command status must be defined.");
        }

        ValidateInvariants(status, cameraKey, targetKey, errorCode);

        Status = status;
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Pose = pose;
        ErrorCode = status == CameraCommandStatus.Applied
            ? null
            : CameraDiagnosticText.RequireCode(errorCode, nameof(errorCode));
        Message = CameraDiagnosticText.SanitizeMessage(message, nameof(message));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether the command was applied by a concrete adapter.</summary>
    public bool Succeeded => Status == CameraCommandStatus.Applied;

    /// <summary>Gets the operation status.</summary>
    public CameraCommandStatus Status { get; }

    /// <summary>Gets the normalized camera key, when the command targeted one.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the normalized target key, when the command targeted one.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the requested pose, when the command used one.</summary>
    public CameraPose? Pose { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates an applied result.</summary>
    public static CameraCommandResult Applied(
        string? cameraKey,
        string? targetKey,
        CameraPose? pose,
        TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.Applied,
            cameraKey,
            targetKey,
            pose,
            errorCode: null,
            "Camera command applied.",
            elapsed);
    }

    /// <summary>Creates an invalid-camera-key result.</summary>
    public static CameraCommandResult InvalidCameraKey(string? cameraKey, TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.InvalidCameraKey,
            cameraKey,
            targetKey: null,
            pose: null,
            "gf.camera.key.invalid",
            "Camera key is invalid.",
            elapsed);
    }

    /// <summary>Creates an invalid-target-key result.</summary>
    public static CameraCommandResult InvalidTargetKey(string? targetKey, TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.InvalidTargetKey,
            cameraKey: null,
            targetKey,
            pose: null,
            "gf.camera.target.invalid",
            "Camera target key is invalid.",
            elapsed);
    }

    /// <summary>Creates a fallback-unavailable result for a camera key.</summary>
    public static CameraCommandResult FallbackUnavailableForCamera(string cameraKey, TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.FallbackUnavailable,
            cameraKey,
            targetKey: null,
            pose: null,
            "gf.camera.adapter.unavailable",
            "No concrete camera adapter is registered for this camera command.",
            elapsed);
    }

    /// <summary>Creates a fallback-unavailable result for a target key.</summary>
    public static CameraCommandResult FallbackUnavailableForTarget(string targetKey, TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.FallbackUnavailable,
            cameraKey: null,
            targetKey,
            pose: null,
            "gf.camera.adapter.unavailable",
            "No concrete camera adapter is registered for this camera command.",
            elapsed);
    }

    /// <summary>Creates a fallback-unavailable result for a pose command.</summary>
    public static CameraCommandResult FallbackUnavailableForPose(CameraPose pose, TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.FallbackUnavailable,
            cameraKey: null,
            targetKey: null,
            pose ?? throw new ArgumentNullException(nameof(pose)),
            "gf.camera.adapter.unavailable",
            "No concrete camera adapter is registered for this camera command.",
            elapsed);
    }

    /// <summary>Creates a fallback-unavailable result for a generic command.</summary>
    public static CameraCommandResult FallbackUnavailable(TimeSpan elapsed)
    {
        return new CameraCommandResult(
            CameraCommandStatus.FallbackUnavailable,
            cameraKey: null,
            targetKey: null,
            pose: null,
            "gf.camera.adapter.unavailable",
            "No concrete camera adapter is registered for this camera command.",
            elapsed);
    }

    /// <summary>Creates an invalid request result.</summary>
    public static CameraCommandResult InvalidRequest(string errorCode, string message, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new CameraCommandResult(
            CameraCommandStatus.InvalidRequest,
            cameraKey: null,
            targetKey: null,
            pose: null,
            errorCode,
            message,
            elapsed);
    }

    /// <summary>Creates a valid-target-key-but-missing-target result.</summary>
    public static CameraCommandResult TargetMissing(string targetKey, TimeSpan elapsed)
    {
        var normalizedTargetKey = CameraTargetKey.Require(targetKey);
        return new CameraCommandResult(
            CameraCommandStatus.TargetMissing,
            cameraKey: null,
            normalizedTargetKey,
            pose: null,
            "gf.camera.target_missing",
            "Camera target key is valid but no live target is available.",
            elapsed);
    }

    /// <summary>Creates an adapter-unavailable result.</summary>
    public static CameraCommandResult AdapterUnavailable(
        string? cameraKey,
        string? targetKey,
        string message,
        TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new CameraCommandResult(
            CameraCommandStatus.AdapterUnavailable,
            cameraKey,
            targetKey,
            pose: null,
            "gf.camera.adapter.unavailable",
            message,
            elapsed);
    }

    /// <summary>Creates a transition-failed result.</summary>
    public static CameraCommandResult TransitionFailed(
        string? cameraKey,
        string? targetKey,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new CameraCommandResult(
            CameraCommandStatus.TransitionFailed,
            cameraKey,
            targetKey,
            pose: null,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.camera.transition_failed" : errorCode,
            message,
            elapsed);
    }

    /// <summary>Creates a cancelled result.</summary>
    public static CameraCommandResult Cancelled(
        string? cameraKey,
        string? targetKey,
        string message,
        TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new CameraCommandResult(
            CameraCommandStatus.Cancelled,
            cameraKey,
            targetKey,
            pose: null,
            "gf.camera.cancelled",
            message,
            elapsed);
    }

    private static void ValidateInvariants(
        CameraCommandStatus status,
        string? cameraKey,
        string? targetKey,
        string? errorCode)
    {
        if (status == CameraCommandStatus.Applied)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful camera command results cannot include an error code.", nameof(errorCode));
            }

            if (!string.IsNullOrWhiteSpace(cameraKey) &&
                !GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out _))
            {
                throw new ArgumentException("Successful camera command results cannot include an invalid camera key.", nameof(cameraKey));
            }

            if (!string.IsNullOrWhiteSpace(targetKey) &&
                !CameraTargetKey.TryNormalize(targetKey, out _))
            {
                throw new ArgumentException("Successful camera command results cannot include an invalid target key.", nameof(targetKey));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed camera command results must include a stable error code.", nameof(errorCode));
        }
    }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey) ? normalizedKey : RedactedKey;
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey) ? normalizedKey : RedactedKey;
    }
}
