namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# compatibility checks for ADR-0017 resource manifest identities.
/// </summary>
public static class VersionResourceManifestCompatibility
{
    /// <summary>Gets the first supported resource manifest format version.</summary>
    public const string CurrentManifestFormatVersion = "manifest-v1";

    /// <summary>Gets resource manifest format versions accepted by the current GF-VERSION slice.</summary>
    public static IReadOnlyList<string> SupportedManifestFormatVersions { get; } =
    [
        "1",
        "v1",
        CurrentManifestFormatVersion
    ];

    /// <summary>
    /// Checks whether a candidate resource manifest can be used by the current runtime identity.
    /// </summary>
    public static VersionCompatibilityResult Check(
        FrameworkVersionInfo current,
        VersionResourceManifestInfo manifestInfo)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(manifestInfo);

        var issues = new List<VersionCompatibilityIssue>();

        AddUnsupportedManifestFormat(issues, manifestInfo);
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.app_version_mismatch",
            fieldName: VersionBuildInfoSchema.AppVersionField,
            expectedValue: current.AppVersion,
            actualValue: manifestInfo.AppVersion,
            message: "Resource manifest app version does not match the current runtime app version.");
        AddMinimumAppMismatch(issues, current, manifestInfo);
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.platform_mismatch",
            fieldName: VersionBuildInfoSchema.PlatformField,
            expectedValue: NormalizePolicyValue(current.Platform),
            actualValue: NormalizePolicyValue(manifestInfo.Platform),
            message: "Resource manifest platform does not match the current runtime platform.");
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.channel_mismatch",
            fieldName: VersionBuildInfoSchema.ChannelField,
            expectedValue: NormalizePolicyValue(current.Channel),
            actualValue: NormalizePolicyValue(manifestInfo.Channel),
            message: "Resource manifest channel does not match the current runtime channel.");
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.config_build_mismatch",
            fieldName: VersionBuildInfoSchema.ConfigBuildIdField,
            expectedValue: current.ConfigBuildId,
            actualValue: manifestInfo.ConfigBuildId,
            message: "Resource manifest config build id does not match the current runtime config build id.");
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.resource_version_mismatch",
            fieldName: VersionBuildInfoSchema.ResourceManifestVersionField,
            expectedValue: current.ResourceManifestVersion,
            actualValue: manifestInfo.ResourceManifestVersion,
            message: "Resource manifest version does not match the current runtime resource manifest version.");
        AddExactMismatch(
            issues,
            code: "gf.version.resource_manifest.build_id_mismatch",
            fieldName: VersionBuildInfoSchema.BuildIdField,
            expectedValue: current.BuildId,
            actualValue: manifestInfo.BuildId,
            message: "Resource manifest build id does not match the current runtime build id.");

        return issues.Count == 0
            ? VersionCompatibilityResult.Compatible("Resource manifest compatibility check passed.")
            : VersionCompatibilityResult.FromIssues(
                issues,
                "Resource manifest compatibility check failed.");
    }

    private static void AddUnsupportedManifestFormat(
        List<VersionCompatibilityIssue> issues,
        VersionResourceManifestInfo manifestInfo)
    {
        if (SupportedManifestFormatVersions.Contains(
                NormalizePolicyValue(manifestInfo.ManifestFormatVersion),
                StringComparer.Ordinal))
        {
            return;
        }

        issues.Add(CreateIssue(
            "gf.version.resource_manifest.format_unsupported",
            VersionBuildInfoSchema.SchemaVersionField,
            string.Join("|", SupportedManifestFormatVersions),
            manifestInfo.ManifestFormatVersion,
            "Resource manifest format version is not supported by GF-VERSION."));
    }

    private static void AddExactMismatch(
        List<VersionCompatibilityIssue> issues,
        string code,
        string fieldName,
        string expectedValue,
        string actualValue,
        string message)
    {
        if (string.Equals(expectedValue.Trim(), actualValue.Trim(), StringComparison.Ordinal))
        {
            return;
        }

        issues.Add(CreateIssue(code, fieldName, expectedValue, actualValue, message));
    }

    private static void AddMinimumAppMismatch(
        List<VersionCompatibilityIssue> issues,
        FrameworkVersionInfo current,
        VersionResourceManifestInfo manifestInfo)
    {
        if (string.IsNullOrWhiteSpace(manifestInfo.MinimumAppVersion))
        {
            return;
        }

        if (CompareVersionLike(current.AppVersion, manifestInfo.MinimumAppVersion) >= 0)
        {
            return;
        }

        issues.Add(CreateIssue(
            "gf.version.resource_manifest.minimum_app_too_high",
            "minimum_app_version",
            current.AppVersion,
            manifestInfo.MinimumAppVersion,
            "Resource manifest requires a newer app version than the current runtime."));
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
            VersionCompatibilityImpact.BlocksResourceActivation,
            message);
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

    private static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var sanitized = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(value);
        return LooksLikeRemoteResourceLocation(sanitized) ? VersionBuildInfoSanitizer.Redacted : sanitized;
    }

    private static bool LooksLikeRemoteResourceLocation(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("://", StringComparison.Ordinal);
    }
}
