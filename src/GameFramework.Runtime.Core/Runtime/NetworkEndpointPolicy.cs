namespace GameFrameworkAtGodot.Core;

/// <summary>
/// GF-NETWORK policy gate that checks GF-VERSION and optional GF-SETTINGS before transport activation.
/// </summary>
public static class NetworkEndpointPolicy
{
    /// <summary>Stable issue code used when GF-VERSION is absent.</summary>
    public const string MissingVersionIssueCode = "gf.network.endpoint_policy.version_service_unavailable";

    private const string SystemId = "GF-NETWORK";

    private static readonly IReadOnlyList<string> RelatedAdrIds =
    [
        "ADR-0018",
        "ADR-0019",
        "ADR-0008"
    ];

    private static readonly IReadOnlyList<string> RelatedTraceabilityIds =
    [
        "TR-systems-index-024",
        "TR-systems-index-025",
        "TR-systems-index-009"
    ];

    /// <summary>
    /// Checks whether a stable endpoint id may be activated for a request, download, or realtime boundary.
    /// </summary>
    public static NetworkEndpointPolicyResult CheckActivation(
        IVersionService? versionService,
        ISettingsService? settingsService,
        NetworkEndpointActivationKind activationKind,
        string endpointId,
        VersionEnvironmentPolicyOptions? environmentOptions = null)
    {
        if (!Enum.IsDefined(activationKind) || activationKind == NetworkEndpointActivationKind.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(activationKind), "Endpoint activation kind must be a concrete network boundary.");
        }

        var normalizedEndpointId = NetworkEndpointId.Require(endpointId);

        if (versionService is null)
        {
            return CreateBlockedResult(
                NetworkEndpointPolicyStatus.VersionServiceUnavailable,
                activationKind,
                normalizedEndpointId,
                "unknown",
                VersionCompatibilityStatus.Incompatible,
                [MissingVersionIssueCode]);
        }

        var environment = VersionEnvironmentPolicy.Resolve(
            versionService.Current,
            settingsService,
            environmentOptions);

        if (!environment.Succeeded)
        {
            return CreateBlockedResult(
                NetworkEndpointPolicyStatus.EnvironmentPolicyRejected,
                activationKind,
                normalizedEndpointId,
                environment.ActiveEnvironment,
                environment.PolicyResult.Status,
                environment.Issues.Select(issue => issue.Code).ToArray());
        }

        var effectiveCurrent = WithEnvironment(versionService.Current, environment.ActiveEnvironment);
        var endpointProfile = new VersionEndpointProfile(
            normalizedEndpointId,
            environment.ActiveEnvironment,
            effectiveCurrent.Channel,
            effectiveCurrent.Platform);
        var compatibility = VersionEndpointCompatibility.Check(
            effectiveCurrent,
            endpointProfile,
            environmentOptions);

        var issueCodes = compatibility.Issues.Select(issue => issue.Code).ToArray();
        if (!compatibility.Succeeded)
        {
            return CreateBlockedResult(
                NetworkEndpointPolicyStatus.EndpointCompatibilityRejected,
                activationKind,
                endpointProfile.EndpointId,
                endpointProfile.Environment,
                compatibility.Status,
                issueCodes);
        }

        var warningCodes = environment.Issues.Select(issue => issue.Code)
            .Concat(issueCodes)
            .ToArray();
        var diagnostics = CreateDiagnostics(
            activationKind,
            endpointProfile.EndpointId,
            endpointProfile.Environment,
            compatibility.Status,
            warningCodes,
            FrameworkDiagnosticSeverity.Warning);

