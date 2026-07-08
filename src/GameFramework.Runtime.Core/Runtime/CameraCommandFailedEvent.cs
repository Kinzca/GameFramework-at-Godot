namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for failed camera commands.
/// </summary>
public sealed record CameraCommandFailedEvent
{
    /// <summary>Creates a camera command failed event payload.</summary>
    public CameraCommandFailedEvent(
        string commandName,
        string? cameraKey,
        string? targetKey,
        CameraCommandStatus status,
        string errorCode,
        string message,
        IReadOnlyList<FrameworkDiagnosticAction>? actions,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status) || status == CameraCommandStatus.Applied)
        {
            throw new ArgumentException("Camera command failed events require a non-success camera command status.", nameof(status));
        }

        CommandName = RequireCommandName(commandName);
        CameraKey = NormalizeOptionalCameraKey(cameraKey);
        TargetKey = NormalizeOptionalTargetKey(targetKey);
        Status = status;
        ErrorCode = CameraDiagnosticText.RequireCode(errorCode, nameof(errorCode));
        Message = CameraDiagnosticText.SanitizeMessage(message, nameof(message));
        Actions = actions is null || actions.Count == 0
            ? Array.Empty<FrameworkDiagnosticAction>()
            : Array.AsReadOnly(actions.ToArray());
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the stable command name.</summary>
    public string CommandName { get; }

    /// <summary>Gets the normalized camera key or redacted placeholder when supplied.</summary>
    public string? CameraKey { get; }

    /// <summary>Gets the normalized target key or redacted placeholder when supplied.</summary>
    public string? TargetKey { get; }

    /// <summary>Gets the failed command status.</summary>
    public CameraCommandStatus Status { get; }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string ErrorCode { get; }

    /// <summary>Gets a plain human-readable failure message.</summary>
    public string Message { get; }

    /// <summary>Gets remediation actions for the failure.</summary>
    public IReadOnlyList<FrameworkDiagnosticAction> Actions { get; }

    /// <summary>Gets the elapsed command time.</summary>
    public TimeSpan Elapsed { get; }

    private static string RequireCommandName(string commandName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandName);
        var trimmed = commandName.Trim();
        foreach (var character in trimmed)
        {
            if (character is >= 'a' and <= 'z' ||
                character is >= '0' and <= '9' ||
                character is '_' or '-')
            {
                continue;
            }

            throw new ArgumentException("Camera command names must be lowercase plain identifiers.", nameof(commandName));
        }

        return trimmed;
    }

    private static string? NormalizeOptionalCameraKey(string? cameraKey)
    {
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return null;
        }

        return GameFrameworkAtGodot.Core.CameraKey.TryNormalize(cameraKey, out var normalizedKey) ? normalizedKey : "[redacted]";
    }

    private static string? NormalizeOptionalTargetKey(string? targetKey)
    {
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey) ? normalizedKey : "[redacted]";
    }

}
