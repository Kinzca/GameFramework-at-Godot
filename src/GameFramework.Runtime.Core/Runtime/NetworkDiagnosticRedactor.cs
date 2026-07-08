namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Sanitizes GF-NETWORK diagnostic contexts before they can be emitted.
/// </summary>
public static class NetworkDiagnosticRedactor
{
    private const string Redacted = VersionBuildInfoSanitizer.Redacted;

    /// <summary>
    /// Sanitizes a diagnostic context and optionally rejects contexts that contained sensitive data.
    /// </summary>
    public static NetworkDiagnosticRedactionReport Redact(
        IReadOnlyDictionary<string, string?> context,
        bool rejectSensitiveContext = false)
    {
        ArgumentNullException.ThrowIfNull(context);

        var sanitized = new Dictionary<string, string>(StringComparer.Ordinal);
        var issues = new List<NetworkPolicyIssue>();
        foreach (var pair in context)
        {
            var key = NormalizeKey(pair.Key);
            if (string.IsNullOrWhiteSpace(key))
            {
                issues.Add(CreateIssue(
                    "gf.network.diagnostics.key_empty",
                    "diagnostic_context.key",
                    "non_empty",
                    string.Empty,
                    "Diagnostic context keys must be non-empty."));
                continue;
            }

            var value = pair.Value?.Trim() ?? string.Empty;
            if (IsSensitiveKey(key))
            {
                sanitized[key] = Redacted;
                issues.Add(CreateIssue(
                    "gf.network.diagnostics.sensitive_key_redacted",
                    key,
                    "non_secret",
                    "sensitive_key",
                    "Sensitive network diagnostic key was redacted."));
                continue;
            }

            if (IsUnsafeValue(value))
            {
                sanitized[key] = Redacted;
                issues.Add(CreateIssue(
                    "gf.network.diagnostics.sensitive_value_redacted",
                    key,
                    "safe_value",
                    Redacted,
                    "Sensitive network diagnostic value was redacted."));
                continue;
            }

            sanitized[key] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(value);
        }

        var status = issues.Count == 0
            ? NetworkDiagnosticRedactionStatus.Clear
            : rejectSensitiveContext
                ? NetworkDiagnosticRedactionStatus.Rejected
                : NetworkDiagnosticRedactionStatus.Redacted;
        return new NetworkDiagnosticRedactionReport(status, sanitized, issues);
    }

    private static string NormalizeKey(string? key)
    {
        return string.IsNullOrWhiteSpace(key) ? string.Empty : key.Trim();
    }

    private static bool IsSensitiveKey(string key)
    {
        return VersionBuildInfoSanitizer.LooksLikeSecretKey(key) ||
            ContainsAny(
                key,
                "auth",
                "account_id",
                "accountid",
                "player_account",
                "raw_body",
                "request_body",
                "response_body",
                "body",
                "payload",
                "signing",
                "platform_secret",
                "session");
    }

    private static bool IsUnsafeValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return VersionBuildInfoSanitizer.LooksLikeUnsafeLocalPath(value) ||
            VersionBuildInfoSanitizer.LooksLikeSecretValue(value) ||
            LooksLikeRawEndpoint(value) ||
            ContainsAny(
                value,
                "authorization:",
                "cookie:",
                "set-cookie:",
                "client_secret",
                "platform_secret",
                "signing_key",
                "account_id=");
    }

    private static bool LooksLikeRawEndpoint(string value)
    {
        return value.Contains("://", StringComparison.Ordinal) ||
            value.Contains("?token=", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("&token=", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("?access_token=", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("&access_token=", StringComparison.OrdinalIgnoreCase);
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

    private static bool ContainsAny(string value, params string[] fragments)
    {
        return fragments.Any(fragment => value.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }
}
