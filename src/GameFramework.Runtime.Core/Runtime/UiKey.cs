namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized UI key.
/// </summary>
public sealed record UiKey
{
    /// <summary>Creates a normalized UI key.</summary>
    public UiKey(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized key value.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate key.</summary>
    public static bool TryNormalize(string? uiKey, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(uiKey))
        {
            return false;
        }

        var trimmed = uiKey.Trim();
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

    internal static string Require(string? uiKey)
    {
        if (TryNormalize(uiKey, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "UI keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(uiKey));
    }

    private static bool IsAllowedKeyCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }
}
