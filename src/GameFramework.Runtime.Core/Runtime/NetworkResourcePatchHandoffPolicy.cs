namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Evaluates the pure Core handoff boundary from GF-NETWORK staged downloads to GF-RESOURCE validation.
/// </summary>
public static class NetworkResourcePatchHandoffPolicy
{
    /// <summary>Stable fallback issue code for malformed handoff diagnostics.</summary>
    public const string UnknownIssueCode = "gf.network.resource_patch.issue.unknown";

    /// <summary>Issue code used when no staged candidate is available.</summary>
    public const string MissingCandidateIssueCode = "gf.network.resource_patch.candidate.missing";

    /// <summary>Issue code used when a staged candidate came from a failed or offline download.</summary>
    public const string DownloadNotSucceededIssueCode = "gf.network.resource_patch.download.not_succeeded";

    /// <summary>Issue code used when endpoint policy has not been evaluated.</summary>
    public const string EndpointPolicyNotEvaluatedIssueCode = "gf.network.resource_patch.endpoint_policy.not_evaluated";

    /// <summary>Issue code used when resource compatibility has not been evaluated.</summary>
    public const string ResourceCompatibilityNotEvaluatedIssueCode = "gf.network.resource_patch.resource_compatibility.not_evaluated";

    /// <summary>Issue code used when GF-RESOURCE validation is pending.</summary>
    public const string ResourceValidationPendingIssueCode = "gf.network.resource_patch.validation.pending";

    /// <summary>Issue code used when GF-RESOURCE validation failed.</summary>
    public const string ResourceValidationFailedIssueCode = "gf.network.resource_patch.validation.failed";

    /// <summary>Issue code used to document that activation is outside GF-NETWORK scope.</summary>
    public const string ActivationDeferredIssueCode = "gf.network.resource_patch.activation.deferred";

    private const string SystemId = "GF-NETWORK";

    private static readonly IReadOnlyList<string> RelatedAdrIds =
    [
        "ADR-0017",
        "ADR-0018",
        "ADR-0019",
        "ADR-0016"
    ];

    private static readonly IReadOnlyList<string> RelatedTraceabilityIds =
    [
        "TR-systems-index-023",
        "TR-systems-index-024",
        "TR-systems-index-025",
        "TR-systems-index-017"
    ];

    /// <summary>
    /// Evaluates whether staged download metadata can be handed to GF-RESOURCE validation.
    /// </summary>
    public static NetworkResourcePatchHandoffResult Evaluate(
        DownloadResult downloadResult,
        NetworkEndpointPolicyResult? endpointPolicy,
        FrameworkVersionInfo? currentVersion,
        VersionResourceManifestInfo? candidateManifest,
        NetworkResourcePatchValidationState validationState = NetworkResourcePatchValidationState.Pending,
        IReadOnlyList<string>? resourceValidationIssueCodes = null,
        NetworkResourcePatchSourceCategory sourceCategory = NetworkResourcePatchSourceCategory.PatchCatalog)
    {
        ArgumentNullException.ThrowIfNull(downloadResult);
        if (!Enum.IsDefined(validationState))
        {
            throw new ArgumentOutOfRangeException(nameof(validationState), "Resource validation state must be defined.");
        }

        if (!Enum.IsDefined(sourceCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceCategory), "Resource patch source category must be defined.");
        }