        return new NetworkEndpointPolicyResult(
            NetworkEndpointPolicyStatus.Allowed,
            activationKind,
            endpointProfile.EndpointId,
            endpointProfile.Environment,
            compatibility.Status,
            warningCodes,
            diagnostics);
    }

    /// <summary>
    /// Checks an explicit endpoint compatibility profile without reading GF-SETTINGS.
    /// </summary>
    public static NetworkEndpointPolicyResult CheckActivation(
        IVersionService? versionService,
        NetworkEndpointActivationKind activationKind,
        VersionEndpointProfile endpointProfile,
        VersionEnvironmentPolicyOptions? environmentOptions = null)
    {
        if (!Enum.IsDefined(activationKind) || activationKind == NetworkEndpointActivationKind.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(activationKind), "Endpoint activation kind must be a concrete network boundary.");
        }

        ArgumentNullException.ThrowIfNull(endpointProfile);

        if (versionService is null)
        {
            return CreateBlockedResult(
                NetworkEndpointPolicyStatus.VersionServiceUnavailable,
                activationKind,
                endpointProfile.EndpointId,
                endpointProfile.Environment,
                VersionCompatibilityStatus.Incompatible,
                [MissingVersionIssueCode]);
        }

        var compatibility = VersionEndpointCompatibility.Check(
            versionService.Current,
            endpointProfile,
            environmentOptions);
        if (!compatibility.Succeeded && HasOnlyActiveEnvironmentMismatch(compatibility))
        {
            var effectiveCurrent = WithEnvironment(versionService.Current, endpointProfile.Environment);
            compatibility = VersionEndpointCompatibility.Check(
                effectiveCurrent,
                endpointProfile,
                environmentOptions);
        }

        if (!compatibility.Succeeded)
        {
            return CreateBlockedResult(
                NetworkEndpointPolicyStatus.EndpointCompatibilityRejected,
                activationKind,
                endpointProfile.EndpointId,
                endpointProfile.Environment,
                compatibility.Status,
                compatibility.Issues.Select(issue => issue.Code).ToArray());
        }

        return new NetworkEndpointPolicyResult(
            NetworkEndpointPolicyStatus.Allowed,
            activationKind,
            endpointProfile.EndpointId,
            endpointProfile.Environment,
            compatibility.Status);
    }

    private static NetworkEndpointPolicyResult CreateBlockedResult(
        NetworkEndpointPolicyStatus status,
        NetworkEndpointActivationKind activationKind,
        string endpointId,
        string environmentId,
        VersionCompatibilityStatus compatibilityStatus,
        IReadOnlyList<string> issueCodes)
    {
        return new NetworkEndpointPolicyResult(
            status,
            activationKind,
            endpointId,
            environmentId,
            compatibilityStatus,
            issueCodes,
            CreateDiagnostics(
                activationKind,
                endpointId,
                environmentId,
                compatibilityStatus,
                issueCodes,
                FrameworkDiagnosticSeverity.Error));
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateDiagnostics(
        NetworkEndpointActivationKind activationKind,
        string endpointId,
        string environmentId,
        VersionCompatibilityStatus compatibilityStatus,
        IReadOnlyList<string> issueCodes,
        FrameworkDiagnosticSeverity severity)
    {
        if (issueCodes.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        var records = new List<FrameworkDiagnosticRecord>();
        foreach (var issueCode in issueCodes)
        {
            var diagnosticCode = VersionBuildInfoSanitizer.SanitizeDiagnosticCode(
                issueCode,
                MissingVersionIssueCode);
            records.Add(new FrameworkDiagnosticRecord(
                severity,
                diagnosticCode,
                SystemId,
                "Endpoint activation policy",
                $"GF-NETWORK {activationKind} activation was checked before opening a concrete transport.",
                [new FrameworkDiagnosticAction(
                    "Inspect endpoint policy",
                    "Compare endpoint id, environment id, and GF-VERSION endpoint compatibility before enabling transport adapters.",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["endpoint_id"] = endpointId,
                    ["environment_id"] = environmentId,
                    ["compatibility_status"] = compatibilityStatus.ToString(),
                    ["issue_code"] = diagnosticCode
                },
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.ReleaseManager));
        }

        return records;
    }

    private static bool HasOnlyActiveEnvironmentMismatch(VersionCompatibilityResult compatibility)
    {
        return compatibility.Issues.Count == 1 &&
               string.Equals(
                   compatibility.Issues[0].Code,
                   "gf.version.endpoint.environment_mismatch",
                   StringComparison.Ordinal);
    }

    private static FrameworkVersionInfo WithEnvironment(
        FrameworkVersionInfo current,
        string activeEnvironment)
    {
        return new FrameworkVersionInfo(
            current.FrameworkVersion,
            current.AppVersion,
            current.BuildId,
            current.ConfigBuildId,
            current.ResourceManifestVersion,
            current.Channel,
            activeEnvironment,
            current.Platform,
            current.BuildMode,
            current.BuildNumber);
    }
}
