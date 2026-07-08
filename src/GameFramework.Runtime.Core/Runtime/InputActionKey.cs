namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized framework input action key.
/// </summary>
public sealed record InputActionKey
{
    /// <summary>Creates a normalized input action key.</summary>
    public InputActionKey(string value)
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

    /// <summary>Attempts to normalize a candidate action key.</summary>
    public static bool TryNormalize(string? actionKey, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(actionKey))
        {
            return false;
        }

        var trimmed = actionKey.Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith(".", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            !trimmed.Contains('.', StringComparison.Ordinal) ||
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

    internal static string Require(string? actionKey)
    {
        if (TryNormalize(actionKey, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Input action keys must be lowercase dotted stable ids using letters, digits, '.', '_' or '-'.",
            nameof(actionKey));
    }

    private static bool IsAllowedKeyCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }
}
