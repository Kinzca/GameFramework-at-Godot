namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain snapshot of camera service state.
/// </summary>
public sealed record CameraState
{
    /// <summary>Creates a camera state snapshot.</summary>
    public CameraState(
        string? activeCameraKey,
        string? targetKey,
        CameraPose pose,
        CameraMode mode,
        CameraTransitionState transitionState,
        CameraFallbackStatus fallbackStatus)
        : this(
            activeCameraKey,
            targetKey,
            pose,
            mode,
            transitionState,
            fallbackStatus,
            InferAdapterKind(fallbackStatus))
    {
    }

    /// <summary>Creates a camera state snapshot.</summary>
    public CameraState(
        string? activeCameraKey,
        string? targetKey,
        CameraPose pose,
        CameraMode mode,
        CameraTransitionState transitionState,
        CameraFallbackStatus fallbackStatus,
        CameraAdapterKind adapterKind)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), "Camera mode must be defined.");
        }

        if (!Enum.IsDefined(transitionState))
        {
            throw new ArgumentOutOfRangeException(nameof(transitionState), "Camera transition state must be defined.");
        }

        if (!Enum.IsDefined(fallbackStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackStatus), "Camera fallback status must be defined.");
        }

        if (!Enum.IsDefined(adapterKind))
        {
            throw new ArgumentOutOfRangeException(nameof(adapterKind), "Camera adapter kind must be defined.");
        }

        ValidateAdapterStatusPair(fallbackStatus, adapterKind);
        ActiveCameraKey = NormalizeOptionalCameraKey(activeCameraKey, nameof(activeCameraKey));
        TargetKey = NormalizeOptionalTargetKey(targetKey, nameof(targetKey));
        Pose = pose ?? throw new ArgumentNullException(nameof(pose));
        Mode = mode;
        TransitionState = transitionState;
        FallbackStatus = fallbackStatus;
        AdapterKind = adapterKind;
    }

    /// <summary>Gets the active camera key when a camera is active.</summary>
    public string? ActiveCameraKey { get; }

    /// <summary>Gets the active follow target key when one is active.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the last known plain camera pose.</summary>
    public CameraPose Pose { get; }

    /// <summary>Gets the current camera mode.</summary>
    public CameraMode Mode { get; }

    /// <summary>Gets the current transition state.</summary>
    public CameraTransitionState TransitionState { get; }

    /// <summary>Gets fallback/concrete adapter status.</summary>
    public CameraFallbackStatus FallbackStatus { get; }

    /// <summary>Gets the plain adapter kind for this state snapshot.</summary>
    public CameraAdapterKind AdapterKind { get; }

    /// <summary>Creates the deterministic Core fallback state.</summary>
    public static CameraState Fallback()
    {
        return new CameraState(
            activeCameraKey: null,
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Idle,
            CameraTransitionState.Idle,
            CameraFallbackStatus.FallbackActive,
            CameraAdapterKind.Fallback);
    }

    private static CameraAdapterKind InferAdapterKind(CameraFallbackStatus fallbackStatus)
    {
        return fallbackStatus switch
        {
            CameraFallbackStatus.FallbackActive => CameraAdapterKind.Fallback,
            CameraFallbackStatus.ConcreteAdapter => CameraAdapterKind.Concrete,
            _ => CameraAdapterKind.Unknown
        };
    }

    private static void ValidateAdapterStatusPair(
        CameraFallbackStatus fallbackStatus,
        CameraAdapterKind adapterKind)
    {
        var expected = InferAdapterKind(fallbackStatus);
        if (expected != adapterKind)
        {
            throw new ArgumentException(
                "Camera adapter kind must match the fallback status.",
                nameof(adapterKind));
        }
    }

    private static string? NormalizeOptionalCameraKey(string? cameraKey, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        if (CameraKey.TryNormalize(cameraKey, out var normalizedKey))
        {
            return normalizedKey;
        }

        throw new ArgumentException("Camera state includes an invalid camera key.", parameterName);
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        if (CameraTargetKey.TryNormalize(targetKey, out var normalizedKey))
        {
            return normalizedKey;
        }

        throw new ArgumentException("Camera state includes an invalid target key.", parameterName);
    }
}
