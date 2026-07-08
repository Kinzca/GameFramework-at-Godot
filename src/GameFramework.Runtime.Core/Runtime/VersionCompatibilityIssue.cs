namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain issue emitted by a GF-VERSION compatibility check.
/// </summary>
public sealed record VersionCompatibilityIssue
{
    /// <summary>Creates a version compatibility issue.</summary>
    public VersionCompatibilityIssue(
        string code,
        VersionCompatibilitySeverity severity,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        VersionCompatibilityImpact impact,
        string message)
    {
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), "Compatibility issue severity must be defined.");
        }

        if (!Enum.IsDefined(impact))
        {
            throw new ArgumentOutOfRangeException(nameof(impact), "Compatibility issue impact must be defined.");
        }

        Code = RequirePlainValue(code, nameof(code));
        Severity = severity;
        FieldName = RequirePlainValue(fieldName, nameof(fieldName));
        ExpectedValue = NormalizeOptional(expectedValue);
        ActualValue = NormalizeOptional(actualValue);
        Impact = impact;
        Message = RequirePlainValue(message, nameof(message));
    }

    /// <summary>Gets the stable lowercase dotted issue code.</summary>
    public string Code { get; }

    /// <summary>Gets the issue severity.</summary>
    public VersionCompatibilitySeverity Severity { get; }

    /// <summary>Gets the affected field name.</summary>
    public string FieldName { get; }

    /// <summary>Gets the expected value, when applicable.</summary>
    public string? ExpectedValue { get; }

    /// <summary>Gets the actual value, when applicable.</summary>
    public string? ActualValue { get; }

    /// <summary>Gets the boot or release impact.</summary>
    public VersionCompatibilityImpact Impact { get; }

    /// <summary>Gets the human-readable issue message.</summary>
    public string Message { get; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
