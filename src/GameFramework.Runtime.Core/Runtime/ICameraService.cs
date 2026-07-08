namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level camera contract.
/// </summary>
public interface ICameraService : IFrameworkService
{
    /// <summary>Gets the current plain camera state snapshot.</summary>
    CameraState State { get; }

    /// <summary>Gets whether the active service is a fallback or concrete adapter.</summary>
    CameraFallbackStatus FallbackStatus { get; }

    /// <summary>Activates a registered camera key.</summary>
    Task<CameraCommandResult> ActivateAsync(
        string cameraKey,
        CameraActivationOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Starts following a registered target key.</summary>
    Task<CameraCommandResult> FollowAsync(
        string targetKey,
        CameraFollowOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Moves or blends the active camera to a plain pose.</summary>
    Task<CameraCommandResult> MoveToAsync(
        CameraPose pose,
        CameraMoveOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Requests a camera shake effect.</summary>
    Task<CameraCommandResult> ShakeAsync(
        CameraShakeRequest request,
        CancellationToken cancellationToken);

    /// <summary>Clears the current follow target.</summary>
    Task<CameraCommandResult> ClearTargetAsync(CancellationToken cancellationToken);
}
