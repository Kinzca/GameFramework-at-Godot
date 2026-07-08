namespace GameFrameworkAtGodot.Core;

internal static class VersionBuildInfoSanitizer
{
    public const string Redacted = "[redacted]";

    public static string SanitizeDiagnosticValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return LooksLikeUnsafeLocalPath(trimmed) || LooksLikeSecretValue(trimmed)
            ? Redacted
            : trimmed;
    }

    public static string SanitizeDiagnosticCode(string? code, string fallbackCode)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return fallbackCode;
        }

        var trimmed = code.Trim();
        return IsStableDiagnosticCode(trimmed) ? trimmed : fallbackCode;
    }

    public static IReadOnlyDictionary<string, string> SanitizeContext(IReadOnlyDictionary<string, string> context)
    {
        var sanitized = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in context)
        {
            sanitized[pair.Key] = SanitizeDiagnosticValue(pair.Value);
        }

        return sanitized;
    }

    public static bool LooksLikeSecretKey(string key)
    {
        return ContainsAny(
            key,
            "token",
            "secret",
            "password",
            "credential",
            "cookie",
            "authorization",
            "api_key",
            "apikey",
            "signing_key",
            "private_key");
    }

    public static bool LooksLikeSecretValue(string value)
    {
        return ContainsAny(
            value,
            "bearer ",
            "begin private key",
            "ghp_",
            "github_pat_",
            "sk-",
            "akia",
            "xoxb-",
            "token=",
            "access_token",
            "refresh_token",
            "id_token");
    }

    public static bool LooksLikeUnsafeLocalPath(string value)
    {
        var trimmed = value.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        return trimmed.StartsWith("/", StringComparison.Ordinal) ||
               trimmed.StartsWith("~/", StringComparison.Ordinal) ||
               trimmed.StartsWith("\\\\", StringComparison.Ordinal) ||
               ContainsAny(trimmed, "/Users/", "/home/", "/tmp/", "/var/", "/etc/", "/private/", "/opt/") ||
               trimmed.Contains(":\\", StringComparison.Ordinal) ||
               trimmed.Contains("\\\\", StringComparison.Ordinal) ||
               ContainsAny(trimmed, ".codex", ".claude", ".ccgs-core", ".agents");
    }

    private static bool IsStableDiagnosticCode(string value)
    {
        if (LooksLikeUnsafeLocalPath(value) ||
            LooksLikeSecretValue(value) ||
            !value.Contains('.', StringComparison.Ordinal) ||
            value.StartsWith(".", StringComparison.Ordinal) ||
            value.EndsWith(".", StringComparison.Ordinal) ||
            value.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in value)
        {
            var valid =
                character is >= 'a' and <= 'z' ||
                character is >= '0' and <= '9' ||
                character is '.' or '_';
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsAny(string value, params string[] fragments)
    {
        return fragments.Any(fragment => value.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }
}
