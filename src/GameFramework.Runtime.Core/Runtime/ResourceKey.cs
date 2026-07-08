namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized framework resource key.
/// </summary>
public sealed record ResourceKey
{
    /// <summary>Creates a normalized resource key.</summary>
    public ResourceKey(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized resource key value.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate resource key.</summary>
    public static bool TryNormalize(string? resourceKey, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return false;
        }

        var trimmed = resourceKey.Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith(".", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            !string.Equals(trimmed, trimmed.ToLowerInvariant(), StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in trimmed)
        {
            if (!IsAllowedKeyCharacter(character))
            {
                return false;
            }
        }

        normalizedValue = trimmed;
        return true;
    }

    internal static string Require(string? resourceKey)
    {
        if (TryNormalize(resourceKey, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Resource keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(resourceKey));
    }

    private static bool IsAllowedKeyCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }
}
