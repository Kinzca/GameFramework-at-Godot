namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable remote candidate id used by GF-NETWORK instead of raw endpoint URLs or file paths.
/// </summary>
public sealed record DownloadCandidateId
{
    /// <summary>Creates a normalized download candidate id.</summary>
    public DownloadCandidateId(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized candidate id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate id.</summary>
    public static bool TryNormalize(string? candidateId, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(candidateId))
        {
            return false;
        }

        var trimmed = candidateId.Trim();
        if (trimmed.StartsWith(".", StringComparison.Ordinal) ||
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

    internal static string Require(string? candidateId)
    {
        if (TryNormalize(candidateId, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Download candidate ids must be lowercase stable ids and cannot be URLs, paths, queries, or raw endpoint identifiers.",
            nameof(candidateId));
    }
}
