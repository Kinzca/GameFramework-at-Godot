namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain request DTO passed to the Core network request boundary.
/// </summary>
public sealed record NetworkRequest
{
    /// <summary>Creates a network request.</summary>
    public NetworkRequest(
        string endpointId,
        string method,
        string relativePath,
        IReadOnlyDictionary<string, string>? headers = null,
        NetworkRequestBodyMetadata? bodyMetadata = null,
        TimeSpan? timeout = null,
        string? environmentId = null)
    {
        EndpointId = endpointId?.Trim() ?? string.Empty;
        Method = method?.Trim() ?? string.Empty;
        RelativePath = relativePath?.Trim() ?? string.Empty;
        Headers = NormalizeHeaders(headers);
        BodyMetadata = bodyMetadata;
        Timeout = timeout ?? TimeSpan.FromSeconds(30);
        EnvironmentId = string.IsNullOrWhiteSpace(environmentId) ? null : environmentId.Trim();
    }

    /// <summary>Gets the endpoint catalog id candidate.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the request method candidate.</summary>
    public string Method { get; }

    /// <summary>Gets the endpoint-local relative path candidate.</summary>
    public string RelativePath { get; }

    /// <summary>Gets request headers. Header values are never copied into diagnostics by the fallback service.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>Gets sanitized body metadata without raw request body bytes.</summary>
    public NetworkRequestBodyMetadata? BodyMetadata { get; }

    /// <summary>Gets the request timeout policy input.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Gets the optional environment id supplied by the caller.</summary>
    public string? EnvironmentId { get; }

    private static IReadOnlyDictionary<string, string> NormalizeHeaders(IReadOnlyDictionary<string, string>? headers)
    {
        if (headers is null || headers.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in headers)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("Network request header names cannot be blank.", nameof(headers));
            }

            normalized[key.Trim()] = value ?? string.Empty;
        }

        return normalized;
    }
}
