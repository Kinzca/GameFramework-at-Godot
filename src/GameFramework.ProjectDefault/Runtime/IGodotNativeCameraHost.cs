using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local host for Godot-native camera node operations.
/// </summary>
public interface IGodotNativeCameraHost
{
    /// <summary>Gets a stable host name for diagnostics and evidence.</summary>
    string HostName { get; }

    /// <summary>Gets whether the host can currently resolve scene camera nodes.</summary>
    bool IsAvailable { get; }

    /// <summary>Gets adapter-local camera/target mapping issues detected without throwing during boot.</summary>
    IReadOnlyList<GodotNativeCameraHostMappingIssue> MappingIssues { get; }

    /// <summary>Returns whether the host has a camera mapping for the framework key.</summary>
    bool HasCamera(string cameraKey);

    /// <summary>Returns whether the host has a target mapping for the framework key.</summary>
    bool HasTarget(string targetKey);

    /// <summary>Activates a mapped camera key.</summary>
    Task<GodotNativeCameraHostResult> ActivateAsync(
        string cameraKey,
        CameraActivationOptions options,
        CancellationToken cancellationToken);

    /// <summary>Moves the active camera to follow a mapped target key.</summary>
    Task<GodotNativeCameraHostResult> FollowAsync(
        string cameraKey,
        string targetKey,
        CameraFollowOptions options,
        CancellationToken cancellationToken);

    /// <summary>Moves the active camera to a plain framework pose.</summary>
    Task<GodotNativeCameraHostResult> MoveToAsync(
        string cameraKey,
        CameraPose pose,
        CameraMoveOptions options,
        CancellationToken cancellationToken);

    /// <summary>Applies a minimal host-specific camera shake request.</summary>
    Task<GodotNativeCameraHostResult> ShakeAsync(
        string cameraKey,
        CameraShakeRequest request,
        CancellationToken cancellationToken);

    /// <summary>Releases host-owned camera state and subscriptions.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Adapter-local mapping kind for Godot-native camera host diagnostics.
/// </summary>
public enum GodotNativeCameraHostMappingKind
{
    /// <summary>No mapping kind is available.</summary>
    Unknown = 0,

    /// <summary>The issue belongs to a camera key mapping.</summary>
    Camera = 1,

    /// <summary>The issue belongs to a target key mapping.</summary>
    Target = 2
}

/// <summary>
/// Plain adapter-local mapping issue detected by a Godot-native camera host.
/// </summary>
public sealed record GodotNativeCameraHostMappingIssue
{
    /// <summary>Creates a mapping issue.</summary>
    public GodotNativeCameraHostMappingIssue(
        GodotNativeCameraHostMappingKind kind,
        string rawKey,
        string errorCode,
        string message)
    {
        if (!Enum.IsDefined(kind) || kind == GodotNativeCameraHostMappingKind.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Godot-native camera mapping issue kind must be defined.");
        }

        Kind = kind;
        RawKey = SanitizeKey(rawKey);
        ErrorCode = RequireDiagnosticCode(errorCode);
        Message = SanitizeMessage(message);
    }

    /// <summary>Gets whether the issue belongs to a camera or target mapping.</summary>
    public GodotNativeCameraHostMappingKind Kind { get; }

    /// <summary>Gets the sanitized mapping key supplied by adapter-local configuration.</summary>
    public string RawKey { get; }

    /// <summary>Gets the stable diagnostic code for this mapping issue.</summary>
    public string ErrorCode { get; }

    /// <summary>Gets the plain diagnostic message for this mapping issue.</summary>
    public string Message { get; }

    private static string SanitizeKey(string rawKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawKey);
        var trimmed = rawKey.Trim();
        return trimmed.Contains("://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains('/', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal)
                ? "[redacted]"
                : trimmed;
    }

