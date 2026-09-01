namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Plain adapter-local result returned by a FairyGUI UIForm host.
/// </summary>
public sealed record FairyGuiUiFormSurfaceResult
{
    /// <summary>Creates a FairyGUI UIForm host result.</summary>
    public FairyGuiUiFormSurfaceResult(
        FairyGuiUiFormSurfaceStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "FairyGUI UIForm host status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (IsSuccess(status) && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful FairyGUI UIForm host results cannot include an error code.", nameof(errorCode));
        }

        if (!IsSuccess(status) && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed FairyGUI UIForm host results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the host operation succeeded.</summary>
    public bool Succeeded => IsSuccess(Status);

    /// <summary>Gets the host status.</summary>
    public FairyGuiUiFormSurfaceStatus Status { get; }

    /// <summary>Gets the stable diagnostic code for failed operations.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the plain host message.</summary>
    public string Message { get; }

    /// <summary>Creates an opened host result.</summary>
    public static FairyGuiUiFormSurfaceResult Opened()
    {
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.Opened,
            errorCode: null,
            "FairyGUI UIForm surface opened.");
    }

    /// <summary>Creates a closed host result.</summary>
    public static FairyGuiUiFormSurfaceResult Closed()
    {
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.Closed,
            errorCode: null,
            "FairyGUI UIForm surface closed.");
    }

    /// <summary>Creates a plugin-unavailable host result.</summary>
    public static FairyGuiUiFormSurfaceResult PluginUnavailable()
    {
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.PluginUnavailable,
            "gf.ui.fairygui.plugin_missing",
            "FairyGUI plugin or runtime bridge is unavailable.");
    }

    /// <summary>Creates a missing-package host result.</summary>
    public static FairyGuiUiFormSurfaceResult MissingPackage(string packageName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.MissingPackage,
            "gf.ui.fairygui.package_missing",
            $"FairyGUI package `{packageName.Trim()}` is missing.");
    }

    /// <summary>Creates a missing-component host result.</summary>
    public static FairyGuiUiFormSurfaceResult MissingComponent(string componentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.MissingComponent,
            "gf.ui.fairygui.component_missing",
            $"FairyGUI component `{componentName.Trim()}` is missing.");
    }

    /// <summary>Creates a binding-mismatch host result.</summary>
    public static FairyGuiUiFormSurfaceResult BindingMismatch(string bindingTypeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingTypeName);
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.BindingMismatch,
            "gf.ui.fairygui.binding_mismatch",
            $"Generated binding `{bindingTypeName.Trim()}` does not match the FairyGUI component.");
    }

    /// <summary>Creates an unknown-instance host result.</summary>
    public static FairyGuiUiFormSurfaceResult UnknownInstance()
    {
        return new FairyGuiUiFormSurfaceResult(
            FairyGuiUiFormSurfaceStatus.UnknownInstance,
            "gf.ui.fairygui.instance_unknown",
            "The FairyGUI UIForm host does not own the requested instance.");
    }

    /// <summary>Creates a generic failed host result.</summary>
    public static FairyGuiUiFormSurfaceResult Failed(string errorCode, string message)
    {
        return new FairyGuiUiFormSurfaceResult(FairyGuiUiFormSurfaceStatus.Failed, errorCode, message);
    }

    private static bool IsSuccess(FairyGuiUiFormSurfaceStatus status)
    {
        return status is FairyGuiUiFormSurfaceStatus.Opened or FairyGuiUiFormSurfaceStatus.Closed;
    }
}
