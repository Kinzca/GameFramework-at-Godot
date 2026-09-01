using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-neutral Project Default boundary for binding observable startup status to the selected Loading UI.
/// </summary>
public interface IDefaultLoadingStatusSink
{
    /// <summary>Gets successfully bound loading status models in emission order.</summary>
    IReadOnlyList<DefaultLoadingStatusModel> LoadingStatusHistory { get; }

    /// <summary>Binds one startup status model to an already-open Loading UI handle.</summary>
    Task<DefaultLoadingStatusBindingResult> BindLoadingStatusAsync(
        UiHandle handle,
        DefaultLoadingStatusModel model,
        CancellationToken cancellationToken);
}

/// <summary>Plain adapter-neutral result for one Project Default Loading status binding.</summary>
public sealed record DefaultLoadingStatusBindingResult
{
    private DefaultLoadingStatusBindingResult(bool succeeded, string? errorCode, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (succeeded && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful Loading status binding cannot include an error code.", nameof(errorCode));
        }

        if (!succeeded && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed Loading status binding requires an error code.", nameof(errorCode));
        }

        Succeeded = succeeded;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the selected adapter applied the status.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets a stable failure code when binding failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a plain binding result message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful adapter-neutral binding result.</summary>
    public static DefaultLoadingStatusBindingResult Bound(string message)
    {
        return new DefaultLoadingStatusBindingResult(true, errorCode: null, message);
    }

    /// <summary>Creates a failed adapter-neutral binding result.</summary>
    public static DefaultLoadingStatusBindingResult Failed(string errorCode, string message)
    {
        return new DefaultLoadingStatusBindingResult(false, errorCode, message);
    }
}
