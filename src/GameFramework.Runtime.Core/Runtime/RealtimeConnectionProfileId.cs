namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable realtime profile id used by GF-NETWORK instead of raw backend connection names.
/// </summary>
public sealed record RealtimeConnectionProfileId
{
    /// <summary>Creates a normalized realtime profile id.</summary>
    public RealtimeConnectionProfileId(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized realtime profile id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate realtime profile id.</summary>
    public static bool TryNormalize(string? profileId, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(profileId))
        {
            return false;
        }

        var trimmed = profileId.Trim();
        if (!trimmed.StartsWith("realtime.", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains('/', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal) ||
            trimmed.Contains('?', StringComparison.Ordinal) ||
            trimmed.Contains('#', StringComparison.Ordinal) ||
            !string.Equals(trimmed, trimmed.ToLowerInvariant(), StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in trimmed)
        {
            var valid =
                character is >= 'a' and <= 'z' ||
                character is >= '0' and <= '9' ||
                character is '.' or '_' or '-';
            if (!valid)
            {
                return false;
            }
        }

        normalizedValue = trimmed;
        return true;
    }

    internal static string Require(string? profileId)
    {
        if (TryNormalize(profileId, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Realtime profile ids must be stable lowercase ids such as realtime.default and cannot be URLs, paths, queries, or raw backend identifiers.",
            nameof(profileId));
    }
}
