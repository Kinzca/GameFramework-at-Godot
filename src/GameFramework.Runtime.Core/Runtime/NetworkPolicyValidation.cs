namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Validates GF-NETWORK retry, timeout, cancellation, and release safety policy inputs.
/// </summary>
public static class NetworkPolicyValidation
{
    /// <summary>Maximum retry count allowed before a policy is considered unbounded for this framework slice.</summary>
    public const int MaximumRetryCount = 8;

    /// <summary>Maximum timeout allowed for one operation attempt.</summary>
    public static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(120);

    /// <summary>Validates a network retry policy.</summary>
    public static NetworkPolicyValidationReport Validate(
        NetworkRetryPolicy policy,
        VersionBuildMode buildMode = VersionBuildMode.Development)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Build mode must be defined.");
        }

        var issues = new List<NetworkPolicyIssue>();
        AddTimeoutIssues(issues, policy);
        AddRetryIssues(issues, policy);
        AddBackoffIssues(issues, policy);
        AddReleaseIssues(issues, policy, buildMode);

        return issues.Count == 0
            ? NetworkPolicyValidationReport.Valid("Network policy is valid.")
            : NetworkPolicyValidationReport.Invalid(issues, "Network policy contains blocking issues.");
    }

    private static void AddTimeoutIssues(List<NetworkPolicyIssue> issues, NetworkRetryPolicy policy)
    {
        if (policy.Timeout <= TimeSpan.Zero)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.timeout_invalid",
                nameof(NetworkRetryPolicy.Timeout),
                "> 00:00:00",
                policy.Timeout.ToString(),
                "Network operation timeout must be positive."));
            return;
        }

        if (policy.Timeout > MaximumTimeout)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.timeout_too_large",
                nameof(NetworkRetryPolicy.Timeout),
                "<= " + MaximumTimeout,
                policy.Timeout.ToString(),
                "Network operation timeout must stay bounded."));
        }
    }

    private static void AddRetryIssues(List<NetworkPolicyIssue> issues, NetworkRetryPolicy policy)
    {
        if (policy.MaxRetryCount < 0)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.retry_count_negative",
                nameof(NetworkRetryPolicy.MaxRetryCount),
                ">= 0",
                policy.MaxRetryCount.ToString(),
                "Network retry count cannot be negative."));
            return;
        }

        if (policy.MaxRetryCount > MaximumRetryCount)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.retry_count_unbounded",
                nameof(NetworkRetryPolicy.MaxRetryCount),
                "<= " + MaximumRetryCount,
                policy.MaxRetryCount.ToString(),
                "Network retry count must be bounded."));
        }
    }

    private static void AddBackoffIssues(List<NetworkPolicyIssue> issues, NetworkRetryPolicy policy)
    {
        if (policy.InitialDelay < TimeSpan.Zero)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.initial_delay_negative",
                nameof(NetworkRetryPolicy.InitialDelay),
                ">= 00:00:00",
                policy.InitialDelay.ToString(),
                "Network initial retry delay cannot be negative."));
        }

        if (policy.MaxDelay < TimeSpan.Zero)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.max_delay_negative",
                nameof(NetworkRetryPolicy.MaxDelay),
                ">= 00:00:00",
                policy.MaxDelay.ToString(),
                "Network maximum retry delay cannot be negative."));
        }

        if (!Enum.IsDefined(policy.BackoffKind) || policy.BackoffKind == NetworkBackoffKind.Unknown)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.backoff_kind_unknown",
                nameof(NetworkRetryPolicy.BackoffKind),
                "none|fixed|linear|exponential",
                policy.BackoffKind.ToString(),
                "Network backoff strategy must be declared."));
            return;
        }

        if (!policy.Enabled)
        {
            return;
        }

        if (policy.MaxRetryCount <= 0 || policy.BackoffKind == NetworkBackoffKind.None)
        {
            return;
        }

        if (policy.MaxDelay <= TimeSpan.Zero)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.backoff_unbounded",
                nameof(NetworkRetryPolicy.MaxDelay),
                "> 00:00:00",
                policy.MaxDelay.ToString(),
                "Retry backoff must declare a maximum delay."));
        }

        if (policy.MaxDelay > TimeSpan.Zero && policy.MaxDelay < policy.InitialDelay)
        {
            issues.Add(CreateIssue(
                "gf.network.policy.max_delay_below_initial",
                nameof(NetworkRetryPolicy.MaxDelay),
                ">= " + policy.InitialDelay,
                policy.MaxDelay.ToString(),
                "Retry maximum delay must not be below the initial delay."));
        }
    }

    private static void AddReleaseIssues(
        List<NetworkPolicyIssue> issues,
        NetworkRetryPolicy policy,
        VersionBuildMode buildMode)
    {
        if (buildMode != VersionBuildMode.Release)
        {
            return;
        }

        if (policy.AllowInsecureCertificateBypass)
        {
            issues.Add(CreateCriticalIssue(
                "gf.network.policy.release_insecure_certificate_bypass",
                nameof(NetworkRetryPolicy.AllowInsecureCertificateBypass),
                "false",
                "true",
                "Release builds cannot bypass certificate validation."));
        }

        if (policy.AllowEndpointEditing)
        {
            issues.Add(CreateCriticalIssue(
                "gf.network.policy.release_endpoint_editing",
                nameof(NetworkRetryPolicy.AllowEndpointEditing),
                "false",
                "true",
                "Release builds cannot allow arbitrary endpoint editing."));
        }

        if (policy.AllowSecretDiagnosticContext)
        {
            issues.Add(CreateCriticalIssue(
                "gf.network.policy.release_secret_diagnostics",
                nameof(NetworkRetryPolicy.AllowSecretDiagnosticContext),
                "false",
                "true",
                "Release builds cannot allow secret-bearing diagnostic contexts."));
        }
    }

    private static NetworkPolicyIssue CreateIssue(
        string code,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        string message)
    {
        return new NetworkPolicyIssue(
            code,
            NetworkPolicyIssueSeverity.Error,
            fieldName,
            expectedValue,
            actualValue,
            message);
    }

    private static NetworkPolicyIssue CreateCriticalIssue(
        string code,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        string message)
    {
        return new NetworkPolicyIssue(
            code,
            NetworkPolicyIssueSeverity.Critical,
            fieldName,
            expectedValue,
            actualValue,
            message);
    }
}
