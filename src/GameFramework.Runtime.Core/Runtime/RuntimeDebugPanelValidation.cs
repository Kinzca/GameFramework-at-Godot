namespace GameFrameworkAtGodot.Core;

internal static class RuntimeDebugPanelValidation
{
    public static string NormalizeId(string value, string argumentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, argumentName);
        var normalized = value.Trim();
        if (normalized.Any(character => !IsAllowedIdCharacter(character)))
        {
            throw new ArgumentException("Runtime debug panel ids may only contain lowercase letters, digits, dots, underscores, and hyphens.", argumentName);
        }

        if (!normalized.Any(char.IsLetterOrDigit))
        {
            throw new ArgumentException("Runtime debug panel ids must include at least one letter or digit.", argumentName);
        }

        return normalized;
    }

    public static string NormalizeRequiredText(string value, string argumentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, argumentName);
        return value.Trim();
    }

    public static string NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    public static string NormalizeRedactionReason(string? value)
    {
        var normalized = NormalizeOptionalText(value).ToLowerInvariant().Replace(' ', '_');
        return normalized switch
        {
            "credential" or "credentials" => "credential",
            "token" => "token",
            "secret" => "secret",
            "password" => "password",
            "cookie" => "cookie",
            "authorization" => "authorization",
            "local_path" or "machine_path" or "user_path" => "local_path",
            "generated_state" or "local_generated_state" or "local-generated-state" => "generated_state",
            "raw_endpoint" or "endpoint" => "raw_endpoint",
            "personal_data" or "personal-data" => "personal_data",
            "unsafe_target" or "unsafe-target" => "unsafe_target",
            "sensitive" => "sensitive",
            _ => "sensitive"
        };
    }

    public static string NormalizeActionTarget(string? value, string argumentName)
    {
        var normalized = NormalizeOptionalText(value);
        if (normalized.Length == 0)
        {
            return string.Empty;
        }

        if (RuntimeDebugPanelSectionIds.All.Contains(normalized, StringComparer.Ordinal))
        {
            return normalized;
        }

        if (!IsSafeProjectRelativePath(normalized))
        {
            throw new ArgumentException("Runtime debug panel action target must be a safe section id or project-relative path.", argumentName);
        }

        return normalized;
    }

    public static IReadOnlyList<T> CopyItems<T>(IReadOnlyList<T>? values, string argumentName)
        where T : class
    {
        if (values is null || values.Count == 0)
        {
            return Array.Empty<T>();
        }

        var copy = values.ToArray();
        if (copy.Any(value => value is null))
        {
            throw new ArgumentException("Runtime debug panel collections cannot contain null entries.", argumentName);
        }

        return Array.AsReadOnly(copy);
    }

    public static DateTimeOffset? NormalizeOptionalTimestamp(DateTimeOffset? timestampUtc)
    {
        return timestampUtc?.ToUniversalTime();
    }

    private static bool IsAllowedIdCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }

    private static bool IsSafeProjectRelativePath(string value)
    {
        if (Path.IsPathRooted(value) ||
            value.StartsWith("~", StringComparison.Ordinal) ||
            value.Contains('\\', StringComparison.Ordinal) ||
            value.Contains(':', StringComparison.Ordinal) ||
            value.Contains("//", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = value.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 &&
               segments.All(IsSafeRelativePathSegment) &&
               !ContainsUnsafeText(value);
    }

    private static bool IsSafeRelativePathSegment(string segment)
    {
        return segment != "." &&
               segment != ".." &&
               segment.All(IsAllowedPathCharacter);
    }

    private static bool IsAllowedPathCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= 'A' and <= 'Z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-' or '/';
    }

    private static bool ContainsUnsafeText(string value)
    {
        var normalized = value.ToLowerInvariant();
        return normalized.Contains("token", StringComparison.Ordinal) ||
               normalized.Contains("secret", StringComparison.Ordinal) ||
               normalized.Contains("password", StringComparison.Ordinal) ||
               normalized.Contains("credential", StringComparison.Ordinal) ||
               normalized.Contains("cookie", StringComparison.Ordinal) ||
               normalized.Contains("authorization", StringComparison.Ordinal) ||
               normalized.Contains("api_key", StringComparison.Ordinal) ||
               normalized.Contains("apikey", StringComparison.Ordinal) ||
               normalized.Contains(".ccgs-core", StringComparison.Ordinal) ||
               normalized.Contains(".agents", StringComparison.Ordinal) ||
               normalized.Contains(".claude", StringComparison.Ordinal) ||
               normalized.Contains(".codex", StringComparison.Ordinal);
    }
}
