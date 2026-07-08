namespace GameFrameworkAtGodot.Core;

internal static class RealtimeDiagnosticText
{
    public const string Redacted = "[redacted]";
    public const string FallbackErrorCode = "gf.network.realtime.failure";

    public static string? SanitizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var sanitized = Sanitize(value);
        return string.IsNullOrWhiteSpace(sanitized) ? null : sanitized;
    }

    public static string Sanitize(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        if (LooksUnsafe(trimmed))
        {
            return Redacted;
        }

        var sanitized = new string(trimmed.Select(character => char.IsControl(character) ? '?' : character).ToArray());
        return sanitized.Length <= 256 ? sanitized : sanitized[..256] + "...";
    }

    public static string SanitizeCode(string code)
    {
        return VersionBuildInfoSanitizer.SanitizeDiagnosticCode(code, FallbackErrorCode);
    }

    private static bool LooksUnsafe(string value)
    {
        return VersionBuildInfoSanitizer.LooksLikeUnsafeLocalPath(value) ||
               VersionBuildInfoSanitizer.LooksLikeSecretValue(value) ||
               LooksLikeSecretOrEndpointPayload(value);
    }

    private static bool LooksLikeSecretOrEndpointPayload(string value)
    {
        return ContainsAny(
            value,
            "://",
            "?",
            "authorization:",
            "authorization=",
            "cookie:",
            "cookie=",
            "set-cookie",
            "password=",
            "secret=",
            "credential=",
            "api_key=",
            "apikey=");
    }

    private static bool ContainsAny(string value, params string[] fragments)
    {
        return fragments.Any(fragment => value.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }
}
