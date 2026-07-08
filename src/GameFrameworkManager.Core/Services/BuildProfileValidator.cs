using System.Text.RegularExpressions;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Validates GF-BUILD release profile metadata and rejects secrets, local paths, unsupported values, and malformed ids.
/// </summary>
public sealed partial class BuildProfileValidator
{
    /// <summary>Redacted diagnostic value used for unsafe metadata.</summary>
    public const string Redacted = "[redacted]";

    private static readonly IReadOnlySet<string> RequiredFieldSet = new HashSet<string>(
        BuildProfileSchema.RequiredFields,
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedBuildModeSet = new HashSet<string>(
        BuildProfileSchema.SupportedBuildModes,
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedChannelSet = new HashSet<string>(
        BuildProfileSchema.SupportedChannels,
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedEnvironmentSet = new HashSet<string>(
        BuildProfileSchema.SupportedEnvironments,
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedTargetPlatformSet = new HashSet<string>(
        BuildProfileSchema.SupportedTargetPlatforms,
        StringComparer.Ordinal);

    private static readonly IReadOnlyList<string> UnsafeFieldNameFragments =
    [
        "secret",
        "token",
        "credential",
        "password",
        "auth",
        "cookie",
        "privatekey",
        "private_key",
        "serviceaccount",
        "service_account",
        "apikey",
        "api_key"
    ];

    /// <summary>Validates a profile created in code where all first-class fields are assumed present.</summary>
    public BuildProfileValidationReport Validate(BuildProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return Validate(profile, RequiredFieldSet);
    }

    /// <summary>Validates a profile with explicit field presence collected by the JSON parser.</summary>
    public BuildProfileValidationReport Validate(BuildProfile profile, IReadOnlySet<string> presentFields)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(presentFields);

        var issues = new List<BuildProfileIssue>();
        foreach (var requiredField in BuildProfileSchema.RequiredFields)
        {
            if (!presentFields.Contains(requiredField))
            {
                issues.Add(Issue(
                    "gf.build.profile.missing_field",
                    BuildProfileIssueSeverity.Blocking,
                    requiredField,
                    "Build profile is missing a required field.",
                    "Add the missing field to the release profile metadata.",
                    FieldContext(requiredField)));
            }
        }

        ValidateRequiredIdentifier(BuildProfileSchema.ProfileIdField, profile.ProfileId, issues);
        ValidateTargetPlatform(profile.TargetPlatform, issues);
        ValidateSupportedValue(BuildProfileSchema.BuildModeField, profile.BuildMode, SupportedBuildModeSet, issues);
        ValidateSupportedValue(BuildProfileSchema.ChannelField, profile.Channel, SupportedChannelSet, issues);
        ValidateSupportedValue(BuildProfileSchema.EnvironmentField, profile.Environment, SupportedEnvironmentSet, issues);
        ValidatePackageList(BuildProfileSchema.SelectedOptionalPackagesField, profile.SelectedOptionalPackages, issues);
        ValidatePackageList(BuildProfileSchema.SelectedPlatformSdkPackagesField, profile.SelectedPlatformSdkPackages, issues);
        ValidateAppVersion(profile.AppVersion, issues);
        ValidateBuildNumber(profile.BuildNumber, issues);
        ValidateResourceManifestVersion(profile.ResourceManifestVersion, issues);
        ValidateOptionalIdentifier(BuildProfileSchema.SigningProfileIdField, profile.SigningProfileId, issues);
        ValidateUnsafeKnownValues(profile, issues);

        return BuildProfileValidationReport.FromIssues(issues);
    }

    /// <summary>Returns true when a metadata field name implies credentials or other forbidden secrets.</summary>
    public static bool ContainsUnsafeFieldName(string? fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return false;
        }

        var normalized = fieldName.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        return UnsafeFieldNameFragments.Any(fragment => normalized.Contains(fragment, StringComparison.Ordinal));
    }

    /// <summary>Returns true when a value contains credentials, service tokens, signing material, or machine-local absolute paths.</summary>
    public static bool ContainsUnsafeValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        var lower = trimmed.ToLowerInvariant();
        if (IsMachineLocalPath(trimmed))
        {
            return true;
        }

        return lower.Contains("bearer ", StringComparison.Ordinal) ||
               lower.Contains("basic ", StringComparison.Ordinal) ||
               lower.Contains("password", StringComparison.Ordinal) ||
               lower.Contains("secret", StringComparison.Ordinal) ||
               lower.Contains("token=", StringComparison.Ordinal) ||
               lower.Contains("auth=", StringComparison.Ordinal) ||
               lower.Contains("credential", StringComparison.Ordinal) ||
               lower.Contains("private key", StringComparison.Ordinal) ||
               lower.Contains("begin private key", StringComparison.Ordinal) ||
               lower.Contains("service_account", StringComparison.Ordinal) ||
               lower.Contains("service-account", StringComparison.Ordinal) ||
               lower.Contains(".p12", StringComparison.Ordinal) ||
               lower.Contains(".p8", StringComparison.Ordinal) ||
               lower.Contains(".mobileprovision", StringComparison.Ordinal) ||
               lower.StartsWith("sk-", StringComparison.Ordinal);
    }

    /// <summary>Sanitizes diagnostic values before they are attached to issue context.</summary>
    public static string SanitizeDiagnosticValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return ContainsUnsafeValue(value) ? Redacted : value.Trim();
    }

