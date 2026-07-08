namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation report for a generated configuration snapshot.
/// </summary>
public sealed record ConfigValidationReport
{
    /// <summary>Creates a generated configuration validation report.</summary>
    public ConfigValidationReport(IReadOnlyList<ConfigValidationIssue>? issues = null)
    {
        var copy = issues is null || issues.Count == 0
            ? Array.Empty<ConfigValidationIssue>()
            : issues.ToArray();
        if (copy.Any(issue => issue is null))
        {
            throw new ArgumentException("Config validation reports cannot contain null issues.", nameof(issues));
        }

        Issues = Array.AsReadOnly(copy);
    }

    /// <summary>Gets whether the report contains no error-level validation issues.</summary>
    public bool Succeeded => Issues.All(issue => issue.Severity != ConfigValidationSeverity.Error);

    /// <summary>Gets validation issues in deterministic order.</summary>
    public IReadOnlyList<ConfigValidationIssue> Issues { get; }

    /// <summary>Gets the first issue when validation produced any output.</summary>
    public ConfigValidationIssue? FirstIssue => Issues.Count == 0 ? null : Issues[0];

    /// <summary>Creates a successful empty validation report.</summary>
    public static ConfigValidationReport Success()
    {
        return new ConfigValidationReport();
    }

    /// <summary>Creates a failed validation report with one error-level issue.</summary>
    public static ConfigValidationReport Failure(ConfigValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.Severity != ConfigValidationSeverity.Error)
        {
            throw new ArgumentException("Failed config validation reports require an error-level issue.", nameof(issue));
        }

        return new ConfigValidationReport(Array.AsReadOnly([issue]));
    }
}
