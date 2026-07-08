using GameFrameworkAtGodot.Core;

internal static class NetworkReleaseSafetyPolicyTests
{
    public static void ReleaseSafetyAllowsSafeBoundedPolicyAndDiagnostics()
    {
        var report = NetworkReleaseSafetyPolicy.Check(
            NetworkRetryPolicy.Default,
            new Dictionary<string, string?>
            {
                ["endpoint_id"] = "endpoint.release.production",
                ["operation"] = "request",
                ["status"] = "policy_checked"
            },
            VersionBuildMode.Release);

        TestAssert.Equal(NetworkReleaseSafetyStatus.Allowed, report.Status);
        TestAssert.True(report.Succeeded, "Bounded policy and safe diagnostics should pass release safety.");
        TestAssert.Equal(NetworkPolicyValidationStatus.Valid, report.Validation.Status);
        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Clear, report.Redaction.Status);
        TestAssert.Equal(0, report.Issues.Count);
    }

    public static void ReleaseSafetyBlocksUnsafeOptionsAndSecretDiagnostics()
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
        var report = NetworkReleaseSafetyPolicy.Check(
            unsafePolicy,
            new Dictionary<string, string?>
            {
                ["Authorization"] = "Bearer should-not-leak",
                ["endpoint_url"] = "https://api.example.test/login?token=secret"
            },
            VersionBuildMode.Release);
        var issueCodes = report.Issues.Select(issue => issue.Code).ToHashSet(StringComparer.Ordinal);
        var combined = string.Join("\n", report.Redaction.SanitizedContext.Values.Concat(report.Issues.Select(issue => issue.ActualValue ?? string.Empty)));

        TestAssert.Equal(NetworkReleaseSafetyStatus.Blocked, report.Status);
        TestAssert.True(!report.Succeeded, "Release safety should block unsafe policy or secret diagnostics.");
        TestAssert.Equal(NetworkPolicyValidationStatus.Invalid, report.Validation.Status);
        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Rejected, report.Redaction.Status);
        TestAssert.True(issueCodes.Contains("gf.network.policy.release_insecure_certificate_bypass"), "Release safety should include certificate bypass issue.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.release_endpoint_editing"), "Release safety should include endpoint editing issue.");
        TestAssert.True(issueCodes.Contains("gf.network.policy.release_secret_diagnostics"), "Release safety should include secret diagnostic option issue.");
        TestAssert.True(issueCodes.Contains("gf.network.diagnostics.sensitive_key_redacted"), "Release safety should include sensitive key redaction issue.");
        TestAssert.True(issueCodes.Contains("gf.network.diagnostics.sensitive_value_redacted"), "Release safety should include sensitive value redaction issue.");
        TestAssert.True(!combined.Contains("should-not-leak", StringComparison.Ordinal), "Release safety report must not leak bearer tokens.");
        TestAssert.True(!combined.Contains("https://api.example.test", StringComparison.Ordinal), "Release safety report must not leak raw endpoint values.");
    }

    public static void DevelopmentSafetyRedactsButDoesNotBlockSecretDiagnostics()
    {
        var report = NetworkReleaseSafetyPolicy.Check(
            NetworkRetryPolicy.Default,
            new Dictionary<string, string?>
            {
                ["Authorization"] = "Bearer should-not-leak",
                ["local_path"] = "/Users/chengyibo/private/token.txt"
            },
            VersionBuildMode.Development);

        TestAssert.Equal(NetworkReleaseSafetyStatus.Allowed, report.Status);
        TestAssert.True(report.Succeeded, "Development diagnostics should be redacted without blocking bounded policy.");
        TestAssert.Equal(NetworkPolicyValidationStatus.Valid, report.Validation.Status);
        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Redacted, report.Redaction.Status);
        TestAssert.Equal("[redacted]", report.Redaction.SanitizedContext["Authorization"]);
        TestAssert.Equal("[redacted]", report.Redaction.SanitizedContext["local_path"]);
    }
}
