namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized framework object-pool id.
/// </summary>
public sealed record PoolId
{
    /// <summary>Creates a normalized pool id.</summary>
    public PoolId(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized pool id value.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a pool id candidate.</summary>
    public static bool TryNormalize(string? poolId, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(poolId))
        {
            return false;
        }

        var trimmed = poolId.Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith(".", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            !trimmed.StartsWith("pool.", StringComparison.Ordinal) ||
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

    internal static string Require(string? poolId)
    {
        if (TryNormalize(poolId, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Pool ids must be lowercase stable ids starting with 'pool.' and using letters, digits, '.', '_' or '-'.",
            nameof(poolId));
    }

    private static bool IsAllowedKeyCharacter(char character)
    {
        return character is >= 'a' and <= 'z' ||
               character is >= '0' and <= '9' ||
               character is '.' or '_' or '-';
    }
}
