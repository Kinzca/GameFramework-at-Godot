namespace GameFrameworkAtGodot.Core;

internal static class DownloadExpectedHashMetadata
{
    internal static string? Normalize(string? expectedHash, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(expectedHash))
        {
            return null;
        }

        var trimmed = expectedHash.Trim();
        if (trimmed.Length > 128 ||
            trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains('/', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Expected download hash metadata must not contain paths, URLs, or oversized values.",
                parameterName);
        }

        return trimmed;
    }
}
