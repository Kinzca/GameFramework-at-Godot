namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized camera key.
/// </summary>
public sealed record CameraKey
{
    /// <summary>Creates a normalized camera key.</summary>
    public CameraKey(string value)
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
    public static bool TryNormalize(string? cameraKey, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(cameraKey))
        {
            return false;
        }

        var trimmed = cameraKey.Trim();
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

    internal static string Require(string? cameraKey)
    {
        if (TryNormalize(cameraKey, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Camera keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(cameraKey));
    }

    private static bool IsAllowedKeyCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }
}
