using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain result for binding Project Default loading status to the active Loading UI.
/// </summary>
public sealed record GodotLoadingUiStatusBindingResult
{
    /// <summary>Creates a status binding result.</summary>
    public GodotLoadingUiStatusBindingResult(
        GodotLoadingUiStatusBindingStatus status,
        string uiKey,
        Guid instanceId,
        GodotLoadingUiStatusSnapshot? snapshot,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Loading UI status binding status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (status == GodotLoadingUiStatusBindingStatus.Bound)
        {
            if (snapshot is null)
            {
                throw new ArgumentException("Successful status binding results must include a snapshot.", nameof(snapshot));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful status binding results cannot include an error code.", nameof(errorCode));
            }
        }
        else if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed status binding results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        UiKey = GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) ? normalizedKey : "[redacted]";
        InstanceId = instanceId;
        Snapshot = snapshot;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the binding succeeded.</summary>
    public bool Succeeded => Status == GodotLoadingUiStatusBindingStatus.Bound;

    /// <summary>Gets the binding status.</summary>
    public GodotLoadingUiStatusBindingStatus Status { get; }

    /// <summary>Gets the normalized UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the bound snapshot when the operation succeeded.</summary>
    public GodotLoadingUiStatusSnapshot? Snapshot { get; }

    /// <summary>Gets a stable diagnostic code when binding failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a plain result message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful binding result.</summary>
    public static GodotLoadingUiStatusBindingResult Bound(GodotLoadingUiStatusSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new GodotLoadingUiStatusBindingResult(
            GodotLoadingUiStatusBindingStatus.Bound,
            snapshot.UiKey,
            snapshot.InstanceId,
            snapshot,
            errorCode: null,
            "Loading UI status snapshot bound.");
    }

    /// <summary>Creates an unknown-handle binding result.</summary>
    public static GodotLoadingUiStatusBindingResult UnknownHandle(UiHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new GodotLoadingUiStatusBindingResult(
            GodotLoadingUiStatusBindingStatus.UnknownHandle,
            handle.UiKey,
            handle.InstanceId,
            snapshot: null,
            "gf.ui.loading.status_unknown_handle",
            "Loading UI status binding rejected an unknown UI handle.");
    }

    /// <summary>Creates a failed binding result.</summary>
    public static GodotLoadingUiStatusBindingResult Failed(UiHandle handle, string errorCode, string message)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new GodotLoadingUiStatusBindingResult(
            GodotLoadingUiStatusBindingStatus.Failed,
            handle.UiKey,
            handle.InstanceId,
            snapshot: null,
            errorCode,
            message);
    }
}
