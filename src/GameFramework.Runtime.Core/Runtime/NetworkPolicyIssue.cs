namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable issue emitted by GF-NETWORK policy and diagnostic checks.
/// </summary>
public sealed record NetworkPolicyIssue
{
    /// <summary>Creates a network policy issue.</summary>
    public NetworkPolicyIssue(
        string code,
        NetworkPolicyIssueSeverity severity,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        string message)
    {
        if (!Enum.IsDefined(severity) || severity == NetworkPolicyIssueSeverity.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(severity), "Network policy issue severity must be concrete.");
        }

        Code = VersionBuildInfoSanitizer.SanitizeDiagnosticCode(
            code,
            "gf.network.policy.issue_invalid");
        Severity = severity;
        FieldName = SanitizePlainValue(fieldName, nameof(fieldName));
        ExpectedValue = SanitizeOptional(expectedValue);
        ActualValue = SanitizeOptional(actualValue);
        Message = SanitizePlainValue(message, nameof(message));
    }

    /// <summary>Gets the stable lowercase dotted issue code.</summary>
    public string Code { get; }

    /// <summary>Gets the issue severity.</summary>
    public NetworkPolicyIssueSeverity Severity { get; }

    /// <summary>Gets the affected field name.</summary>
    public string FieldName { get; }

    /// <summary>Gets the expected value, when applicable.</summary>
    public string? ExpectedValue { get; }

    /// <summary>Gets the actual value, when applicable.</summary>
    public string? ActualValue { get; }

    /// <summary>Gets the human-readable issue message.</summary>
    public string Message { get; }

    private static string SanitizePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return VersionBuildInfoSanitizer.SanitizeDiagnosticValue(value);
    }

    private static string? SanitizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return VersionBuildInfoSanitizer.SanitizeDiagnosticValue(value);
    }
}
