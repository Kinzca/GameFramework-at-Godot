namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# compatibility checks for future GF-NETWORK endpoint profiles.
/// </summary>
public static class VersionEndpointCompatibility
{
    private static readonly IReadOnlyList<string> RelatedAdrIds =
    [
        "ADR-0019",
        "ADR-0018",
        "ADR-0016"
    ];

    private static readonly IReadOnlyList<string> RelatedTraceabilityIds =
    [
        "TR-systems-index-025",
        "TR-systems-index-024",
        "TR-systems-index-017",
        "TR-game-concept-008"
    ];

    /// <summary>
    /// Checks whether a candidate endpoint profile can be activated by the current runtime identity.
    /// </summary>
    public static VersionCompatibilityResult Check(
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile,
        VersionEnvironmentPolicyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(endpointProfile);

        var issues = new List<VersionCompatibilityIssue>();
        AddEndpointChannelIssues(issues, current, endpointProfile);
        AddEndpointEnvironmentIssues(issues, current, endpointProfile, options);
        AddOptionalPlatformMismatch(issues, current, endpointProfile);
        AddMinimumAppMismatch(issues, current, endpointProfile);
        AddOptionalBuildMismatch(issues, current, endpointProfile);

        return issues.Count == 0
            ? VersionCompatibilityResult.Compatible("Endpoint compatibility check passed.")
            : VersionCompatibilityResult.FromIssues(
                issues,
                "Endpoint compatibility check failed.");
    }

