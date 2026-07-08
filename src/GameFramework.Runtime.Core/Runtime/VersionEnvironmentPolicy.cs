namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# policy for channel/environment selection and GF-SETTINGS overrides.
/// </summary>
public static class VersionEnvironmentPolicy
{
    private const string SystemId = "GF-VERSION";

    private static readonly IReadOnlyList<string> RelatedAdrIds =
    [
        "ADR-0019",
        "ADR-0008",
        "ADR-0016"
    ];

    private static readonly IReadOnlyList<string> RelatedTraceabilityIds =
    [
        "TR-systems-index-025",
        "TR-systems-index-009",
        "TR-systems-index-017",
        "TR-game-concept-008"
    ];

    /// <summary>Checks whether the supplied environment is allowed for the current runtime channel.</summary>
    public static VersionCompatibilityResult CheckEnvironmentAllowed(
        FrameworkVersionInfo current,
        string environmentId,
        VersionEnvironmentPolicyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentId);
        var effectiveOptions = options ?? VersionEnvironmentPolicyOptions.Default;
        var channel = Normalize(current.Channel);
        var environment = Normalize(environmentId);

        if (!Contains(VersionBuildInfoSchema.SupportedChannels, channel))
        {
            return VersionCompatibilityResult.FromIssues(
                [CreateIssue(
                    "gf.version.channel.unsupported",
                    VersionCompatibilitySeverity.Error,
                    VersionBuildInfoSchema.ChannelField,
                    string.Join("|", VersionBuildInfoSchema.SupportedChannels),
                    current.Channel,
                    VersionCompatibilityImpact.BlocksEndpointActivation,
                    "Runtime channel is not supported by GF-VERSION environment policy.")],
                "GF-VERSION environment policy rejected the runtime channel.");
        }

        if (!Contains(VersionBuildInfoSchema.SupportedEnvironments, environment))
        {
            return VersionCompatibilityResult.FromIssues(
                [CreateIssue(
                    "gf.version.environment.unsupported",
                    VersionCompatibilitySeverity.Error,
                    VersionBuildInfoSchema.EnvironmentField,
                    string.Join("|", VersionBuildInfoSchema.SupportedEnvironments),
                    environmentId,
                    VersionCompatibilityImpact.BlocksEndpointActivation,
                    "Requested environment is not supported by GF-VERSION.")],
                "GF-VERSION environment policy rejected the environment.");
        }

        if (!IsAllowed(channel, environment, effectiveOptions))
        {
            return VersionCompatibilityResult.FromIssues(
                [CreateIssue(
                    "gf.version.environment.disallowed_for_channel",
                    VersionCompatibilitySeverity.Error,
                    VersionBuildInfoSchema.EnvironmentField,
                    string.Join("|", AllowedEnvironments(channel, effectiveOptions)),
                    environmentId,
                    VersionCompatibilityImpact.BlocksEndpointActivation,
                    "Requested environment is not allowed for the current channel policy.")],
                "GF-VERSION environment policy rejected the channel/environment combination.");
        }

