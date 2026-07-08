namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable realtime message id used for diagnostics and event correlation.
/// </summary>
public sealed record RealtimeMessageId
{
    /// <summary>Creates a normalized realtime message id.</summary>
    public RealtimeMessageId(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized realtime message id.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate realtime message id.</summary>
    public static bool TryNormalize(string? messageId, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        var trimmed = messageId.Trim();
        if (!trimmed.StartsWith("message.", StringComparison.Ordinal) ||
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

    internal static string Require(string? messageId)
    {
        if (TryNormalize(messageId, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Realtime message ids must be stable lowercase ids such as message.connect.ping and cannot be URLs, paths, queries, or raw transport identifiers.",
            nameof(messageId));
    }
}
