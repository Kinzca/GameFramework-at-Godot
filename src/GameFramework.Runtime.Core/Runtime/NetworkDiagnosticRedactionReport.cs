namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Sanitized diagnostic context produced by GF-NETWORK before diagnostics leave the boundary.
/// </summary>
public sealed record NetworkDiagnosticRedactionReport
{
    /// <summary>Creates a diagnostic redaction report.</summary>
    public NetworkDiagnosticRedactionReport(
        NetworkDiagnosticRedactionStatus status,
        IReadOnlyDictionary<string, string> sanitizedContext,
        IReadOnlyList<NetworkPolicyIssue> issues)
    {
        if (!Enum.IsDefined(status) || status == NetworkDiagnosticRedactionStatus.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Network diagnostic redaction status must be concrete.");
        }

        ArgumentNullException.ThrowIfNull(sanitizedContext);
        ArgumentNullException.ThrowIfNull(issues);

        Status = status;
        SanitizedContext = new Dictionary<string, string>(sanitizedContext, StringComparer.Ordinal);
        Issues = issues.ToArray();
    }

    /// <summary>Gets whether diagnostics may continue after sanitization.</summary>
    public bool Succeeded => Status is NetworkDiagnosticRedactionStatus.Clear or NetworkDiagnosticRedactionStatus.Redacted;

    /// <summary>Gets the redaction status.</summary>
    public NetworkDiagnosticRedactionStatus Status { get; }

    /// <summary>Gets the sanitized context safe for diagnostics.</summary>
    public IReadOnlyDictionary<string, string> SanitizedContext { get; }

    /// <summary>Gets redaction issues emitted while sanitizing the context.</summary>
    public IReadOnlyList<NetworkPolicyIssue> Issues { get; }
}