        return VersionCompatibilityResult.Compatible("GF-VERSION environment policy allows the environment.");
    }

    /// <summary>Resolves the active environment from immutable metadata and an optional GF-SETTINGS service.</summary>
    public static VersionEnvironmentResolutionResult Resolve(
        FrameworkVersionInfo current,
        ISettingsService? settingsService = null,
        VersionEnvironmentPolicyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        var effectiveOptions = options ?? VersionEnvironmentPolicyOptions.Default;
        var metadataEnvironment = Normalize(current.Environment);
        var metadataCheck = CheckEnvironmentAllowed(current, metadataEnvironment, effectiveOptions);
        if (!metadataCheck.Succeeded)
        {
            return CreateResult(
                VersionEnvironmentResolutionStatus.MetadataEnvironment,
                metadataEnvironment,
                metadataEnvironment,
                requestedEnvironment: null,
                effectiveOptions.SettingsKey,
                metadataCheck,
                EnvironmentChangeKind.MetadataRejected);
        }

        if (settingsService is null)
        {
            if (!effectiveOptions.ReportMissingSettingsService)
            {
                return CreateResult(
                    VersionEnvironmentResolutionStatus.MetadataEnvironment,
                    metadataEnvironment,
                    metadataEnvironment,
                    requestedEnvironment: null,
                    effectiveOptions.SettingsKey,
                    VersionCompatibilityResult.Compatible("Metadata environment remains active."),
                    EnvironmentChangeKind.None);
            }

            var issue = CreateIssue(
                "gf.version.environment.settings_unavailable",
                VersionCompatibilitySeverity.Warning,
                effectiveOptions.SettingsKey,
                "GF-SETTINGS service",
                actualValue: null,
                VersionCompatibilityImpact.DiagnosticsOnly,
                "GF-SETTINGS is unavailable; immutable metadata environment remains active.");
            return CreateResult(
                VersionEnvironmentResolutionStatus.SettingsUnavailable,
                metadataEnvironment,
                metadataEnvironment,
                requestedEnvironment: null,
                effectiveOptions.SettingsKey,
                VersionCompatibilityResult.FromIssues([issue], "Metadata environment remains active because GF-SETTINGS is unavailable."),
                EnvironmentChangeKind.SettingsUnavailable);
        }

        if (!settingsService.TryGet<string>(effectiveOptions.SettingsKey, out var requestedEnvironment) ||
            string.IsNullOrWhiteSpace(requestedEnvironment))
        {
            return CreateResult(
                VersionEnvironmentResolutionStatus.MetadataEnvironment,
                metadataEnvironment,
                metadataEnvironment,
                requestedEnvironment: null,
                effectiveOptions.SettingsKey,
                VersionCompatibilityResult.Compatible("Metadata environment remains active."),
                EnvironmentChangeKind.None);
        }

        var normalizedRequested = Normalize(requestedEnvironment);
        var overrideCheck = CheckEnvironmentAllowed(current, normalizedRequested, effectiveOptions);
        if (!overrideCheck.Succeeded)
        {
            var status = Contains(VersionBuildInfoSchema.SupportedEnvironments, normalizedRequested)
                ? VersionEnvironmentResolutionStatus.OverrideRejected
                : VersionEnvironmentResolutionStatus.InvalidOverride;
            return CreateResult(
                status,
                metadataEnvironment,
                metadataEnvironment,
                requestedEnvironment,
                effectiveOptions.SettingsKey,
                overrideCheck,
                status == VersionEnvironmentResolutionStatus.InvalidOverride
                    ? EnvironmentChangeKind.InvalidOverride
                    : EnvironmentChangeKind.OverrideRejected);
        }

        return CreateResult(
            VersionEnvironmentResolutionStatus.OverrideApplied,
            normalizedRequested,
            metadataEnvironment,
            requestedEnvironment,
            effectiveOptions.SettingsKey,
            VersionCompatibilityResult.Compatible("GF-SETTINGS environment override was applied."),
            EnvironmentChangeKind.OverrideApplied);
    }

    private static VersionEnvironmentResolutionResult CreateResult(
        VersionEnvironmentResolutionStatus status,
        string activeEnvironment,
        string metadataEnvironment,
        string? requestedEnvironment,
        string settingsKey,
        VersionCompatibilityResult policyResult,
        EnvironmentChangeKind changeKind)
    {
        var diagnostics = CreateDiagnostics(
            activeEnvironment,
            metadataEnvironment,
            requestedEnvironment,
            settingsKey,
            policyResult,
            changeKind);
        return new VersionEnvironmentResolutionResult(
            status,
            activeEnvironment,
            metadataEnvironment,
            requestedEnvironment,
            settingsKey,
            policyResult,
            diagnostics);
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateDiagnostics(
        string activeEnvironment,
        string metadataEnvironment,
        string? requestedEnvironment,
        string settingsKey,
        VersionCompatibilityResult policyResult,
        EnvironmentChangeKind changeKind)
    {
        var records = new List<FrameworkDiagnosticRecord>();
        foreach (var issue in policyResult.Issues)
        {
            records.Add(CreateDiagnostic(
                issue.Severity switch
                {
                    VersionCompatibilitySeverity.Info => FrameworkDiagnosticSeverity.Info,
                    VersionCompatibilitySeverity.Warning => FrameworkDiagnosticSeverity.Warning,
                    VersionCompatibilitySeverity.Error => FrameworkDiagnosticSeverity.Error,
                    VersionCompatibilitySeverity.Critical => FrameworkDiagnosticSeverity.Critical,
                    _ => FrameworkDiagnosticSeverity.Error
                },
                issue.Code,
                issue.Message,
                activeEnvironment,
                metadataEnvironment,
                requestedEnvironment,
                settingsKey,
                issue));
        }

        if (changeKind == EnvironmentChangeKind.OverrideApplied)
        {
            records.Add(CreateDiagnostic(
                FrameworkDiagnosticSeverity.Info,
                "gf.version.environment.override_applied",
                "GF-SETTINGS environment override was applied by policy.",
                activeEnvironment,
                metadataEnvironment,
                requestedEnvironment,
                settingsKey,
                issue: null));
        }

        return records;
    }

    private static FrameworkDiagnosticRecord CreateDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        string activeEnvironment,
        string metadataEnvironment,
        string? requestedEnvironment,
        string settingsKey,
        VersionCompatibilityIssue? issue)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["active_environment"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(activeEnvironment),
            ["metadata_environment"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(metadataEnvironment),
            ["settings_key"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(settingsKey)
        };

        if (!string.IsNullOrWhiteSpace(requestedEnvironment))
        {
            context["requested_environment"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(requestedEnvironment);
        }

        if (issue is not null)
        {
            context["field_name"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(issue.FieldName);
            context["expected_value"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(issue.ExpectedValue);
            context["actual_value"] = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(issue.ActualValue);
        }

        return new FrameworkDiagnosticRecord(
            severity,
            code,
            SystemId,
            message,
            message,
            [new FrameworkDiagnosticAction(
                "Inspect environment policy",
                "Inspect GF-VERSION channel/environment metadata and GF-SETTINGS override values.",
                documentPath: "ccgs-data/project-docs/architecture/adr-0019-version-module-and-runtime-environment-strategy.md")],
            context,
            RelatedAdrIds,
            RelatedTraceabilityIds,
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.ReleaseManager);
    }

    private static VersionCompatibilityIssue CreateIssue(
        string code,
        VersionCompatibilitySeverity severity,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        VersionCompatibilityImpact impact,
        string message)
    {
        return new VersionCompatibilityIssue(
            code,
            severity,
            VersionBuildInfoSanitizer.SanitizeDiagnosticValue(fieldName),
            expectedValue,
            VersionBuildInfoSanitizer.SanitizeDiagnosticValue(actualValue),
            impact,
            message);
    }

    private static bool IsAllowed(
        string channel,
        string environment,
        VersionEnvironmentPolicyOptions options)
    {
        return AllowedEnvironments(channel, options).Contains(environment, StringComparer.Ordinal);
    }

    private static IReadOnlyList<string> AllowedEnvironments(
        string channel,
        VersionEnvironmentPolicyOptions options)
    {
        return channel switch
        {
            "dev" => ["local", "dev", "staging"],
            "internal" => ["local", "internal", "staging"],
            "qa" => ["qa", "staging", "production"],
            "release" when options.AllowReleaseStagingOverride => ["staging", "production"],
            "release" => ["production"],
            _ => []
        };
    }

    private static bool Contains(IReadOnlyList<string> values, string value)
    {
        return values.Any(candidate => candidate.Equals(value, StringComparison.Ordinal));
    }

    private static string Normalize(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value.Trim().ToLowerInvariant();
    }

    private enum EnvironmentChangeKind
    {
        None,
        MetadataRejected,
        SettingsUnavailable,
        OverrideApplied,
        OverrideRejected,
        InvalidOverride
    }
}
