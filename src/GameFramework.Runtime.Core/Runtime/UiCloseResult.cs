namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by UI close operations.
/// </summary>
public sealed record UiCloseResult
{
    private const string RedactedKey = "[redacted]";

    /// <summary>Creates a UI close result.</summary>
    public UiCloseResult(
        UiCloseStatus status,
        string uiKey,
        UiHandle? handle,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "UI close status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateInvariants(status, uiKey, handle, errorCode);

        Status = status;
        UiKey = GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) ? normalizedKey : RedactedKey;
        Handle = handle;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether the close operation succeeded.</summary>
    public bool Succeeded => Status == UiCloseStatus.Closed;

    /// <summary>Gets the operation status.</summary>
    public UiCloseStatus Status { get; }

    /// <summary>Gets the normalized UI key or a redacted placeholder for invalid input.</summary>
    public string UiKey { get; }

    /// <summary>Gets the closed handle when available.</summary>
    public UiHandle? Handle { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates a successful close result.</summary>
    public static UiCloseResult Closed(UiHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new UiCloseResult(
            UiCloseStatus.Closed,
            handle.UiKey,
            handle,
            errorCode: null,
            "UI surface closed.",
            elapsed);
    }

    /// <summary>Creates an invalid-key close result.</summary>
    public static UiCloseResult InvalidKey(string? uiKey, TimeSpan elapsed)
    {
        return new UiCloseResult(
            UiCloseStatus.InvalidKey,
            uiKey ?? string.Empty,
            handle: null,
            "gf.ui.key.invalid",
            "UI key is invalid.",
            elapsed);
    }

    /// <summary>Creates an unknown-handle close result.</summary>
    public static UiCloseResult UnknownHandle(UiHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new UiCloseResult(
            UiCloseStatus.UnknownHandle,
            handle.UiKey,
            handle,
            "gf.ui.handle.unknown",
            "UI handle is not owned by the active UI service.",
            elapsed);
    }

    /// <summary>Creates a not-open close result.</summary>
    public static UiCloseResult NotOpen(string uiKey, TimeSpan elapsed)
    {
        return new UiCloseResult(
            UiCloseStatus.NotOpen,
            uiKey,
            handle: null,
            "gf.ui.not_open",
            "UI key does not have an open instance.",
            elapsed);
    }

    /// <summary>Creates an adapter-unavailable close result.</summary>
    public static UiCloseResult AdapterUnavailable(string uiKey, TimeSpan elapsed)
    {
        return new UiCloseResult(
            UiCloseStatus.AdapterUnavailable,
            uiKey,
            handle: null,
            "gf.ui.adapter.unavailable",
            "No concrete UI adapter is registered for this close request.",
            elapsed);
    }

    private static void ValidateInvariants(
        UiCloseStatus status,
        string uiKey,
        UiHandle? handle,
        string? errorCode)
    {
        if (status == UiCloseStatus.Closed)
        {
            ValidateSuccessfulClose(uiKey, handle, errorCode);
            return;
        }

        ValidateFailedClose(status, uiKey, handle, errorCode);
    }

    private static void ValidateSuccessfulClose(string uiKey, UiHandle? handle, string? errorCode)
    {
        if (handle is null)
        {
            throw new ArgumentException("Successful UI close results must include a handle.", nameof(handle));
        }

        if (!string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful UI close results cannot include an error code.", nameof(errorCode));
        }

        EnsureHandleMatchesRequest(uiKey, handle);
    }

    private static void ValidateFailedClose(
        UiCloseStatus status,
        string uiKey,
        UiHandle? handle,
        string? errorCode)
    {
        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed UI close results must include a stable error code.", nameof(errorCode));
        }

        if (status == UiCloseStatus.UnknownHandle)
        {
            if (handle is null)
            {
                throw new ArgumentException("Unknown-handle UI close results must include the rejected handle.", nameof(handle));
            }

            EnsureHandleMatchesRequest(uiKey, handle);
            return;
        }

        if (handle is not null)
        {
            throw new ArgumentException("Failed UI close results cannot include a handle except UnknownHandle.", nameof(handle));
        }
    }

    private static void EnsureHandleMatchesRequest(string uiKey, UiHandle handle)
    {
        if (!GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) || normalizedKey != handle.UiKey)
        {
            throw new ArgumentException("UI close result handle must match the requested UI key.", nameof(uiKey));
        }
    }
}