    private static string RequireDiagnosticCode(string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        var trimmed = errorCode.Trim();
        if (!trimmed.StartsWith("gf.", StringComparison.Ordinal) ||
            trimmed.Any(character => character is not ('.' or '_' or >= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            throw new ArgumentException("Godot-native camera mapping diagnostic codes must use lowercase dotted format.", nameof(errorCode));
        }

        return trimmed;
    }

    private static string SanitizeMessage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var trimmed = message.Trim();
        return trimmed.Contains("://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains(".tscn", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("Godot.", StringComparison.Ordinal)
                ? "[redacted]"
                : trimmed;
    }
}

/// <summary>
/// Adapter-local result status for Godot-native camera host operations.
/// </summary>
public enum GodotNativeCameraHostResultStatus
{
    /// <summary>No result status is available.</summary>
    Unknown = 0,

    /// <summary>The host operation was applied.</summary>
    Applied = 1,

    /// <summary>The host cannot access the scene camera surface.</summary>
    HostUnavailable = 2,

    /// <summary>The requested camera key has no live camera node.</summary>
    CameraMissing = 3,

    /// <summary>The requested target key has no live target node.</summary>
    TargetMissing = 4,

    /// <summary>The camera and target are mapped to incompatible dimensions.</summary>
    TargetDimensionMismatch = 5,

    /// <summary>The host failed while applying the camera command.</summary>
    Failed = 6
}

/// <summary>
/// Plain result returned by the adapter-local Godot-native camera host.
/// </summary>
public sealed record GodotNativeCameraHostResult
{
    /// <summary>Creates a host result.</summary>
    public GodotNativeCameraHostResult(
        GodotNativeCameraHostResultStatus status,
        string? cameraKey,
        string? targetKey,
        CameraPose? pose,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status) || status == GodotNativeCameraHostResultStatus.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Godot-native camera host status must be defined.");
        }

        Status = status;
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Pose = pose;
        ErrorCode = status == GodotNativeCameraHostResultStatus.Applied
            ? null
            : RequireDiagnosticCode(errorCode);
        Message = SanitizeMessage(message);
    }

    /// <summary>Gets whether the host operation succeeded.</summary>
    public bool Succeeded => Status == GodotNativeCameraHostResultStatus.Applied;

    /// <summary>Gets the host result status.</summary>
    public GodotNativeCameraHostResultStatus Status { get; }

    /// <summary>Gets the normalized camera key when supplied.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the normalized target key when supplied.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the plain pose after the host operation, when known.</summary>
    public CameraPose? Pose { get; }

    /// <summary>Gets the stable diagnostic code when the host operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the plain diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Creates an applied host result.</summary>
    public static GodotNativeCameraHostResult Applied(string cameraKey, string? targetKey, CameraPose pose)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.Applied,
            cameraKey,
            targetKey,
            pose ?? throw new ArgumentNullException(nameof(pose)),
            errorCode: null,
            "Godot-native camera host applied the camera command.");
    }

    /// <summary>Creates a host-unavailable result.</summary>
    public static GodotNativeCameraHostResult HostUnavailable(string message)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.HostUnavailable,
            cameraKey: null,
            targetKey: null,
            pose: null,
            "gf.camera.godot.host_unavailable",
            message);
    }

    /// <summary>Creates a missing-camera result.</summary>
    public static GodotNativeCameraHostResult CameraMissing(string cameraKey)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.CameraMissing,
            cameraKey,
            targetKey: null,
            pose: null,
            "gf.camera.godot.camera_missing",
            "Godot-native camera host has no live camera node for this key.");
    }

    /// <summary>Creates a missing-target result.</summary>
    public static GodotNativeCameraHostResult TargetMissing(string cameraKey, string targetKey)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.TargetMissing,
            cameraKey,
            targetKey,
            pose: null,
            "gf.camera.godot.target_missing",
            "Godot-native camera host has no live target node for this key.");
    }

    /// <summary>Creates a dimension-mismatch result.</summary>
    public static GodotNativeCameraHostResult TargetDimensionMismatch(string cameraKey, string targetKey)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.TargetDimensionMismatch,
            cameraKey,
            targetKey,
            pose: null,
            "gf.camera.godot.target_dimension_mismatch",
            "Godot-native camera and target nodes use incompatible 2D/3D dimensions.");
    }

    /// <summary>Creates a failed host result.</summary>
    public static GodotNativeCameraHostResult Failed(
        string? cameraKey,
        string? targetKey,
        string errorCode,
        string message)
    {
        return new GodotNativeCameraHostResult(
            GodotNativeCameraHostResultStatus.Failed,
            cameraKey,
            targetKey,
            pose: null,
            errorCode,
            message);
    }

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

    private static string RequireDiagnosticCode(string? errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        var trimmed = errorCode.Trim();
        if (!trimmed.StartsWith("gf.", StringComparison.Ordinal) ||
            trimmed.Any(character => character is not ('.' or '_' or >= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            throw new ArgumentException("Godot-native camera host diagnostic codes must use lowercase dotted format.", nameof(errorCode));
        }

        return trimmed;
    }

    private static string SanitizeMessage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var trimmed = message.Trim();
        return trimmed.Contains("://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains(".tscn", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("Godot.", StringComparison.Ordinal)
                ? "[redacted]"
                : trimmed;
    }
}
