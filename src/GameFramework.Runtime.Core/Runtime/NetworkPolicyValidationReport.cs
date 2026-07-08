namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result of validating a GF-NETWORK policy.
/// </summary>
public sealed record NetworkPolicyValidationReport
{
    private NetworkPolicyValidationReport(
        NetworkPolicyValidationStatus status,
        IReadOnlyList<NetworkPolicyIssue> issues,
        string message)
    {
        if (!Enum.IsDefined(status) || status == NetworkPolicyValidationStatus.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Network policy validation status must be concrete.");
        }

        ArgumentNullException.ThrowIfNull(issues);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        Issues = issues.ToArray();
        Message = message.Trim();
    }

    /// <summary>Gets whether the policy passed validation.</summary>
    public bool Succeeded => Status == NetworkPolicyValidationStatus.Valid;

    /// <summary>Gets the validation status.</summary>
    public NetworkPolicyValidationStatus Status { get; }

    /// <summary>Gets stable policy issues.</summary>
    public IReadOnlyList<NetworkPolicyIssue> Issues { get; }

    /// <summary>Gets a human-readable validation message.</summary>
    public string Message { get; }

    /// <summary>Creates a valid report.</summary>
    public static NetworkPolicyValidationReport Valid(string message)
    {
        return new NetworkPolicyValidationReport(
            NetworkPolicyValidationStatus.Valid,
            Array.Empty<NetworkPolicyIssue>(),
            message);
    }

    /// <summary>Creates an invalid report.</summary>
    public static NetworkPolicyValidationReport Invalid(
        IReadOnlyList<NetworkPolicyIssue> issues,
        string message)
    {
        ArgumentNullException.ThrowIfNull(issues);
        if (issues.Count == 0)
        {
            throw new ArgumentException("Invalid network policy reports require at least one issue.", nameof(issues));
        }

        return new NetworkPolicyValidationReport(
            NetworkPolicyValidationStatus.Invalid,
            issues,
            message);
    }
}
