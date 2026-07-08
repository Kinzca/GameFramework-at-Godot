namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default Loading UI observability policy used by the runtime driver and QA evidence.
/// </summary>
public sealed record DefaultLoadingUiObservabilityOptions
{
    /// <summary>Default minimum Loading UI visible duration.</summary>
    public static readonly TimeSpan DefaultMinimumVisibleDuration = TimeSpan.FromMilliseconds(750);

    /// <summary>Default startup experience budget for the minimum visible duration.</summary>
    public static readonly TimeSpan DefaultMaximumVisibleDuration = TimeSpan.FromMilliseconds(1000);

    /// <summary>Creates a validated Loading UI observability policy.</summary>
    public DefaultLoadingUiObservabilityOptions(
        TimeSpan? minimumVisibleDuration = null,
        string? acceptedRiskReason = null,
        string? extendedDurationReason = null)
    {
        var duration = minimumVisibleDuration ?? DefaultMinimumVisibleDuration;
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumVisibleDuration), "Loading UI minimum visible duration cannot be negative.");
        }

        AcceptedRiskReason = CleanOptionalReason(acceptedRiskReason);
        ExtendedDurationReason = CleanOptionalReason(extendedDurationReason);
        if (duration == TimeSpan.Zero && AcceptedRiskReason.Length == 0)
        {
            throw new ArgumentException(
                "A zero Loading UI visible duration is allowed only with an accepted-risk reason.",
                nameof(acceptedRiskReason));
        }

        if (duration > DefaultMaximumVisibleDuration && ExtendedDurationReason.Length == 0)
        {
            throw new ArgumentException(
                "Loading UI visible duration above the default startup budget requires an explicit justification.",
                nameof(extendedDurationReason));
        }

        MinimumVisibleDuration = duration;
    }

    /// <summary>Gets the minimum duration that Loading UI should remain observable.</summary>
    public TimeSpan MinimumVisibleDuration { get; }

    /// <summary>Gets the accepted-risk reason when the visible duration is intentionally disabled.</summary>
    public string AcceptedRiskReason { get; }

    /// <summary>Gets the justification when the visible duration exceeds the default startup budget.</summary>
    public string ExtendedDurationReason { get; }

    /// <summary>Gets whether this policy intentionally disables the visible delay.</summary>
    public bool IsAcceptedRiskDisabled => MinimumVisibleDuration == TimeSpan.Zero;

    private static string CleanOptionalReason(string? reason)
    {
        return string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim();
    }
}
