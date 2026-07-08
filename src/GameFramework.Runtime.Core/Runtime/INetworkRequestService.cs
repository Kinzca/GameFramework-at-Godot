namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned HTTP-style request boundary for replaceable network request adapters.
/// </summary>
public interface INetworkRequestService : IFrameworkService
{
    /// <summary>Gets whether the resolved service is the Core fallback.</summary>
    NetworkRequestFallbackStatus FallbackStatus { get; }

    /// <summary>Sends a request through the active request adapter boundary.</summary>
    Task<NetworkResponse> SendAsync(NetworkRequest request, CancellationToken cancellationToken);
}
