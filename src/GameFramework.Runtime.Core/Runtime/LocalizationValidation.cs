namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# validation helpers for localization ids, keys, and arguments.
/// </summary>
public static class LocalizationValidation
{
    /// <summary>Stable settings key used for active locale persistence.</summary>
    public const string CurrentLocaleSettingsKey = "locale.current";

    /// <summary>Normalizes a locale id or throws when it is malformed.</summary>
    public static string NormalizeLocaleIdOrThrow(string? localeId)
    {
        if (TryNormalizeLocaleId(localeId, out var normalized))
        {
            return normalized;
        }

        throw new ArgumentException($"Locale id is invalid: {localeId}", nameof(localeId));
    }

    /// <summary>Attempts to normalize a locale id to underscore form.</summary>
    public static bool TryNormalizeLocaleId(string? localeId, out string normalizedLocaleId)
    {
        normalizedLocaleId = string.Empty;
        if (string.IsNullOrWhiteSpace(localeId))
        {
            return false;
        }

        var raw = localeId.Trim();
        if (raw.StartsWith("locale.", StringComparison.Ordinal))
        {
            raw = raw["locale.".Length..];
        }

        raw = raw.Replace('-', '_');
        if (raw.Contains("://", StringComparison.Ordinal) ||
            raw.Contains('/', StringComparison.Ordinal) ||
            raw.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        var parts = raw.Split('_', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is < 1 or > 4 || !IsAsciiLetters(parts[0], minLength: 2, maxLength: 3))
        {
            return false;
        }

        var normalized = new List<string> { parts[0].ToLowerInvariant() };
        for (var index = 1; index < parts.Length; index++)
        {
            var part = parts[index];
            if (part.Length == 4 && IsAsciiLetters(part, 4, 4))
            {
                normalized.Add(char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant());
                continue;
            }

            if ((part.Length == 2 && IsAsciiLetters(part, 2, 2)) ||
                (part.Length == 3 && part.All(char.IsDigit)))
            {
                normalized.Add(part.ToUpperInvariant());
                continue;
            }

            if (IsAsciiLettersOrDigits(part, minLength: 1, maxLength: 16))
            {
                normalized.Add(part);
                continue;
            }

            return false;
        }

        normalizedLocaleId = string.Join("_", normalized);
        return true;
    }

    /// <summary>Normalizes a stable localization text key or throws when it is malformed.</summary>
    public static string NormalizeTextKeyOrThrow(string? textKey)
    {
        if (TryNormalizeTextKey(textKey, out var normalized))
        {
            return normalized;
        }

        throw new ArgumentException($"Localization text key is invalid: {textKey}", nameof(textKey));
    }

    /// <summary>Attempts to normalize a stable localization text key.</summary>
    public static bool TryNormalizeTextKey(string? textKey, out string normalizedTextKey)
    {
        normalizedTextKey = string.Empty;
        if (string.IsNullOrWhiteSpace(textKey))
        {
            return false;
        }

        var normalized = textKey.Trim();
        if (normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.Contains('/', StringComparison.Ordinal) ||
            normalized.Contains('\\', StringComparison.Ordinal))
        {
            return false;
        }

        var segments = normalized.Split('.');
        if (segments.Length == 0)
        {
            return false;
        }

        foreach (var segment in segments)
        {
            if (segment.Length == 0 ||
                !char.IsAsciiLetterLower(segment[0]) ||
                !segment.All(character => char.IsAsciiLetterLower(character) || char.IsDigit(character) || character == '_'))
            {
                return false;
            }
        }

        normalizedTextKey = normalized;
        return true;
    }

    /// <summary>Normalizes optional text context.</summary>
    public static string? NormalizeContext(string? context)
    {
        return string.IsNullOrWhiteSpace(context) ? null : context.Trim();
    }

    /// <summary>Returns whether a formatting argument name is valid.</summary>
    public static bool IsValidArgumentName(string? argumentName)
    {
        if (string.IsNullOrWhiteSpace(argumentName))
        {
            return false;
        }

        var normalized = argumentName.Trim();
        return char.IsAsciiLetterLower(normalized[0]) &&
            normalized.All(character => char.IsAsciiLetterLower(character) || char.IsDigit(character) || character == '_');
    }

    private static bool IsAsciiLetters(string value, int minLength, int maxLength)
    {
        return value.Length >= minLength &&
            value.Length <= maxLength &&
            value.All(char.IsAsciiLetter);
    }

    private static bool IsAsciiLettersOrDigits(string value, int minLength, int maxLength)
    {
        return value.Length >= minLength &&
            value.Length <= maxLength &&
            value.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
    }
}