        if (downloadResult.StagedCandidate is null)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.Ineligible,
                candidate: null,
                NetworkEndpointPolicyStatus.Unknown,
                VersionCompatibilityStatus.Incompatible,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                [MissingCandidateIssueCode]);
        }

        var candidate = CreateCandidate(downloadResult, currentVersion, candidateManifest, sourceCategory);
        if (!downloadResult.Succeeded)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.DownloadStaged,
                candidate,
                endpointPolicy?.Status ?? NetworkEndpointPolicyStatus.Unknown,
                VersionCompatibilityStatus.Incompatible,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                [DownloadNotSucceededIssueCode, downloadResult.ErrorCode ?? DownloadNotSucceededIssueCode]);
        }

        if (endpointPolicy is null)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.DownloadStaged,
                candidate,
                NetworkEndpointPolicyStatus.Unknown,
                VersionCompatibilityStatus.Incompatible,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                [EndpointPolicyNotEvaluatedIssueCode]);
        }

        if (!endpointPolicy.Succeeded)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.Ineligible,
                candidate,
                endpointPolicy.Status,
                endpointPolicy.CompatibilityStatus,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                endpointPolicy.IssueCodes.Count == 0
                    ? [EndpointPolicyNotEvaluatedIssueCode]
                    : endpointPolicy.IssueCodes);
        }

        if (currentVersion is null || candidateManifest is null)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.DownloadStaged,
                candidate,
                endpointPolicy.Status,
                VersionCompatibilityStatus.Incompatible,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                [ResourceCompatibilityNotEvaluatedIssueCode]);
        }

        var resourceCompatibility = VersionResourceManifestCompatibility.Check(currentVersion, candidateManifest);
        if (!resourceCompatibility.Succeeded)
        {
            return CreateResult(
                NetworkResourcePatchHandoffStatus.Ineligible,
                candidate,
                endpointPolicy.Status,
                resourceCompatibility.Status,
                handoffEligible: false,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                resourceCompatibility.Issues.Select(issue => issue.Code).ToArray());
        }

        return validationState switch
        {
            NetworkResourcePatchValidationState.Failed => CreateResult(
                NetworkResourcePatchHandoffStatus.ResourceValidationFailed,
                candidate,
                endpointPolicy.Status,
                resourceCompatibility.Status,
                handoffEligible: true,
                resourceValidationPending: false,
                resourceValidationFailed: true,
                (resourceValidationIssueCodes is null || resourceValidationIssueCodes.Count == 0)
                    ? [ResourceValidationFailedIssueCode, ActivationDeferredIssueCode]
                    : resourceValidationIssueCodes.Concat([ActivationDeferredIssueCode]).ToArray()),
            NetworkResourcePatchValidationState.Passed => CreateResult(
                NetworkResourcePatchHandoffStatus.ActivationDeferred,
                candidate,
                endpointPolicy.Status,
                resourceCompatibility.Status,
                handoffEligible: true,
                resourceValidationPending: false,
                resourceValidationFailed: false,
                [ActivationDeferredIssueCode]),
            _ => CreateResult(
                NetworkResourcePatchHandoffStatus.ResourceValidationPending,
                candidate,
                endpointPolicy.Status,
                resourceCompatibility.Status,
                handoffEligible: true,
                resourceValidationPending: true,
                resourceValidationFailed: false,
                [ResourceValidationPendingIssueCode, ActivationDeferredIssueCode])
        };
    }

    private static NetworkResourcePatchHandoffCandidate CreateCandidate(
        DownloadResult downloadResult,
        FrameworkVersionInfo? currentVersion,
        VersionResourceManifestInfo? candidateManifest,
        NetworkResourcePatchSourceCategory sourceCategory)
    {
        var staged = downloadResult.StagedCandidate!;
        return new NetworkResourcePatchHandoffCandidate(
            staged.EndpointId,
            staged.CandidateId,
            staged.RemotePath,
            staged.StagingPath,
            staged.ExpectedHash,
            staged.ExpectedSizeBytes,
            downloadResult.BytesDownloaded,
            sourceCategory,
            candidateManifest?.ManifestFormatVersion,
            candidateManifest?.ResourceManifestVersion,
            currentVersion?.ResourceManifestVersion);
    }

    private static NetworkResourcePatchHandoffResult CreateResult(
        NetworkResourcePatchHandoffStatus status,
        NetworkResourcePatchHandoffCandidate? candidate,
        NetworkEndpointPolicyStatus endpointPolicyStatus,
        VersionCompatibilityStatus resourceCompatibilityStatus,
        bool handoffEligible,
        bool resourceValidationPending,
        bool resourceValidationFailed,
        IReadOnlyList<string> issueCodes)
    {
        var sanitizedCodes = issueCodes
            .Select(code => VersionBuildInfoSanitizer.SanitizeDiagnosticCode(code, UnknownIssueCode))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new NetworkResourcePatchHandoffResult(
            status,
            candidate,
            endpointPolicyStatus,
            resourceCompatibilityStatus,
            handoffEligible,
            resourceValidationPending,
            resourceValidationFailed,
            sanitizedCodes,
            CreateDiagnostics(status, candidate, endpointPolicyStatus, resourceCompatibilityStatus, sanitizedCodes));
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateDiagnostics(
        NetworkResourcePatchHandoffStatus status,
        NetworkResourcePatchHandoffCandidate? candidate,
        NetworkEndpointPolicyStatus endpointPolicyStatus,
        VersionCompatibilityStatus resourceCompatibilityStatus,
        IReadOnlyList<string> issueCodes)
    {
        var records = new List<FrameworkDiagnosticRecord>();
        foreach (var issueCode in issueCodes)
        {
            records.Add(new FrameworkDiagnosticRecord(
                issueCode == ResourceValidationPendingIssueCode || issueCode == ActivationDeferredIssueCode
                    ? FrameworkDiagnosticSeverity.Info
                    : FrameworkDiagnosticSeverity.Warning,
                issueCode,
                SystemId,
                "Resource patch handoff boundary",
                "GF-NETWORK evaluated staged patch metadata without activating resource catalogs.",
                [new FrameworkDiagnosticAction(
                    "Inspect resource patch handoff",
                    "Check endpoint policy, resource manifest compatibility, and GF-RESOURCE validation before activating any patch.",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0017-resource-version-manifest-and-patch-catalog-strategy.md")],
                CreateContext(status, candidate, endpointPolicyStatus, resourceCompatibilityStatus, issueCode),
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.ReleaseManager));
        }

        return records;
    }

    private static IReadOnlyDictionary<string, string> CreateContext(
        NetworkResourcePatchHandoffStatus status,
        NetworkResourcePatchHandoffCandidate? candidate,
        NetworkEndpointPolicyStatus endpointPolicyStatus,
        VersionCompatibilityStatus resourceCompatibilityStatus,
        string issueCode)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["handoff_status"] = status.ToString(),
            ["endpoint_policy_status"] = endpointPolicyStatus.ToString(),
            ["resource_compatibility_status"] = resourceCompatibilityStatus.ToString(),
            ["issue_code"] = issueCode
        };

        if (candidate is not null)
        {
            context["endpoint_id"] = candidate.EndpointId;
            context["candidate_id"] = candidate.CandidateId;
            context["source_category"] = candidate.SourceCategory.ToString();
            context["bytes_downloaded"] = candidate.BytesDownloaded.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return VersionBuildInfoSanitizer.SanitizeContext(context);
    }
}
