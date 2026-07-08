namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a failed UI open operation.
/// </summary>
public sealed record UiOpenFailedEvent
{
    /// <summary>Creates a UI open failed event payload.</summary>
    public UiOpenFailedEvent(
        string uiKey,
        UiLayer layer,
        UiOpenStatus status,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "UI open status must be defined.");
        }

        if (status == UiOpenStatus.Opened)
        {
            throw new ArgumentException("UI open failed events cannot use the successful Opened status.", nameof(status));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        UiKey = GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) ? normalizedKey : "[redacted]";
        Layer = layer;
        Status = status;
        ErrorCode = errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the normalized UI key or a redacted placeholder.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the failed open status.</summary>
    public UiOpenStatus Status { get; }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string ErrorCode { get; }

    /// <summary>Gets the plain failure message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed open duration.</summary>
    public TimeSpan Elapsed { get; }
}
