using GameFrameworkAtGodot.Core;

internal static class NetworkPolicyValidationTests
{
    public static void DefaultPoliciesValidateAndBoundaryStatusesAreDeterministic()
    {
        var defaultReport = NetworkPolicyValidation.Validate(NetworkRetryPolicy.Default, VersionBuildMode.Release);
        var disabledReport = NetworkPolicyValidation.Validate(NetworkRetryPolicy.Disabled, VersionBuildMode.Release);
        var allowed = NetworkOperationBoundaryResult.Allowed();
        var policyDisabled = NetworkOperationBoundaryResult.PolicyDisabled();
        var cancelledBeforeStart = NetworkOperationBoundaryResult.Cancelled(operationStarted: false, attemptCount: 0);
        var cancelledDuringOperation = NetworkOperationBoundaryResult.Cancelled(operationStarted: true, attemptCount: 1);
        var timedOut = NetworkOperationBoundaryResult.TimedOut(attemptCount: 1);
        var retryExhausted = NetworkOperationBoundaryResult.RetryExhausted(attemptCount: 3);

        TestAssert.Equal(NetworkPolicyValidationStatus.Valid, defaultReport.Status);
        TestAssert.True(defaultReport.Succeeded, "Default policy should be bounded and release-safe.");
        TestAssert.Equal(NetworkPolicyValidationStatus.Valid, disabledReport.Status);
        TestAssert.Equal(NetworkOperationBoundaryStatus.Allowed, allowed.Status);
        TestAssert.True(allowed.Succeeded, "Allowed boundary result should be successful.");
        TestAssert.Equal(NetworkOperationBoundaryStatus.PolicyDisabled, policyDisabled.Status);
        TestAssert.Equal(NetworkOperationBoundaryStatus.CancelledBeforeStart, cancelledBeforeStart.Status);
        TestAssert.Equal(NetworkOperationBoundaryStatus.CancelledDuringOperation, cancelledDuringOperation.Status);
        TestAssert.Equal(NetworkOperationBoundaryStatus.TimedOut, timedOut.Status);
        TestAssert.Equal(NetworkOperationBoundaryStatus.RetryExhausted, retryExhausted.Status);
        TestAssert.Equal("gf.network.operation.cancelled_before_start", cancelledBeforeStart.DiagnosticCode);
        TestAssert.Equal("gf.network.operation.cancelled_during_operation", cancelledDuringOperation.DiagnosticCode);
        TestAssert.Equal("gf.network.operation.timeout", timedOut.DiagnosticCode);
        TestAssert.Equal("gf.network.operation.retry_exhausted", retryExhausted.DiagnosticCode);
        TestAssert.Throws<ArgumentOutOfRangeException>(() => NetworkOperationBoundaryResult.RetryExhausted(attemptCount: -1));
    }

    public static void PolicyValidationRejectsInvalidTimeoutRetryAndBackoffValues()
    {
        var invalid = new NetworkRetryPolicy(
            enabled: true,
            maxRetryCount: -1,
            timeout: TimeSpan.Zero,
            initialDelay: TimeSpan.FromMilliseconds(-1),
            maxDelay: TimeSpan.FromMilliseconds(-2),
            backoffKind: NetworkBackoffKind.Unknown);
        var unbounded = new NetworkRetryPolicy(
            enabled: true,
            maxRetryCount: NetworkPolicyValidation.MaximumRetryCount + 1,
            timeout: NetworkPolicyValidation.MaximumTimeout + TimeSpan.FromSeconds(1),
            initialDelay: TimeSpan.FromSeconds(2),
            maxDelay: TimeSpan.Zero,
            backoffKind: NetworkBackoffKind.Exponential);
        var invertedDelay = new NetworkRetryPolicy(
            enabled: true,
            maxRetryCount: 1,
            timeout: TimeSpan.FromSeconds(5),
            initialDelay: TimeSpan.FromSeconds(2),
            maxDelay: TimeSpan.FromSeconds(1),
            backoffKind: NetworkBackoffKind.Linear);
        var disabledWithNegativeDelay = new NetworkRetryPolicy(
            enabled: false,
            maxRetryCount: 0,
            timeout: TimeSpan.FromSeconds(5),
            initialDelay: TimeSpan.FromMilliseconds(-1),
            maxDelay: TimeSpan.FromMilliseconds(-2),
            backoffKind: NetworkBackoffKind.None);

        var invalidReport = NetworkPolicyValidation.Validate(invalid);
        var unboundedReport = NetworkPolicyValidation.Validate(unbounded);
        var invertedReport = NetworkPolicyValidation.Validate(invertedDelay);
        var disabledReport = NetworkPolicyValidation.Validate(disabledWithNegativeDelay);
        var issueCodes = invalidReport.Issues
            .Concat(unboundedReport.Issues)
            .Concat(invertedReport.Issues)
            .Concat(disabledReport.Issues)
            .Select(issue => issue.Code)
            .ToHashSet(StringComparer.Ordinal);

        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, invalidReport.Status);
        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, unboundedReport.Status);
        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, invertedReport.Status);
        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, disabledReport.Status);
        TestAssert.True(issueCodes.Contains("gf.network.policy.timeout_invalid"), "Invalid timeout should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.retry_count_negative"), "Negative retry count should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.initial_delay_negative"), "Negative initial delay should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.max_delay_negative"), "Negative maximum delay should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.backoff_kind_unknown"), "Unknown backoff should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.timeout_too_large"), "Excessive timeout should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.retry_count_unbounded"), "Unbounded retry count should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.backoff_unbounded"), "Missing maximum delay should be reported.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.max_delay_below_initial"), "Inverted retry delays should be reported.");
    }

    public static void ReleasePolicyRejectsUnsafeNetworkOptions()
    {
        var unsafePolicy = new NetworkRetryPolicy(
            enabled: true,
            maxRetryCount: 1,
            timeout: TimeSpan.FromSeconds(5),
            initialDelay: TimeSpan.FromMilliseconds(100),
            maxDelay: TimeSpan.FromSeconds(1),
            backoffKind: NetworkBackoffKind.Fixed,
            allowInsecureCertificateBypass: true,
            allowEndpointEditing: true,
            allowSecretDiagnosticContext: true);
        var developmentReport = NetworkPolicyValidation.Validate(unsafePolicy, VersionBuildMode.Development);
        var releaseReport = NetworkPolicyValidation.Validate(unsafePolicy, VersionBuildMode.Release);
        var releaseIssueCodes = releaseReport.Issues.Select(issue => issue.Code).ToArray();

        TestAssert.Equal(NetworkPolicyValidationStatus.Valid, developmentReport.Status);
        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, releaseReport.Status);
        TestAssert.True(releaseIssueCodes.Contains("gf.network.policy.release_insecure_certificate_bypass", StringComparer.Ordinal), "Release should block certificate bypass.");
        TestAssert.True(releaseIssueCodes.Contains("gf.network.policy.release_endpoint_editing", StringComparer.Ordinal), "Release should block arbitrary endpoint editing.");
        TestAssert.True(releaseIssueCodes.Contains("gf.network.policy.release_secret_diagnostics", StringComparer.Ordinal), "Release should block secret diagnostics.");
        TestAssert.True(
            releaseReport.Issues.All(issue => issue.Severity == NetworkPolicyIssueSeverity.Critical),
            "Release safety option issues should be critical.");
    }
}
