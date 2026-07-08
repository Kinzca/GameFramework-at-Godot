namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by timer commands.
/// </summary>
public sealed record TimerCommandResult
{
    /// <summary>Creates a timer command result.</summary>
    public TimerCommandResult(
        TimerCommandStatus status,
        TimerHandle? handle,
        string? ownerId,
        double? gameplayTimeScale,
        string? errorCode,
        string message,
        string? rejectedOwnerId = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Timer command status must be defined.");
        }

        if (gameplayTimeScale is { } scale &&
            (double.IsNaN(scale) || double.IsInfinity(scale) || scale < 0d))
        {
            throw new ArgumentOutOfRangeException(nameof(gameplayTimeScale), "Gameplay time scale must be finite and non-negative.");
        }

        ValidateInvariants(status, errorCode, rejectedOwnerId);

        Status = status;
        Handle = handle;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : TimerScheduleOptions.NormalizeOwnerOrThrow(ownerId);
        RejectedOwnerId = SanitizeDiagnosticValue(rejectedOwnerId);
        GameplayTimeScale = gameplayTimeScale;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = (message ?? string.Empty).Trim();
    }

    /// <summary>Gets whether the command was applied.</summary>
    public bool Succeeded => Status == TimerCommandStatus.Applied;

    /// <summary>Gets the command status.</summary>
    public TimerCommandStatus Status { get; }

    /// <summary>Gets the command timer handle, when applicable.</summary>
    public TimerHandle? Handle { get; }

    /// <summary>Gets the command owner token, when applicable.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets a sanitized rejected owner token when owner validation failed.</summary>
    public string? RejectedOwnerId { get; }

    /// <summary>Gets the requested gameplay time-scale value, when applicable.</summary>
    public double? GameplayTimeScale { get; }

    /// <summary>Gets the stable diagnostic code when the command did not succeed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a fallback-unavailable result for a handle command.</summary>
    public static TimerCommandResult FallbackUnavailable(TimerHandle? handle, string? ownerId, double? gameplayTimeScale = null)
    {
        return new TimerCommandResult(
            TimerCommandStatus.FallbackUnavailable,
            handle,
            ownerId,
            gameplayTimeScale,
            "gf.timer.scheduler.unavailable",
            "No concrete timer scheduler is registered; fallback service cannot apply this command.");
    }

    /// <summary>Creates an invalid-handle result.</summary>
    public static TimerCommandResult InvalidHandle(TimerHandle handle)
    {
        return new TimerCommandResult(
            TimerCommandStatus.InvalidHandle,
            handle,
            ownerId: null,
            gameplayTimeScale: null,
            "gf.timer.handle.invalid",
            "Timer handle is invalid or unknown.");
    }

    /// <summary>Creates an invalid-owner result.</summary>
    public static TimerCommandResult InvalidOwner(string? rejectedOwnerId)
    {
        return new TimerCommandResult(
            TimerCommandStatus.InvalidOwner,
            handle: null,
            ownerId: null,
            gameplayTimeScale: null,
            "gf.timer.owner.invalid",
            "Timer owner id is invalid.",
            rejectedOwnerId);
    }

    /// <summary>Creates an invalid-time-scale result.</summary>
    public static TimerCommandResult InvalidTimeScale(double gameplayTimeScale)
    {
        return new TimerCommandResult(
            TimerCommandStatus.InvalidTimeScale,
            handle: null,
            ownerId: null,
            gameplayTimeScale: null,
            "gf.timer.time_scale.invalid",
            $"Gameplay time scale is invalid: {gameplayTimeScale}.");
    }

    private static void ValidateInvariants(TimerCommandStatus status, string? errorCode, string? rejectedOwnerId)
    {
        if (status == TimerCommandStatus.Applied)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Applied timer command results cannot include an error code.", nameof(errorCode));
            }

            if (!string.IsNullOrWhiteSpace(rejectedOwnerId))
            {
                throw new ArgumentException("Applied timer command results cannot include a rejected owner id.", nameof(rejectedOwnerId));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Unsuccessful timer command results require an error code.", nameof(errorCode));
        }

        if (status != TimerCommandStatus.InvalidOwner && !string.IsNullOrWhiteSpace(rejectedOwnerId))
        {
            throw new ArgumentException("Only invalid-owner timer command results can include a rejected owner id.", nameof(rejectedOwnerId));
        }
    }

    private static string? SanitizeDiagnosticValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        var sanitized = new string(trimmed.Select(character => char.IsControl(character) ? '?' : character).ToArray());
        return sanitized.Length <= 64 ? sanitized : sanitized[..64] + "...";
    }
}
