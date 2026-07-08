namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain settings save result boundary.
/// </summary>
public sealed record SettingsSaveResult
{
    /// <summary>Creates a settings save result.</summary>
    public SettingsSaveResult(
        SettingsOperationStatus status,
        string message,
        string? errorCode,
        TimeSpan elapsed,
        IReadOnlyList<SettingsValidationDiagnostic>? diagnostics = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var normalizedErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ValidateStatus(status, normalizedErrorCode);

        Status = status;
        Message = message.Trim();
        ErrorCode = normalizedErrorCode;
        Elapsed = elapsed;
        Diagnostics = diagnostics is null || diagnostics.Count == 0
            ? Array.Empty<SettingsValidationDiagnostic>()
            : Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets whether the save operation succeeded.</summary>
    public bool Succeeded => Status == SettingsOperationStatus.Succeeded;

    /// <summary>Gets the operation status.</summary>
    public SettingsOperationStatus Status { get; }

    /// <summary>Human-readable operation summary.</summary>
    public string Message { get; }

    /// <summary>Stable error code when the save operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Elapsed save time reported by the active persistence boundary.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Structured settings diagnostics produced by the operation.</summary>
    public IReadOnlyList<SettingsValidationDiagnostic> Diagnostics { get; }

    /// <summary>Creates a successful no-error save result.</summary>
    public static SettingsSaveResult Success(TimeSpan elapsed)
    {
        return new SettingsSaveResult(SettingsOperationStatus.Succeeded, "Settings save completed.", null, elapsed);
    }

    /// <summary>Creates a failed save result.</summary>
    public static SettingsSaveResult Failure(string message, string errorCode, IReadOnlyList<SettingsValidationDiagnostic> diagnostics, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new SettingsSaveResult(SettingsOperationStatus.Failed, message, errorCode, elapsed, diagnostics);
    }

    private static void ValidateStatus(SettingsOperationStatus status, string? errorCode)
    {
        switch (status)
        {
            case SettingsOperationStatus.Succeeded:
                if (errorCode is not null)
                {
                    throw new ArgumentException("Successful settings save results cannot include an error code.", nameof(errorCode));
                }

                break;
            case SettingsOperationStatus.Failed:
                ArgumentException.ThrowIfNullOrWhiteSpace(errorCode, nameof(errorCode));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported settings save status.");
        }
    }
}
