namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Request-local relative path that is intentionally not a raw endpoint URL.
/// </summary>
public sealed record NetworkRelativePath
{
    /// <summary>Creates a normalized relative path.</summary>
    public NetworkRelativePath(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized path with a leading slash.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a request relative path.</summary>
    public static bool TryNormalize(string? relativePath, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var trimmed = relativePath.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal) ||
            trimmed.StartsWith("res://", StringComparison.Ordinal) ||
            trimmed.StartsWith("user://", StringComparison.Ordinal) ||
            trimmed.StartsWith("//", StringComparison.Ordinal) ||
            LooksLikeLocalAbsolutePath(trimmed) ||
            trimmed.Contains('?', StringComparison.Ordinal) ||
            trimmed.Contains('#', StringComparison.Ordinal) ||
            trimmed.Contains('\0'))
        {
            return false;
        }

        var withoutLeadingSlash = trimmed.TrimStart('/');
        if (string.IsNullOrWhiteSpace(withoutLeadingSlash))
        {
            return false;
        }

        var segments = withoutLeadingSlash.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(segment => segment is "." or ".."))
        {
            return false;
        }

        normalizedValue = "/" + string.Join('/', segments);
        return true;
    }

    private static bool LooksLikeLocalAbsolutePath(string value)
    {
        return value.StartsWith("/Users/", StringComparison.Ordinal) ||
            value.StartsWith("/private/", StringComparison.Ordinal) ||
            value.StartsWith("/var/", StringComparison.Ordinal) ||
            value.StartsWith("/tmp/", StringComparison.Ordinal) ||
            (value.Length >= 3 &&
                char.IsAsciiLetter(value[0]) &&
                value[1] == ':' &&
                value[2] == '/');
    }

    internal static string Require(string? relativePath)
    {
        if (TryNormalize(relativePath, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Network request relative paths must be endpoint-local paths and cannot be URLs, engine paths, queries, fragments, or traversal paths.",
            nameof(relativePath));
    }
}
