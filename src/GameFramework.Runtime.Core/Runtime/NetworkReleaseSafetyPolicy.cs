namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Release safety gate for GF-NETWORK policies and diagnostics.
/// </summary>
public static class NetworkReleaseSafetyPolicy
{
    /// <summary>
    /// Checks whether a network policy and diagnostic context are safe for the specified build mode.
    /// </summary>
    public static NetworkReleaseSafetyReport Check(
        NetworkRetryPolicy policy,
        IReadOnlyDictionary<string, string?>? diagnosticContext,
        VersionBuildMode buildMode)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Build mode must be defined.");
        }

        var validation = NetworkPolicyValidation.Validate(policy, buildMode);
        var redaction = NetworkDiagnosticRedactor.Redact(
            diagnosticContext ?? new Dictionary<string, string?>(StringComparer.Ordinal),
            rejectSensitiveContext: buildMode == VersionBuildMode.Release);
        var issues = validation.Issues.Concat(redaction.Issues).ToArray();
        var status = validation.Succeeded && redaction.Status != NetworkDiagnosticRedactionStatus.Rejected
            ? NetworkReleaseSafetyStatus.Allowed
            : NetworkReleaseSafetyStatus.Blocked;

        return new NetworkReleaseSafetyReport(
            status,
            buildMode,
            validation,
            redaction,
            issues);
    }
}
