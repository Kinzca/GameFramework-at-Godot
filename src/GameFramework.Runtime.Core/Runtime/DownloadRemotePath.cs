namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Endpoint-local remote candidate path used by download adapters.
/// </summary>
public sealed record DownloadRemotePath
{
    /// <summary>Creates a normalized endpoint-local remote path.</summary>
    public DownloadRemotePath(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized endpoint-local path.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize an endpoint-local remote path.</summary>
    public static bool TryNormalize(string? remotePath, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(remotePath))
        {
            return false;
        }

        var trimmed = remotePath.Trim().Replace('\\', '/');
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("/Users/", StringComparison.Ordinal) ||
            trimmed.StartsWith("/var/", StringComparison.Ordinal) ||
            trimmed.StartsWith("/tmp/", StringComparison.Ordinal) ||
            trimmed.StartsWith("~", StringComparison.Ordinal) ||
            IsWindowsAbsolutePath(trimmed))
        {
            return false;
        }

        if (!trimmed.StartsWith("/", StringComparison.Ordinal))
        {
            trimmed = "/" + trimmed;
        }

        var segments = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return false;
        }

        foreach (var segment in segments)
        {
            if (segment is "." or ".." ||
                segment.Contains('?', StringComparison.Ordinal) ||
                segment.Contains('#', StringComparison.Ordinal) ||
                segment.Contains(':', StringComparison.Ordinal) ||
                segment.Equals(".godot", StringComparison.OrdinalIgnoreCase) ||
                segment.Equals("ccgs-data", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        normalizedValue = "/" + string.Join('/', segments);
        return true;
    }

    internal static string Require(string? remotePath)
    {
        if (TryNormalize(remotePath, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Download remote paths must be endpoint-local paths and cannot be URLs, machine-local paths, source-tree paths, or path traversal.",
            nameof(remotePath));
    }

    private static bool IsWindowsAbsolutePath(string value)
    {
        return value.Length >= 3 &&
            char.IsLetter(value[0]) &&
            value[1] == ':' &&
            value[2] == '/';
    }
}
