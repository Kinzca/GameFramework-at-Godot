namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by UI open operations.
/// </summary>
public sealed record UiOpenResult
{
    private const string RedactedKey = "[redacted]";

    /// <summary>Creates a UI open result.</summary>
    public UiOpenResult(
        UiOpenStatus status,
        string uiKey,
        UiHandle? handle,
        UiLayer layer,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "UI open status must be defined.");
        }

        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateInvariants(status, uiKey, handle, layer, errorCode);

        Status = status;
        UiKey = GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) ? normalizedKey : RedactedKey;
        Handle = handle;
        Layer = layer;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether the open operation succeeded.</summary>
    public bool Succeeded => Status == UiOpenStatus.Opened;

    /// <summary>Gets the operation status.</summary>
    public UiOpenStatus Status { get; }

    /// <summary>Gets the normalized UI key or a redacted placeholder for invalid input.</summary>
    public string UiKey { get; }

    /// <summary>Gets the open handle when the operation succeeded.</summary>
    public UiHandle? Handle { get; }

    /// <summary>Gets the framework layer used by the operation.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates a successful open result.</summary>
    public static UiOpenResult Opened(UiHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new UiOpenResult(
            UiOpenStatus.Opened,
            handle.UiKey,
            handle,
            handle.Layer,
            errorCode: null,
            "UI surface opened.",
            elapsed);
    }

    /// <summary>Creates an invalid-key open result.</summary>
    public static UiOpenResult InvalidKey(string? uiKey, UiLayer layer, TimeSpan elapsed)
    {
        return new UiOpenResult(
            UiOpenStatus.InvalidKey,
            uiKey ?? string.Empty,
            handle: null,
            layer,
            "gf.ui.key.invalid",
            "UI key is invalid.",
            elapsed);
    }

    /// <summary>Creates an adapter-unavailable open result.</summary>
    public static UiOpenResult AdapterUnavailable(string uiKey, UiLayer layer, TimeSpan elapsed)
    {
        return new UiOpenResult(
            UiOpenStatus.AdapterUnavailable,
            uiKey,
            handle: null,
            layer,
            "gf.ui.adapter.unavailable",
            "No concrete UI adapter is registered for this UI key.",
            elapsed);
    }

    /// <summary>Creates an already-open result.</summary>
    public static UiOpenResult AlreadyOpen(UiHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new UiOpenResult(
            UiOpenStatus.AlreadyOpen,
            handle.UiKey,
            handle,
            handle.Layer,
            "gf.ui.already_open",
            "UI key already has an open instance.",
            elapsed);
    }

    /// <summary>Creates a failed open result.</summary>
    public static UiOpenResult Failed(string uiKey, UiLayer layer, string errorCode, string message, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentNullException.ThrowIfNull(message);
        return new UiOpenResult(UiOpenStatus.Failed, uiKey, handle: null, layer, errorCode, message, elapsed);
    }

    private static void ValidateInvariants(
        UiOpenStatus status,
        string uiKey,
        UiHandle? handle,
        UiLayer layer,
        string? errorCode)
    {
        if (status == UiOpenStatus.Opened)
        {
            ValidateSuccessfulOpen(uiKey, handle, layer, errorCode);
            return;
        }

        ValidateFailedOpen(status, uiKey, handle, layer, errorCode);
    }

    private static void ValidateSuccessfulOpen(string uiKey, UiHandle? handle, UiLayer layer, string? errorCode)
    {
        if (handle is null)
        {
            throw new ArgumentException("Successful UI open results must include a handle.", nameof(handle));
        }

        if (!string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful UI open results cannot include an error code.", nameof(errorCode));
        }

        EnsureHandleMatchesRequest(uiKey, handle, layer);
    }

    private static void ValidateFailedOpen(
        UiOpenStatus status,
        string uiKey,
        UiHandle? handle,
        UiLayer layer,
        string? errorCode)
    {
        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed UI open results must include a stable error code.", nameof(errorCode));
        }

        if (status == UiOpenStatus.AlreadyOpen)
        {
            if (handle is null)
            {
                throw new ArgumentException("Already-open UI results must include the existing handle.", nameof(handle));
            }

            EnsureHandleMatchesRequest(uiKey, handle, layer);
            return;
        }

        if (handle is not null)
        {
            throw new ArgumentException("Failed UI open results cannot include a handle except AlreadyOpen.", nameof(handle));
        }
    }

    private static void EnsureHandleMatchesRequest(string uiKey, UiHandle handle, UiLayer layer)
    {
        if (!GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) || normalizedKey != handle.UiKey)
        {
            throw new ArgumentException("UI open result handle must match the requested UI key.", nameof(uiKey));
        }

        if (handle.Layer != layer)
        {
            throw new ArgumentException("UI open result handle layer must match the result layer.", nameof(layer));
        }
    }
}
