namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for the GF-NETWORK to GF-RESOURCE patch candidate handoff boundary.
/// </summary>
public sealed record NetworkResourcePatchHandoffResult
{
    /// <summary>Creates a resource patch handoff result.</summary>
    public NetworkResourcePatchHandoffResult(
        NetworkResourcePatchHandoffStatus status,
        NetworkResourcePatchHandoffCandidate? candidate,
        NetworkEndpointPolicyStatus endpointPolicyStatus,
        VersionCompatibilityStatus resourceCompatibilityStatus,
        bool handoffEligible,
        bool resourceValidationPending,
        bool resourceValidationFailed,
        IReadOnlyList<string>? issueCodes = null,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Resource patch handoff status must be defined.");
        }

        if (!Enum.IsDefined(endpointPolicyStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(endpointPolicyStatus), "Endpoint policy status must be defined.");
        }

        if (!Enum.IsDefined(resourceCompatibilityStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(resourceCompatibilityStatus), "Resource compatibility status must be defined.");
        }

        Status = status;
        Candidate = candidate;
        EndpointPolicyStatus = endpointPolicyStatus;
        ResourceCompatibilityStatus = resourceCompatibilityStatus;
        HandoffEligible = handoffEligible;
        ResourceValidationPending = resourceValidationPending;
        ResourceValidationFailed = resourceValidationFailed;
        IssueCodes = Array.AsReadOnly((issueCodes ?? [])
            .Select(code => VersionBuildInfoSanitizer.SanitizeDiagnosticCode(
                code,
                NetworkResourcePatchHandoffPolicy.UnknownIssueCode))
            .Distinct(StringComparer.Ordinal)
            .ToArray());
        Diagnostics = Array.AsReadOnly((diagnostics ?? []).ToArray());
    }

    /// <summary>Gets the handoff status.</summary>
    public NetworkResourcePatchHandoffStatus Status { get; }

    /// <summary>Gets the staged handoff candidate when one exists.</summary>
    public NetworkResourcePatchHandoffCandidate? Candidate { get; }

    /// <summary>Gets the endpoint policy status represented at handoff time.</summary>
    public NetworkEndpointPolicyStatus EndpointPolicyStatus { get; }

    /// <summary>Gets the resource manifest compatibility status represented at handoff time.</summary>
    public VersionCompatibilityStatus ResourceCompatibilityStatus { get; }

    /// <summary>Gets stable issue codes for diagnostics and evidence.</summary>
    public IReadOnlyList<string> IssueCodes { get; }

    /// <summary>Gets sanitized diagnostic records produced by the handoff boundary.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }

    /// <summary>Gets whether a staged candidate exists.</summary>
    public bool DownloadStaged => Candidate is not null;

    /// <summary>Gets whether the candidate can be handed to GF-RESOURCE validation.</summary>
    public bool HandoffEligible { get; }

    /// <summary>Gets whether GF-RESOURCE validation is still pending.</summary>
    public bool ResourceValidationPending { get; }

    /// <summary>Gets whether GF-RESOURCE validation failed.</summary>
    public bool ResourceValidationFailed { get; }

    /// <summary>Gets whether activation is intentionally deferred to GF-RESOURCE.</summary>
    public bool ActivationDeferred => true;

    /// <summary>Gets whether GF-NETWORK activated a resource patch.</summary>
    public bool ActivatesResourcePatch => false;
}
