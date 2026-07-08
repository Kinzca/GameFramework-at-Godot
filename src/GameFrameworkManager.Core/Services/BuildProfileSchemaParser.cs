using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Parses persisted GF-BUILD release profile JSON without invoking build, export, runtime, or platform SDK APIs.
/// </summary>
public sealed class BuildProfileSchemaParser
{
    private readonly BuildProfileValidator _validator;

    /// <summary>Creates a parser with the default profile validator.</summary>
    public BuildProfileSchemaParser()
        : this(new BuildProfileValidator())
    {
    }

    /// <summary>Creates a parser with an explicit validator.</summary>
    public BuildProfileSchemaParser(BuildProfileValidator validator)
    {
        _validator = validator;
    }

    /// <summary>Parses and validates a release profile JSON document.</summary>
    public BuildProfileParseResult ParseJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Failure(Issue(
                "gf.build.profile.invalid_json",
                BuildProfileIssueSeverity.Blocking,
                string.Empty,
                "Build profile JSON is blank or malformed.",
                "Regenerate or edit the build profile JSON before running GF-BUILD.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["reason"] = "blank"
                }));
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return Failure(Issue(
                "gf.build.profile.invalid_json",
                BuildProfileIssueSeverity.Blocking,
                string.Empty,
                "Build profile JSON is malformed.",
                "Regenerate or edit the build profile JSON before running GF-BUILD.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["reason"] = "parse_error"
                }));
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Failure(Issue(
                    "gf.build.profile.invalid_schema",
                    BuildProfileIssueSeverity.Blocking,
                    string.Empty,
                    "Build profile root must be a JSON object.",
                    "Replace the profile root with an object containing the GF-BUILD profile fields.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["expected_root"] = "object"
                    }));
            }

            var parseIssues = new List<BuildProfileIssue>();
            var presentFields = new HashSet<string>(StringComparer.Ordinal);
            var root = document.RootElement;
            ScanUnknownAndUnsafeFields(root, parseIssues);

            var profile = new BuildProfile
            {
                ProfileId = ReadRequiredString(root, BuildProfileSchema.ProfileIdField, presentFields, parseIssues),
                TargetPlatform = ReadRequiredString(root, BuildProfileSchema.TargetPlatformField, presentFields, parseIssues),
                Channel = ReadRequiredString(root, BuildProfileSchema.ChannelField, presentFields, parseIssues),
                Environment = ReadRequiredString(root, BuildProfileSchema.EnvironmentField, presentFields, parseIssues),
                BuildMode = ReadRequiredString(root, BuildProfileSchema.BuildModeField, presentFields, parseIssues),
                IncludeProjectDefault = ReadRequiredBoolean(root, BuildProfileSchema.IncludeProjectDefaultField, presentFields, parseIssues),
                SelectedOptionalPackages = ReadRequiredStringArray(root, BuildProfileSchema.SelectedOptionalPackagesField, presentFields, parseIssues),
                SelectedPlatformSdkPackages = ReadRequiredStringArray(root, BuildProfileSchema.SelectedPlatformSdkPackagesField, presentFields, parseIssues),
                AppVersion = ReadRequiredString(root, BuildProfileSchema.AppVersionField, presentFields, parseIssues),
                BuildNumber = ReadRequiredString(root, BuildProfileSchema.BuildNumberField, presentFields, parseIssues),
                ResourceManifestVersion = ReadRequiredString(root, BuildProfileSchema.ResourceManifestVersionField, presentFields, parseIssues),
                SigningProfileId = ReadOptionalString(root, BuildProfileSchema.SigningProfileIdField, presentFields, parseIssues)
            };

            var validationReport = _validator.Validate(profile, presentFields);
            var issues = parseIssues.Concat(validationReport.Issues).ToList();

            return new BuildProfileParseResult
            {
                Profile = profile,
                Report = BuildProfileValidationReport.FromIssues(issues)
            };
        }
    }

    private static BuildProfileParseResult Failure(BuildProfileIssue issue)
    {
        return new BuildProfileParseResult
        {
            Profile = null,
            Report = BuildProfileValidationReport.FromIssues([issue])
        };
    }

    private static void ScanUnknownAndUnsafeFields(JsonElement root, List<BuildProfileIssue> issues)
    {
        foreach (var property in root.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
        {
            var isKnown = BuildProfileSchema.KnownFields.Contains(property.Name);
            if (BuildProfileValidator.ContainsUnsafeFieldName(property.Name))
            {
                issues.Add(Issue(
                    "gf.build.profile.unsafe_field",
                    BuildProfileIssueSeverity.Blocking,
                    property.Name,
                    "Build profile metadata contains a secret-like field name.",
                    "Remove credentials, tokens, auth headers, cookies, keys, or signing secrets from committed profile metadata.",
                    RedactedContext(property.Name)));
            }

            if (!isKnown)
            {
                issues.Add(Issue(
                    "gf.build.profile.unknown_field",
                    BuildProfileIssueSeverity.Warning,
                    property.Name,
                    "Build profile metadata contains an unknown field.",
                    "Keep release profiles limited to the approved GF-BUILD schema unless a later story extends the contract.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = BuildProfileValidator.SanitizeDiagnosticValue(property.Name)
                    }));

                ScanUnknownValue(property.Name, property.Value, issues);
            }
        }
    }

    private static void ScanUnknownValue(string fieldName, JsonElement value, List<BuildProfileIssue> issues)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                AddUnsafeUnknownValue(fieldName, value.GetString(), issues);
                break;
            case JsonValueKind.Array:
                foreach (var item in value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        AddUnsafeUnknownValue(fieldName, item.GetString(), issues);
                    }
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in value.EnumerateObject())
                {
                    if (BuildProfileValidator.ContainsUnsafeFieldName(property.Name))
                    {
                        issues.Add(Issue(
                            "gf.build.profile.unsafe_field",
                            BuildProfileIssueSeverity.Blocking,
                            fieldName,
                            "Build profile metadata contains nested secret-like metadata.",
                            "Remove credentials, tokens, auth headers, cookies, keys, or signing secrets from committed profile metadata.",
                            RedactedContext(fieldName)));
                    }

                    ScanUnknownValue(fieldName, property.Value, issues);
                }

                break;
        }
    }

    private static void AddUnsafeUnknownValue(string fieldName, string? value, List<BuildProfileIssue> issues)
    {
        if (!BuildProfileValidator.ContainsUnsafeValue(value))
        {
            return;
        }

        issues.Add(Issue(
            "gf.build.profile.unsafe_value",
            BuildProfileIssueSeverity.Blocking,
            fieldName,
            "Build profile metadata contains a secret-like or machine-local value.",
            "Remove credentials, tokens, auth headers, machine-local absolute paths, and signing material from committed profile metadata.",
            RedactedContext(fieldName)));
    }

    private static string ReadRequiredString(
        JsonElement root,
        string fieldName,
        HashSet<string> presentFields,
        List<BuildProfileIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var value))
        {
            return string.Empty;
        }

        presentFields.Add(fieldName);
        if (value.ValueKind != JsonValueKind.String)
        {
            issues.Add(InvalidType(fieldName, "string"));
            return string.Empty;
        }

        return value.GetString() ?? string.Empty;
    }

    private static string? ReadOptionalString(
        JsonElement root,
        string fieldName,
        HashSet<string> presentFields,
        List<BuildProfileIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var value))
        {
            return null;
        }

        presentFields.Add(fieldName);
        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            issues.Add(InvalidType(fieldName, "string or null"));
            return null;
        }

        return value.GetString();
    }

    private static bool ReadRequiredBoolean(
        JsonElement root,
        string fieldName,
        HashSet<string> presentFields,
        List<BuildProfileIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var value))
        {
            return false;
        }

        presentFields.Add(fieldName);
        if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return value.GetBoolean();
        }

        issues.Add(InvalidType(fieldName, "boolean"));
        return false;
    }

    private static IReadOnlyList<string> ReadRequiredStringArray(
        JsonElement root,
        string fieldName,
        HashSet<string> presentFields,
        List<BuildProfileIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var value))
        {
            return [];
        }

        presentFields.Add(fieldName);
        if (value.ValueKind != JsonValueKind.Array)
        {
            issues.Add(InvalidType(fieldName, "array"));
            return [];
        }

        var values = new List<string>();
        var index = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                issues.Add(InvalidType($"{fieldName}[{index}]", "string"));
            }
            else
            {
                values.Add(item.GetString() ?? string.Empty);
            }

            index++;
        }

        return values;
    }

    private static BuildProfileIssue InvalidType(string fieldName, string expectedType)
    {
        return Issue(
            "gf.build.profile.invalid_type",
            BuildProfileIssueSeverity.Blocking,
            fieldName,
            "Build profile field has an invalid JSON type.",
            "Regenerate the profile using the approved GF-BUILD schema.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["field_name"] = BuildProfileValidator.SanitizeDiagnosticValue(fieldName),
                ["expected_type"] = expectedType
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

    private static IReadOnlyDictionary<string, string> RedactedContext(string fieldName)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["field_name"] = BuildProfileValidator.SanitizeDiagnosticValue(fieldName),
            ["actual_value"] = BuildProfileValidator.Redacted
        };
    }
}
