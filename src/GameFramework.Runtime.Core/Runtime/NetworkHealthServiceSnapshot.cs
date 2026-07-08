namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Health data for one GF-NETWORK service contract.
/// </summary>
public sealed record NetworkHealthServiceSnapshot
{
    /// <summary>Creates one network service health snapshot.</summary>
    public NetworkHealthServiceSnapshot(
        string serviceId,
        string serviceTypeName,
        string implementationTypeName,
        NetworkHealthAdapterKind adapterKind,
        ServiceLifecycleState lifecycleState,
        bool available,
        bool offline,
        NetworkHealthEndpointPolicyStatus endpointPolicyStatus,
        string? lastIssueCode,
        bool blocksBoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceTypeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(implementationTypeName);

        ServiceId = serviceId;
        ServiceTypeName = serviceTypeName;
        ImplementationTypeName = implementationTypeName;
        AdapterKind = adapterKind;
        LifecycleState = lifecycleState;
        Available = available;
        Offline = offline;
        EndpointPolicyStatus = endpointPolicyStatus;
        LastIssueCode = string.IsNullOrWhiteSpace(lastIssueCode) ? null : lastIssueCode;
        BlocksBoot = blocksBoot;
    }

    /// <summary>Gets the stable logical service id: request, download, or realtime.</summary>
    public string ServiceId { get; init; }

    /// <summary>Gets the registered service contract type name.</summary>
    public string ServiceTypeName { get; init; }

    /// <summary>Gets the current implementation type name, or missing when absent.</summary>
    public string ImplementationTypeName { get; init; }

    /// <summary>Gets whether the active implementation is fallback, concrete, or missing.</summary>
    public NetworkHealthAdapterKind AdapterKind { get; init; }

    /// <summary>Gets the service lifecycle state from the registry descriptor.</summary>
    public ServiceLifecycleState LifecycleState { get; init; }

    /// <summary>Gets whether the service contract is registered and initialized enough to inspect.</summary>
    public bool Available { get; init; }

    /// <summary>Gets whether the current service is an offline fallback rather than a live adapter.</summary>
    public bool Offline { get; init; }

    /// <summary>Gets the endpoint policy status visible to this service.</summary>
    public NetworkHealthEndpointPolicyStatus EndpointPolicyStatus { get; init; }

    /// <summary>Gets the most recent sanitized diagnostic issue code for this service, when present.</summary>
    public string? LastIssueCode { get; init; }

    /// <summary>Gets whether this service has a boot-blocking GF-NETWORK diagnostic.</summary>
    public bool BlocksBoot { get; init; }
}
