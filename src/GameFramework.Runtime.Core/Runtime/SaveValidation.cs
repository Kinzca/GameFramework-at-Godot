namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# validation helpers for save-slot ids and payload values.
/// </summary>
public static class SaveValidation
{
    /// <summary>Normalizes a save slot id or throws when invalid.</summary>
    public static string NormalizeSlotIdOrThrow(string? slotId)
    {
        if (TryNormalizeSlotId(slotId, out var normalized))
        {
            return normalized;
        }

        throw new ArgumentException($"Save slot id is invalid: {slotId}", nameof(slotId));
    }

    /// <summary>Attempts to normalize a save slot id.</summary>
    public static bool TryNormalizeSlotId(string? slotId, out string normalizedSlotId)
    {
        normalizedSlotId = string.Empty;
        if (string.IsNullOrWhiteSpace(slotId))
        {
            return false;
        }

        var normalized = slotId.Trim();
        if (normalized.Length > 64 ||
            normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.Contains('/', StringComparison.Ordinal) ||
            normalized.Contains('\\', StringComparison.Ordinal) ||
            normalized.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        if (!char.IsAsciiLetterLower(normalized[0]) &&
            !char.IsDigit(normalized[0]))
        {
            return false;
        }

        if (!normalized.All(character =>
            char.IsAsciiLetterLower(character) ||
            char.IsDigit(character) ||
            character is '-' or '_' or '.'))
        {
            return false;
        }

        normalizedSlotId = normalized;
        return true;
    }

    /// <summary>Normalizes a save provider module id or throws when invalid.</summary>
    public static string NormalizeModuleIdOrThrow(string? moduleId)
    {
        if (LocalizationValidation.TryNormalizeTextKey(moduleId, out var normalized))
        {
            return normalized;
        }

        throw new ArgumentException($"Save module id is invalid: {moduleId}", nameof(moduleId));
    }

    /// <summary>Normalizes a plain save payload dictionary.</summary>
    public static IReadOnlyDictionary<string, object?> NormalizePlainValues(IReadOnlyDictionary<string, object?>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        var copy = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (!IsValidPayloadFieldName(key))
            {
                throw new ArgumentException($"Save payload field name is invalid: {key}", nameof(values));
            }

            if (!SettingsValidation.TryNormalizePlainValue(value, out var normalizedValue, out var diagnostic))
            {
                throw new ArgumentException(diagnostic!.Message, nameof(values));
            }

            copy[key.Trim()] = normalizedValue;
        }

        return copy;
    }

    private static bool IsValidPayloadFieldName(string? fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return false;
        }

        var normalized = fieldName.Trim();
        return char.IsAsciiLetterLower(normalized[0]) &&
            normalized.All(character => char.IsAsciiLetterLower(character) || char.IsDigit(character) || character == '_');
    }
}
