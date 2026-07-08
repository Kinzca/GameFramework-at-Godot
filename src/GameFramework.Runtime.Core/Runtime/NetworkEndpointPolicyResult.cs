namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by the GF-NETWORK endpoint activation policy gate.
/// </summary>
public sealed record NetworkEndpointPolicyResult
{
    /// <summary>Creates an endpoint policy result.</summary>
    public NetworkEndpointPolicyResult(
        NetworkEndpointPolicyStatus status,
        NetworkEndpointActivationKind activationKind,
        string endpointId,
        string environmentId,
        VersionCompatibilityStatus compatibilityStatus,
        IReadOnlyList<string>? issueCodes = null,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Endpoint policy status must be defined.");
        }

        if (!Enum.IsDefined(activationKind))
        {
            throw new ArgumentOutOfRangeException(nameof(activationKind), "Endpoint activation kind must be defined.");
        }

        if (!Enum.IsDefined(compatibilityStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(compatibilityStatus), "Compatibility status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);

        Status = status;
        ActivationKind = activationKind;
        EndpointId = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(endpointId);
        EnvironmentId = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(environmentId);
        CompatibilityStatus = compatibilityStatus;
        IssueCodes = Array.AsReadOnly((issueCodes ?? [])
            .Select(code => VersionBuildInfoSanitizer.SanitizeDiagnosticCode(
                code,
                NetworkEndpointPolicy.MissingVersionIssueCode))
            .Distinct(StringComparer.Ordinal)
            .ToArray());
        Diagnostics = Array.AsReadOnly((diagnostics ?? []).ToArray());
    }

    /// <summary>Gets whether the endpoint may proceed to a concrete transport adapter.</summary>
    public bool Succeeded => Status == NetworkEndpointPolicyStatus.Allowed &&
                             CompatibilityStatus is VersionCompatibilityStatus.Compatible
                                 or VersionCompatibilityStatus.CompatibleWithWarnings;

    /// <summary>Gets the policy status.</summary>
    public NetworkEndpointPolicyStatus Status { get; }

    /// <summary>Gets the network activation kind being checked.</summary>
    public NetworkEndpointActivationKind ActivationKind { get; }

    /// <summary>Gets the stable endpoint catalog id.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the policy-selected environment id.</summary>
    public string EnvironmentId { get; }

    /// <summary>Gets the GF-VERSION compatibility status used by the decision.</summary>
    public VersionCompatibilityStatus CompatibilityStatus { get; }

    /// <summary>Gets stable issue codes used to create diagnostics.</summary>
    public IReadOnlyList<string> IssueCodes { get; }

    /// <summary>Gets sanitized diagnostics for the endpoint policy decision.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }
}
