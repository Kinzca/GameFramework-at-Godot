namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by a GF-VERSION compatibility check.
/// </summary>
public sealed record VersionCompatibilityResult
{
    /// <summary>Creates a version compatibility result.</summary>
    public VersionCompatibilityResult(
        VersionCompatibilityStatus status,
        IReadOnlyList<VersionCompatibilityIssue>? issues,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Compatibility status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var normalizedIssues = issues is null || issues.Count == 0
            ? Array.Empty<VersionCompatibilityIssue>()
            : issues.ToArray();

        ValidateInvariants(status, normalizedIssues);

        Status = status;
        Issues = Array.AsReadOnly(normalizedIssues);
        Message = message.Trim();
    }

    /// <summary>Gets whether the result allows the checked boundary to proceed.</summary>
    public bool Succeeded => Status is VersionCompatibilityStatus.Compatible or VersionCompatibilityStatus.CompatibleWithWarnings;

    /// <summary>Gets the compatibility status.</summary>
    public VersionCompatibilityStatus Status { get; }

    /// <summary>Gets stable compatibility issues.</summary>
    public IReadOnlyList<VersionCompatibilityIssue> Issues { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a compatible result with no issues.</summary>
    public static VersionCompatibilityResult Compatible(string message = "Version compatibility check passed.")
    {
        return new VersionCompatibilityResult(VersionCompatibilityStatus.Compatible, [], message);
    }

    /// <summary>Creates a result from the supplied issue list.</summary>
    public static VersionCompatibilityResult FromIssues(
        IReadOnlyList<VersionCompatibilityIssue> issues,
        string message)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var status = issues.Any(IsBlockingIssue)
            ? VersionCompatibilityStatus.Incompatible
            : issues.Count == 0
                ? VersionCompatibilityStatus.Compatible
                : VersionCompatibilityStatus.CompatibleWithWarnings;

        return new VersionCompatibilityResult(status, issues, message);
    }

    private static bool IsBlockingIssue(VersionCompatibilityIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.Severity is VersionCompatibilitySeverity.Error or VersionCompatibilitySeverity.Critical ||
               issue.Impact is VersionCompatibilityImpact.BlocksCoreBoot
                   or VersionCompatibilityImpact.BlocksResourceActivation
                   or VersionCompatibilityImpact.BlocksEndpointActivation
                   or VersionCompatibilityImpact.BlocksReleaseValidation;
    }

    private static void ValidateInvariants(
        VersionCompatibilityStatus status,
        IReadOnlyList<VersionCompatibilityIssue> issues)
    {
        if (issues.Any(issue => issue is null))
        {
            throw new ArgumentException("Version compatibility results cannot include null issues.", nameof(issues));
        }

        var hasBlockingIssue = issues.Any(IsBlockingIssue);

        if (status == VersionCompatibilityStatus.Compatible && issues.Count > 0)
        {
            throw new ArgumentException("Compatible version results cannot include issues.", nameof(issues));
        }

        if (status == VersionCompatibilityStatus.CompatibleWithWarnings)
        {
            if (issues.Count == 0)
            {
                throw new ArgumentException("Warning version results must include at least one issue.", nameof(issues));
            }

            if (hasBlockingIssue)
            {
                throw new ArgumentException("Warning version results cannot include blocking issues.", nameof(issues));
            }
        }

        if (status == VersionCompatibilityStatus.Incompatible && issues.Count == 0)
        {
            throw new ArgumentException("Incompatible version results must include at least one issue.", nameof(issues));
        }

        if (status == VersionCompatibilityStatus.Incompatible && !hasBlockingIssue)
        {
            throw new ArgumentException("Incompatible version results must include at least one blocking issue.", nameof(issues));
        }
    }
}