    private static void ValidateRequiredIdentifier(string fieldName, string value, List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(fieldName, value, issues);
        if (string.IsNullOrWhiteSpace(value) || ContainsUnsafeValue(value))
        {
            return;
        }

        if (!ProfileIdRegex().IsMatch(value))
        {
            issues.Add(InvalidIdentifier(fieldName, value));
        }
    }

    private static void ValidateOptionalIdentifier(string fieldName, string? value, List<BuildProfileIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (ContainsUnsafeValue(value))
        {
            issues.Add(UnsafeValue(fieldName));
            return;
        }

        if (!ProfileIdRegex().IsMatch(value))
        {
            issues.Add(InvalidIdentifier(fieldName, value));
        }
    }

    private static void ValidateTargetPlatform(string targetPlatform, List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(BuildProfileSchema.TargetPlatformField, targetPlatform, issues);
        if (string.IsNullOrWhiteSpace(targetPlatform) || ContainsUnsafeValue(targetPlatform))
        {
            return;
        }

        if (!PackageIdRegex().IsMatch(targetPlatform))
        {
            issues.Add(InvalidIdentifier(BuildProfileSchema.TargetPlatformField, targetPlatform));
            return;
        }

        if (!SupportedTargetPlatformSet.Contains(targetPlatform))
        {
            issues.Add(Issue(
                "gf.build.profile.unknown_target_platform",
                BuildProfileIssueSeverity.Warning,
                BuildProfileSchema.TargetPlatformField,
                "Build profile target platform is syntactically valid but not in the first supported platform list.",
                "Keep this as data only; later GF-BUILD preflight must require a target-platform ADR before export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = BuildProfileSchema.TargetPlatformField,
                    ["actual_value"] = SanitizeDiagnosticValue(targetPlatform)
                }));
        }
    }

    private static void ValidateSupportedValue(
        string fieldName,
        string value,
        IReadOnlySet<string> supportedValues,
        List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(fieldName, value, issues);
        if (string.IsNullOrWhiteSpace(value) || ContainsUnsafeValue(value))
        {
            return;
        }

        if (!supportedValues.Contains(value))
        {
            issues.Add(Issue(
                "gf.build.profile.unsupported_value",
                BuildProfileIssueSeverity.Blocking,
                fieldName,
                "Build profile contains an unsupported field value.",
                "Use one of the supported GF-BUILD schema values.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = fieldName,
                    ["actual_value"] = SanitizeDiagnosticValue(value),
                    ["supported_values"] = string.Join(",", supportedValues.Order(StringComparer.Ordinal))
                }));
        }
    }

    private static void ValidatePackageList(string fieldName, IReadOnlyList<string> packageIds, List<BuildProfileIssue> issues)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < packageIds.Count; index++)
        {
            var packageId = packageIds[index];
            var itemField = $"{fieldName}[{index}]";
            ValidateRequiredPlainValue(itemField, packageId, issues);
            if (string.IsNullOrWhiteSpace(packageId) || ContainsUnsafeValue(packageId))
            {
                continue;
            }

            if (!PackageIdRegex().IsMatch(packageId))
            {
                issues.Add(Issue(
                    "gf.build.profile.invalid_package_id",
                    BuildProfileIssueSeverity.Blocking,
                    itemField,
                    "Build profile package id is malformed.",
                    "Use lowercase package ids containing only letters, numbers, dots, underscores, and hyphens.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = itemField,
                        ["actual_value"] = SanitizeDiagnosticValue(packageId)
                    }));
                continue;
            }

            if (!seen.Add(packageId))
            {
                issues.Add(Issue(
                    "gf.build.profile.duplicate_package_id",
                    BuildProfileIssueSeverity.Blocking,
                    itemField,
                    "Build profile contains a duplicate package id.",
                    "Remove duplicate package ids so the build preflight can produce deterministic package state.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = itemField,
                        ["actual_value"] = SanitizeDiagnosticValue(packageId)
                    }));
            }
        }
    }

    private static void ValidateAppVersion(string value, List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(BuildProfileSchema.AppVersionField, value, issues);
        if (string.IsNullOrWhiteSpace(value) || ContainsUnsafeValue(value))
        {
            return;
        }

        if (!AppVersionRegex().IsMatch(value))
        {
            issues.Add(Issue(
                "gf.build.profile.invalid_version",
                BuildProfileIssueSeverity.Blocking,
                BuildProfileSchema.AppVersionField,
                "Build profile app version is not a supported version value.",
                "Use a semantic version such as 1.0.0 or 1.0.0-beta.1.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = BuildProfileSchema.AppVersionField,
                    ["actual_value"] = SanitizeDiagnosticValue(value)
                }));
        }
    }

    private static void ValidateBuildNumber(string value, List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(BuildProfileSchema.BuildNumberField, value, issues);
        if (string.IsNullOrWhiteSpace(value) || ContainsUnsafeValue(value))
        {
            return;
        }

        if (!StableBuildTokenRegex().IsMatch(value))
        {
            issues.Add(Issue(
                "gf.build.profile.invalid_build_number",
                BuildProfileIssueSeverity.Blocking,
                BuildProfileSchema.BuildNumberField,
                "Build profile build number is malformed.",
                "Use a stable build number or build id token without whitespace or path separators.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = BuildProfileSchema.BuildNumberField,
                    ["actual_value"] = SanitizeDiagnosticValue(value)
                }));
        }
    }

    private static void ValidateResourceManifestVersion(string value, List<BuildProfileIssue> issues)
    {
        ValidateRequiredPlainValue(BuildProfileSchema.ResourceManifestVersionField, value, issues);
        if (string.IsNullOrWhiteSpace(value) || ContainsUnsafeValue(value))
        {
            return;
        }

        if (!StableBuildTokenRegex().IsMatch(value))
        {
            issues.Add(Issue(
                "gf.build.profile.invalid_resource_manifest_version",
                BuildProfileIssueSeverity.Blocking,
                BuildProfileSchema.ResourceManifestVersionField,
                "Build profile resource manifest version is malformed.",
                "Use a stable resource manifest version token without whitespace or path separators.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = BuildProfileSchema.ResourceManifestVersionField,
                    ["actual_value"] = SanitizeDiagnosticValue(value)
                }));
        }
    }

    private static void ValidateRequiredPlainValue(string fieldName, string? value, List<BuildProfileIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add(Issue(
                "gf.build.profile.blank_value",
                BuildProfileIssueSeverity.Blocking,
                fieldName,
                "Build profile field is required and cannot be blank.",
                "Fill the required profile field before running GF-BUILD.",
                FieldContext(fieldName)));
            return;
        }

        if (ContainsUnsafeValue(value))
        {
            issues.Add(UnsafeValue(fieldName));
        }
    }

    private static void ValidateUnsafeKnownValues(BuildProfile profile, List<BuildProfileIssue> issues)
    {
        foreach (var pair in new[]
        {
            (BuildProfileSchema.ProfileIdField, profile.ProfileId),
            (BuildProfileSchema.TargetPlatformField, profile.TargetPlatform),
            (BuildProfileSchema.ChannelField, profile.Channel),
            (BuildProfileSchema.EnvironmentField, profile.Environment),
            (BuildProfileSchema.BuildModeField, profile.BuildMode),
            (BuildProfileSchema.AppVersionField, profile.AppVersion),
            (BuildProfileSchema.BuildNumberField, profile.BuildNumber),
            (BuildProfileSchema.ResourceManifestVersionField, profile.ResourceManifestVersion),
            (BuildProfileSchema.SigningProfileIdField, profile.SigningProfileId ?? string.Empty)
        })
        {
            if (ContainsUnsafeValue(pair.Item2) &&
                !issues.Any(issue => issue.Code == "gf.build.profile.unsafe_value" && issue.Field == pair.Item1))
            {
                issues.Add(UnsafeValue(pair.Item1));
            }
        }

        foreach (var package in profile.SelectedOptionalPackages.Select((value, index) => (value, index)))
        {
            var field = $"{BuildProfileSchema.SelectedOptionalPackagesField}[{package.index}]";
            if (ContainsUnsafeValue(package.value) &&
                !issues.Any(issue => issue.Code == "gf.build.profile.unsafe_value" && issue.Field == field))
            {
                issues.Add(UnsafeValue(field));
            }
        }

        foreach (var package in profile.SelectedPlatformSdkPackages.Select((value, index) => (value, index)))
        {
            var field = $"{BuildProfileSchema.SelectedPlatformSdkPackagesField}[{package.index}]";
            if (ContainsUnsafeValue(package.value) &&
                !issues.Any(issue => issue.Code == "gf.build.profile.unsafe_value" && issue.Field == field))
            {
                issues.Add(UnsafeValue(field));
            }
        }
    }

    private static bool IsMachineLocalPath(string value)
    {
        var normalized = value.Replace('\\', '/');
        if (normalized.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return normalized.StartsWith("~/", StringComparison.Ordinal) ||
               normalized.StartsWith("/", StringComparison.Ordinal) ||
               normalized.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
               WindowsAbsolutePathRegex().IsMatch(value);
    }

    private static BuildProfileIssue InvalidIdentifier(string fieldName, string value)
    {
        return Issue(
            "gf.build.profile.invalid_identifier",
            BuildProfileIssueSeverity.Blocking,
            fieldName,
            "Build profile identifier is malformed.",
            "Use lowercase ids containing only letters, numbers, dots, underscores, and hyphens.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["field_name"] = fieldName,
                ["actual_value"] = SanitizeDiagnosticValue(value)
            });
    }

    private static BuildProfileIssue UnsafeValue(string fieldName)
    {
        return Issue(
            "gf.build.profile.unsafe_value",
            BuildProfileIssueSeverity.Blocking,
            fieldName,
            "Build profile contains a secret-like or machine-local value.",
            "Remove credentials, tokens, auth headers, machine-local absolute paths, and signing material from committed profile metadata.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["field_name"] = SanitizeDiagnosticValue(fieldName),
                ["actual_value"] = Redacted
            });
    }

    private static BuildProfileIssue Issue(
        string code,
        BuildProfileIssueSeverity severity,
        string field,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildProfileIssue
        {
            Code = code,
            Severity = severity,
            Field = field,
            Message = message,
            Action = action,
            Context = context
        };
    }

    private static IReadOnlyDictionary<string, string> FieldContext(string fieldName)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field_name"] = SanitizeDiagnosticValue(fieldName)
        };
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex ProfileIdRegex();

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageIdRegex();

    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(?:[-+][A-Za-z0-9][A-Za-z0-9._-]*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex AppVersionRegex();

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex StableBuildTokenRegex();

    [GeneratedRegex("^[A-Za-z]:[\\\\/]", RegexOptions.CultureInvariant)]
    private static partial Regex WindowsAbsolutePathRegex();
}
