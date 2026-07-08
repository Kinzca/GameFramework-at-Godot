namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Sanitized request body metadata used for diagnostics and policy without exposing raw bodies.
/// </summary>
public sealed record NetworkRequestBodyMetadata
{
    /// <summary>Creates body metadata.</summary>
    public NetworkRequestBodyMetadata(long sizeBytes, string? contentType = null)
    {
        if (sizeBytes < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), "Body size cannot be negative.");
        }

        SizeBytes = sizeBytes;
        ContentType = NormalizeContentType(contentType);
    }

    /// <summary>Gets the request body size in bytes.</summary>
    public long SizeBytes { get; }

    /// <summary>Gets the optional sanitized content type.</summary>
    public string? ContentType { get; }

    private static string? NormalizeContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return null;
        }

        var trimmed = contentType.Trim();
        if (trimmed.Contains('\r') ||
            trimmed.Contains('\n') ||
            trimmed.Contains("://", StringComparison.Ordinal))
        {
            throw new ArgumentException("Content type metadata must be a plain sanitized value.", nameof(contentType));
        }

        return trimmed;
    }
}
