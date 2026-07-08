namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Aggregated GF-NETWORK runtime health across request, download, and realtime services.
/// </summary>
public sealed record NetworkHealthSnapshot
{
    /// <summary>Creates an aggregated network health snapshot.</summary>
    public NetworkHealthSnapshot(
        IReadOnlyList<NetworkHealthServiceSnapshot> services,
        NetworkHealthEndpointPolicyStatus endpointPolicyStatus,
        string? lastIssueCode,
        bool blocksBoot)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(service => service is null))
        {
            throw new ArgumentException("Network health services cannot contain null entries.", nameof(services));
        }

        Services = Array.AsReadOnly(services.ToArray());
        EndpointPolicyStatus = endpointPolicyStatus;
        LastIssueCode = string.IsNullOrWhiteSpace(lastIssueCode) ? null : lastIssueCode;
        BlocksBoot = blocksBoot;
    }

    /// <summary>Gets per-contract request, download, and realtime health rows.</summary>
    public IReadOnlyList<NetworkHealthServiceSnapshot> Services { get; init; }

    /// <summary>Gets the most severe endpoint policy state visible across recent GF-NETWORK diagnostics.</summary>
    public NetworkHealthEndpointPolicyStatus EndpointPolicyStatus { get; init; }

    /// <summary>Gets the most recent sanitized GF-NETWORK diagnostic issue code, when present.</summary>
    public string? LastIssueCode { get; init; }

    /// <summary>Gets whether any recent GF-NETWORK diagnostic blocks Core readiness.</summary>
    public bool BlocksBoot { get; init; }

    /// <summary>Gets whether all network contracts are registered and none is boot-blocking.</summary>
    public bool CoreReady => Services.All(service => service.Available) && !BlocksBoot;

    /// <summary>Gets whether any network contract is currently an offline fallback.</summary>
    public bool OfflineFallbackActive => Services.Any(service => service.Offline);

    /// <summary>Gets the request service health row.</summary>
    public NetworkHealthServiceSnapshot Request => GetService("request");

    /// <summary>Gets the download service health row.</summary>
    public NetworkHealthServiceSnapshot Download => GetService("download");

    /// <summary>Gets the realtime service health row.</summary>
    public NetworkHealthServiceSnapshot Realtime => GetService("realtime");

    private NetworkHealthServiceSnapshot GetService(string serviceId)
    {
        return Services.Single(service => service.ServiceId == serviceId);
    }
}