    /// <summary>
    /// Creates sanitized diagnostics for endpoint compatibility failures.
    /// </summary>
    public static IReadOnlyList<FrameworkDiagnosticRecord> CreateDiagnostics(
        VersionEndpointProfile endpointProfile,
        VersionCompatibilityResult result)
    {
        ArgumentNullException.ThrowIfNull(endpointProfile);
        ArgumentNullException.ThrowIfNull(result);

        if (result.Issues.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        var diagnostics = new List<FrameworkDiagnosticRecord>();
        foreach (var issue in result.Issues)
        {
            var diagnosticCode = SanitizeDiagnosticCode(issue.Code);
            diagnostics.Add(new FrameworkDiagnosticRecord(
                issue.Severity switch
                {
                    VersionCompatibilitySeverity.Info => FrameworkDiagnosticSeverity.Info,
                    VersionCompatibilitySeverity.Warning => FrameworkDiagnosticSeverity.Warning,
                    VersionCompatibilitySeverity.Error => FrameworkDiagnosticSeverity.Error,
                    VersionCompatibilitySeverity.Critical => FrameworkDiagnosticSeverity.Critical,
                    _ => FrameworkDiagnosticSeverity.Error
                },
                diagnosticCode,
                "GF-VERSION",
                "Endpoint compatibility rejected",
                "GF-VERSION rejected an endpoint profile before any GF-NETWORK transport is opened.",
                [new FrameworkDiagnosticAction(
                    "Inspect endpoint profile",
                    "Compare endpoint id and environment against GF-VERSION channel/environment policy.",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["endpoint_id"] = Sanitize(endpointProfile.EndpointId),
                    ["environment_id"] = Sanitize(endpointProfile.Environment),
                    ["status"] = result.Status.ToString(),
                    ["issue_code"] = diagnosticCode
                },
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.ReleaseManager));
        }

        return diagnostics;
    }

    private static void AddEndpointChannelIssues(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile)
    {
        var runtimeChannel = NormalizePolicyValue(current.Channel);
        var endpointChannel = NormalizePolicyValue(endpointProfile.Channel);

        if (!VersionBuildInfoSchema.SupportedChannels.Contains(endpointChannel, StringComparer.Ordinal))
        {
            issues.Add(CreateIssue(
                "gf.version.endpoint.channel_unsupported",
                VersionBuildInfoSchema.ChannelField,
                string.Join("|", VersionBuildInfoSchema.SupportedChannels),
                endpointProfile.Channel,
                "Endpoint profile channel is not supported by GF-VERSION."));
            return;
        }

        if (!string.Equals(runtimeChannel, endpointChannel, StringComparison.Ordinal))
        {
            issues.Add(CreateIssue(
                "gf.version.endpoint.channel_mismatch",
                VersionBuildInfoSchema.ChannelField,
                runtimeChannel,
                endpointChannel,
                "Endpoint profile channel does not match the current runtime channel."));
        }
    }

    private static void AddEndpointEnvironmentIssues(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile,
        VersionEnvironmentPolicyOptions? options)
    {
        var policy = VersionEnvironmentPolicy.CheckEnvironmentAllowed(current, endpointProfile.Environment, options);
        if (!policy.Succeeded)
        {
            foreach (var issue in policy.Issues)
            {
                issues.Add(CreateIssue(
                    MapEnvironmentPolicyIssueCode(issue.Code),
                    VersionBuildInfoSchema.EnvironmentField,
                    issue.ExpectedValue,
                    issue.ActualValue,
                    "Endpoint profile environment is not allowed for the current runtime channel policy."));
            }

            return;
        }

        var runtimeEnvironment = NormalizePolicyValue(current.Environment);
        var endpointEnvironment = NormalizePolicyValue(endpointProfile.Environment);
        if (!string.Equals(runtimeEnvironment, endpointEnvironment, StringComparison.Ordinal))
        {
            issues.Add(CreateIssue(
                "gf.version.endpoint.environment_mismatch",
                VersionBuildInfoSchema.EnvironmentField,
                runtimeEnvironment,
                endpointEnvironment,
                "Endpoint profile environment does not match the active runtime environment."));
        }
    }

    private static void AddOptionalPlatformMismatch(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile)
    {
        if (string.IsNullOrWhiteSpace(endpointProfile.Platform) ||
            endpointProfile.Platform.Trim().Equals("*", StringComparison.Ordinal))
        {
            return;
        }

        var runtimePlatform = NormalizePolicyValue(current.Platform);
        var endpointPlatform = NormalizePolicyValue(endpointProfile.Platform);
        if (!string.Equals(runtimePlatform, endpointPlatform, StringComparison.Ordinal))
        {
            issues.Add(CreateIssue(
                "gf.version.endpoint.platform_mismatch",
                VersionBuildInfoSchema.PlatformField,
                runtimePlatform,
                endpointPlatform,
                "Endpoint profile platform does not match the current runtime platform."));
        }
    }

    private static void AddMinimumAppMismatch(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile)
    {
        if (string.IsNullOrWhiteSpace(endpointProfile.MinimumAppVersion))
        {
            return;
        }

        if (CompareVersionLike(current.AppVersion, endpointProfile.MinimumAppVersion) >= 0)
        {
            return;
        }

        issues.Add(CreateIssue(
            "gf.version.endpoint.minimum_app_too_high",
            "minimum_app_version",
            current.AppVersion,
            endpointProfile.MinimumAppVersion,
            "Endpoint profile requires a newer app version than the current runtime."));
    }

    private static void AddOptionalBuildMismatch(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionEndpointProfile endpointProfile)
    {
        AddExactOptionalMismatch(
            issues,
            "gf.version.endpoint.build_id_mismatch",
            VersionBuildInfoSchema.BuildIdField,
            current.BuildId,
            endpointProfile.BuildId,
            "Endpoint profile build id does not match the current runtime build id.");
        AddExactOptionalMismatch(
            issues,
            "gf.version.endpoint.config_build_mismatch",
            VersionBuildInfoSchema.ConfigBuildIdField,
            current.ConfigBuildId,
            endpointProfile.ConfigBuildId,
            "Endpoint profile config build id does not match the current runtime config build id.");

        if (endpointProfile.MinimumBuildNumber is null)
        {
            return;
        }

        if (current.BuildNumber is not null && current.BuildNumber >= endpointProfile.MinimumBuildNumber)
        {
            return;
        }

        issues.Add(CreateIssue(
            "gf.version.endpoint.minimum_build_number_too_high",
            "minimum_build_number",
            current.BuildNumber?.ToString() ?? string.Empty,
            endpointProfile.MinimumBuildNumber.Value.ToString(),
            "Endpoint profile requires a newer build number than the current runtime."));
    }

    private static void AddExactOptionalMismatch(
        List<VersionCompatibilityIssue> issues,
        string code,
        string fieldName,
        string expectedValue,
        string? actualValue,
        string message)
    {
        if (string.IsNullOrWhiteSpace(actualValue))
        {
            return;
        }

        if (string.Equals(expectedValue.Trim(), actualValue.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        issues.Add(CreateIssue(code, fieldName, expectedValue, actualValue, message));
    }

    private static VersionCompatibilityIssue CreateIssue(
        string code,
        string fieldName,
        string? expectedValue,
        string? actualValue,
        string message)
    {
        return new VersionCompatibilityIssue(
            code,
            VersionCompatibilitySeverity.Error,
            Sanitize(fieldName),
            Sanitize(expectedValue),
            Sanitize(actualValue),
            VersionCompatibilityImpact.BlocksEndpointActivation,
            message);
    }

    private static string MapEnvironmentPolicyIssueCode(string code)
    {
        return code switch
        {
            "gf.version.channel.unsupported" => "gf.version.endpoint.runtime_channel_unsupported",
            "gf.version.environment.unsupported" => "gf.version.endpoint.environment_unsupported",
            "gf.version.environment.disallowed_for_channel" => "gf.version.endpoint.environment_disallowed_for_channel",
            _ => "gf.version.endpoint.environment_policy_rejected"
        };
    }

    private static int CompareVersionLike(string currentVersion, string minimumVersion)
    {
        var currentSegments = ReadLeadingNumberSegments(currentVersion);
        var minimumSegments = ReadLeadingNumberSegments(minimumVersion);
        if (currentSegments.Count == 0 || minimumSegments.Count == 0)
        {
            return string.Compare(currentVersion.Trim(), minimumVersion.Trim(), StringComparison.Ordinal);
        }

        var count = Math.Max(currentSegments.Count, minimumSegments.Count);
        for (var index = 0; index < count; index++)
        {
            var current = index < currentSegments.Count ? currentSegments[index] : 0;
            var minimum = index < minimumSegments.Count ? minimumSegments[index] : 0;
            var comparison = current.CompareTo(minimum);
            if (comparison != 0)
            {
                return comparison;
            }
        }

        return 0;
    }

    private static IReadOnlyList<int> ReadLeadingNumberSegments(string version)
    {
        var segments = new List<int>();
        foreach (var token in version.Trim().Split(new[] { '.', '-', '+', '_' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var length = 0;
            while (length < token.Length && char.IsDigit(token[length]))
            {
                length++;
            }

            if (length == 0)
            {
                break;
            }

            if (int.TryParse(token.AsSpan(0, length), out var value))
            {
                segments.Add(value);
            }
        }

        return segments;
    }

    private static string NormalizePolicyValue(string value)
    {
        return value.Trim().ToLowerInvariant();
    }

    private static string SanitizeDiagnosticCode(string code)
    {
        return VersionBuildInfoSanitizer.SanitizeDiagnosticCode(code, "gf.version.endpoint.compatibility_failed");
    }

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var sanitized = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(value);
        return LooksLikeRemoteEndpointValue(sanitized) ? VersionBuildInfoSanitizer.Redacted : sanitized;
    }

    private static bool LooksLikeRemoteEndpointValue(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("://", StringComparison.Ordinal) ||
               value.Contains("?token=", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("access_token", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("cookie=", StringComparison.OrdinalIgnoreCase);
    }
}
