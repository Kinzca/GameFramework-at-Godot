namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain response/result returned by the Core network request boundary.
/// </summary>
public sealed record NetworkResponse
{
    /// <summary>Creates a network response.</summary>
    public NetworkResponse(
        NetworkRequestStatus status,
        string endpointId,
        string? environmentId,
        string method,
        string relativePath,
        int? statusCode,
        string? transportStatus,
        long bytesSent,
        long bytesReceived,
        int retryCount,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Network request status must be defined.");
        }

        if (bytesSent < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytesSent), "Bytes sent cannot be negative.");
        }

        if (bytesReceived < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytesReceived), "Bytes received cannot be negative.");
        }

        if (retryCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(retryCount), "Retry count cannot be negative.");
        }

        ValidateInvariants(status, statusCode, errorCode);

        Status = status;
        EndpointId = NormalizeEndpointForResult(endpointId);
        EnvironmentId = string.IsNullOrWhiteSpace(environmentId) ? null : environmentId.Trim();
        Method = NetworkRequestMethod.TryNormalize(method, out var normalizedMethod) ? normalizedMethod : "[redacted]";
        RelativePath = NetworkRelativePath.TryNormalize(relativePath, out var normalizedPath) ? normalizedPath : "[redacted]";
        StatusCode = statusCode;
        TransportStatus = string.IsNullOrWhiteSpace(transportStatus) ? null : transportStatus.Trim();
        BytesSent = bytesSent;
        BytesReceived = bytesReceived;
        RetryCount = retryCount;
        ErrorCode = status == NetworkRequestStatus.Succeeded ? null : RequireErrorCode(errorCode, nameof(errorCode));
        Message = RequireMessage(message, nameof(message));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether the request succeeded through a concrete adapter.</summary>
    public bool Succeeded => Status == NetworkRequestStatus.Succeeded;

    /// <summary>Gets the request status.</summary>
    public NetworkRequestStatus Status { get; }

    /// <summary>Gets the normalized endpoint id or a redacted placeholder.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the environment id when known.</summary>
    public string? EnvironmentId { get; }

    /// <summary>Gets the normalized request method or a redacted placeholder.</summary>
    public string Method { get; }

    /// <summary>Gets the normalized relative path or a redacted placeholder.</summary>
    public string RelativePath { get; }

    /// <summary>Gets the HTTP-style response status code when a concrete adapter produced one.</summary>
    public int? StatusCode { get; }

    /// <summary>Gets the sanitized transport status, when available.</summary>
    public string? TransportStatus { get; }

    /// <summary>Gets the number of request bytes sent by the boundary.</summary>
    public long BytesSent { get; }

    /// <summary>Gets the number of response bytes received by the boundary.</summary>
    public long BytesReceived { get; }

    /// <summary>Gets the number of retries attempted by the boundary.</summary>
    public int RetryCount { get; }

    /// <summary>Gets the stable diagnostic code for failed or unavailable results.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates an offline-unavailable result for a valid request.</summary>
    public static NetworkResponse OfflineUnavailable(NetworkRequest request, string? environmentId, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new NetworkResponse(
            NetworkRequestStatus.OfflineUnavailable,
            request.EndpointId,
            environmentId,
            request.Method,
            request.RelativePath,
            statusCode: null,
            transportStatus: "offline_fallback",
            bytesSent: 0,
            bytesReceived: 0,
            retryCount: 0,
            "gf.network.request.adapter.unavailable",
            "No concrete network request adapter is registered; request was not sent.",
            elapsed);
    }

    /// <summary>Creates an invalid-endpoint result.</summary>
    public static NetworkResponse InvalidEndpoint(NetworkRequest request, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Invalid(
            NetworkRequestStatus.InvalidEndpointId,
            request,
            "gf.network.request.endpoint.invalid",
            "Network request endpoint id is invalid.",
            elapsed);
    }

    /// <summary>Creates an invalid-method result.</summary>
    public static NetworkResponse InvalidMethod(NetworkRequest request, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Invalid(
            NetworkRequestStatus.InvalidMethod,
            request,
            "gf.network.request.method.invalid",
            "Network request method is invalid.",
            elapsed);
    }

    /// <summary>Creates an invalid-relative-path result.</summary>
    public static NetworkResponse InvalidRelativePath(NetworkRequest request, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Invalid(
            NetworkRequestStatus.InvalidRelativePath,
            request,
            "gf.network.request.path.invalid",
            "Network request relative path is invalid or unsafe.",
            elapsed);
    }

    /// <summary>Creates a cancelled result.</summary>
    public static NetworkResponse Cancelled(NetworkRequest request, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Invalid(
            NetworkRequestStatus.Cancelled,
            request,
            "gf.network.request.cancelled",
            "Network request was cancelled before a concrete adapter could send it.",
            elapsed);
    }

    private static NetworkResponse Invalid(
        NetworkRequestStatus status,
        NetworkRequest request,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        return new NetworkResponse(
            status,
            request.EndpointId,
            request.EnvironmentId,
            request.Method,
            request.RelativePath,
            statusCode: null,
            transportStatus: null,
            bytesSent: 0,
            bytesReceived: 0,
            retryCount: 0,
            errorCode,
            message,
            elapsed);
    }

    private static string NormalizeEndpointForResult(string endpointId)
    {
        return NetworkEndpointId.TryNormalize(endpointId, out var normalizedEndpointId)
            ? normalizedEndpointId
            : "[redacted]";
    }

    private static void ValidateInvariants(NetworkRequestStatus status, int? statusCode, string? errorCode)
    {
        if (status == NetworkRequestStatus.Succeeded)
        {
            if (statusCode is null)
            {
                throw new ArgumentException("Succeeded network responses require a status code.", nameof(statusCode));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Succeeded network responses cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed or unavailable network responses require a stable error code.", nameof(errorCode));
        }
    }

    private static string RequireErrorCode(string? errorCode, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode, parameterName);
        return errorCode.Trim();
    }

    private static string RequireMessage(string? message, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message, parameterName);
        return message.Trim();
    }
}
