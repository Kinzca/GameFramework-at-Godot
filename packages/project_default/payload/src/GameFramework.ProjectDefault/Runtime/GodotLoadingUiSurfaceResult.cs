namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain adapter-local result returned by the Godot Loading UI host.
/// </summary>
public sealed record GodotLoadingUiSurfaceResult
{
    /// <summary>Creates a host result.</summary>
    public GodotLoadingUiSurfaceResult(
        GodotLoadingUiSurfaceStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Loading UI host status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (IsSuccess(status) && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful Loading UI host results cannot include an error code.", nameof(errorCode));
        }

        if (!IsSuccess(status) && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed Loading UI host results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the host operation succeeded.</summary>
    public bool Succeeded => IsSuccess(Status);

    /// <summary>Gets the host operation status.</summary>
    public GodotLoadingUiSurfaceStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when the host operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the plain host operation message.</summary>
    public string Message { get; }

    /// <summary>Creates an opened host result.</summary>
    public static GodotLoadingUiSurfaceResult Opened()
    {
        return new GodotLoadingUiSurfaceResult(
            GodotLoadingUiSurfaceStatus.Opened,
            errorCode: null,
            "Godot Loading UI surface opened.");
    }

    /// <summary>Creates a bound host result.</summary>
    public static GodotLoadingUiSurfaceResult Bound()
    {
        return new GodotLoadingUiSurfaceResult(
            GodotLoadingUiSurfaceStatus.Bound,
            errorCode: null,
            "Godot Loading UI status snapshot bound.");
    }

    /// <summary>Creates a closed host result.</summary>
    public static GodotLoadingUiSurfaceResult Closed()
    {
        return new GodotLoadingUiSurfaceResult(
            GodotLoadingUiSurfaceStatus.Closed,
            errorCode: null,
            "Godot Loading UI surface closed.");
    }

    /// <summary>Creates an invalid-resource host result.</summary>
    public static GodotLoadingUiSurfaceResult InvalidResource(string message)
    {
        return new GodotLoadingUiSurfaceResult(
            GodotLoadingUiSurfaceStatus.InvalidResource,
            "gf.ui.loading.invalid_resource",
            message);
    }

    /// <summary>Creates an unknown-instance host result.</summary>
    public static GodotLoadingUiSurfaceResult UnknownInstance()
    {
        return new GodotLoadingUiSurfaceResult(
            GodotLoadingUiSurfaceStatus.UnknownInstance,
            "gf.ui.loading.instance_unknown",
            "The Godot Loading UI host does not own the requested instance.");
    }

    /// <summary>Creates a generic failed host result.</summary>
    public static GodotLoadingUiSurfaceResult Failed(string errorCode, string message)
    {
        return new GodotLoadingUiSurfaceResult(GodotLoadingUiSurfaceStatus.Failed, errorCode, message);
    }

    private static bool IsSuccess(GodotLoadingUiSurfaceStatus status)
    {
        return status is
            GodotLoadingUiSurfaceStatus.Opened or
            GodotLoadingUiSurfaceStatus.Bound or
            GodotLoadingUiSurfaceStatus.Closed;
    }
}
