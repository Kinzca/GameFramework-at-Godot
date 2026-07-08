namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable endpoint catalog id used by GF-NETWORK instead of raw backend URLs.
/// </summary>
public sealed record NetworkEndpointId
{
    /// <summary>Creates a normalized endpoint id.</summary>
    public NetworkEndpointId(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized endpoint id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate endpoint id.</summary>
    public static bool TryNormalize(string? endpointId, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(endpointId))
        {
            return false;
        }

        var trimmed = endpointId.Trim();
        if (!trimmed.StartsWith("endpoint.", StringComparison.Ordinal) ||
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

    internal static string Require(string? endpointId)
    {
        if (TryNormalize(endpointId, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Network endpoint ids must be stable endpoint catalog keys such as endpoint.dev.local and cannot be URLs, paths, queries, or raw backend identifiers.",
            nameof(endpointId));
    }
}
