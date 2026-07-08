namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain settings load result boundary.
/// </summary>
public sealed record SettingsLoadResult
{
    /// <summary>Creates a settings load result.</summary>
    public SettingsLoadResult(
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

    /// <summary>Gets whether the load operation succeeded.</summary>
    public bool Succeeded => Status == SettingsOperationStatus.Succeeded;

    /// <summary>Gets the operation status.</summary>
    public SettingsOperationStatus Status { get; }

    /// <summary>Human-readable operation summary.</summary>
    public string Message { get; }

    /// <summary>Stable error code when the load operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Elapsed load time reported by the active persistence boundary.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Structured settings diagnostics produced by the operation.</summary>
    public IReadOnlyList<SettingsValidationDiagnostic> Diagnostics { get; }

    /// <summary>Creates a successful no-error load result.</summary>
    public static SettingsLoadResult Success(TimeSpan elapsed)
    {
        return new SettingsLoadResult(SettingsOperationStatus.Succeeded, "Settings load completed.", null, elapsed);
    }

    /// <summary>Creates a failed load result.</summary>
    public static SettingsLoadResult Failure(string message, string errorCode, IReadOnlyList<SettingsValidationDiagnostic> diagnostics, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new SettingsLoadResult(SettingsOperationStatus.Failed, message, errorCode, elapsed, diagnostics);
    }

    private static void ValidateStatus(SettingsOperationStatus status, string? errorCode)
    {
        switch (status)
        {
            case SettingsOperationStatus.Succeeded:
                if (errorCode is not null)
                {
                    throw new ArgumentException("Successful settings load results cannot include an error code.", nameof(errorCode));
                }

                break;
            case SettingsOperationStatus.Failed:
                ArgumentException.ThrowIfNullOrWhiteSpace(errorCode, nameof(errorCode));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported settings load status.");
        }
    }
}
