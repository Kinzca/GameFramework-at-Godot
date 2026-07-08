using GameFrameworkAtGodot.Core;

internal static class NetworkDiagnosticRedactionTests
{
    public static void RedactorRedactsSensitiveKeysAndUnsafeValues()
    {
        var report = NetworkDiagnosticRedactor.Redact(new Dictionary<string, string?>
        {
            ["endpoint_id"] = "endpoint.release.production",
            ["Authorization"] = "Bearer should-not-leak",
            ["Cookie"] = "session=should-not-leak",
            ["raw_body"] = "{\"token\":\"should-not-leak\"}",
            ["account_id"] = "account-123",
            ["local_path"] = "/Users/chengyibo/private/token.txt",
            ["unsafe_endpoint"] = "https://api.example.test/login?token=secret",
            ["raw_endpoint"] = "https://api.example.test/login",
            ["safe_detail"] = "policy blocked before transport"
        });

        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Redacted, report.Status);
        TestAssert.True(report.Succeeded, "Redacted diagnostic contexts should remain usable outside release rejection mode.");
        TestAssert.Equal("endpoint.release.production", report.SanitizedContext["endpoint_id"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["Authorization"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["Cookie"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["raw_body"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["account_id"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["local_path"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["unsafe_endpoint"]);
        TestAssert.Equal("[redacted]", report.SanitizedContext["raw_endpoint"]);
        TestAssert.Equal("policy blocked before transport", report.SanitizedContext["safe_detail"]);

        var combined = string.Join("\n", report.SanitizedContext.Values.Concat(report.Issues.Select(issue => issue.ActualValue ?? string.Empty)));
        TestAssert.True(!combined.Contains("should-not-leak", StringComparison.Ordinal), "Redacted diagnostics must not leak secrets.");
        TestAssert.True(!combined.Contains("/Users/chengyibo", StringComparison.Ordinal), "Redacted diagnostics must not leak local paths.");
        TestAssert.True(!combined.Contains("https://api.example.test", StringComparison.Ordinal), "Redacted diagnostics must not leak raw endpoints.");
        TestAssert.True(
            report.Issues.Any(issue => issue.Code == "gf.network.diagnostics.sensitive_key_redacted"),
            "Sensitive diagnostic keys should produce stable issue codes.");
        TestAssert.True(
            report.Issues.Any(issue => issue.Code == "gf.network.diagnostics.sensitive_value_redacted"),
            "Sensitive diagnostic values should produce stable issue codes.");
    }

    public static void RedactorCanRejectSecretBearingDiagnosticContexts()
    {
        var rejected = NetworkDiagnosticRedactor.Redact(
            new Dictionary<string, string?>
            {
                ["Authorization"] = "Bearer should-not-leak"
            },
            rejectSensitiveContext: true);
        var clear = NetworkDiagnosticRedactor.Redact(
            new Dictionary<string, string?>
            {
                ["endpoint_id"] = "endpoint.release.production",
                ["operation"] = "request"
            },
            rejectSensitiveContext: true);

        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Rejected, rejected.Status);
        TestAssert.True(!rejected.Succeeded, "Release rejection mode should reject secret-bearing contexts.");
        TestAssert.Equal("[redacted]", rejected.SanitizedContext["Authorization"]);
        TestAssert.Equal(NetworkDiagnosticRedactionStatus.Clear, clear.Status);
        TestAssert.True(clear.Succeeded, "Safe contexts should pass release rejection mode.");
        TestAssert.Equal(0, clear.Issues.Count);
    }

    public static void RedactionIssuesRemainStableAndSanitized()
    {
        var report = NetworkDiagnosticRedactor.Redact(new Dictionary<string, string?>
        {
            ["raw_body"] = "token=should-not-leak",
            ["path"] = "/Users/chengyibo/private/token.txt",
            ["raw_endpoint"] = "https://api.example.test/login"
        });

        foreach (var issue in report.Issues)
        {
            TestAssert.True(issue.Code.StartsWith("gf.network.", StringComparison.Ordinal), "Network redaction issue codes should be stable.");
            TestAssert.True(!string.IsNullOrWhiteSpace(issue.FieldName), "Redaction issues should keep a diagnostic field name.");
            TestAssert.True(!issue.Message.Contains("should-not-leak", StringComparison.Ordinal), "Redaction issue messages should not contain secret payloads.");
            TestAssert.True(issue.ActualValue is null || issue.ActualValue == "[redacted]" || issue.ActualValue == "sensitive_key", "Redaction issue actual values should be sanitized.");
        }
    }
}
