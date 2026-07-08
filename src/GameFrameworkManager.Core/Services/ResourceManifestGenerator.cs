using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Generates GF-RESOURCE baseline manifests from a validated GF-BUILD profile and local catalog inputs.
/// </summary>
public sealed partial class ResourceManifestGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly IReadOnlySet<string> SupportedLogicalTypes = new HashSet<string>(
        ["generic", "scene", "ui", "config", "audio", "prefab"],
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedLoadModes = new HashSet<string>(
        ["synchronous", "threaded", "deferred_synchronous"],
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedCachePolicies = new HashSet<string>(
        ["none", "scene_transition", "session", "permanent"],
        StringComparer.Ordinal);

    private static readonly IReadOnlySet<string> SupportedSources = new HashSet<string>(
        ["built_in", "editor_authored", "generated_config"],
        StringComparer.Ordinal);

    /// <summary>Generates or refreshes the baseline resource manifest for a selected build profile.</summary>
    public ResourceManifestGenerationResult Generate(
        BuildProfile profile,
        ResourceManifestGenerationOptions options,
        IEnumerable<ResourceManifestCatalogEntryDefinition> catalogEntries)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(catalogEntries);

        var profileReport = new BuildProfileValidator().Validate(profile);
        if (!profileReport.CanContinue)
        {
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.InvalidProfile,
                OutputPath = BuildProfileValidator.SanitizeDiagnosticValue(options.OutputPath),
                Issues = profileReport.Issues.Select(ToGenerationIssue).ToArray()
            };
        }

        var schemaIssue = ValidateGenerationInputs(profile, options);
        if (schemaIssue is not null)
        {
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.InvalidProfile,
                OutputPath = BuildProfileValidator.SanitizeDiagnosticValue(options.OutputPath),
                Issues = [schemaIssue]
            };
        }

        if (!TryResolveOutputPath(options, out var outputFilePath, out var relativeOutputPath, out var pathIssue))
        {
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.UnsafeOutputPath,
                OutputPath = BuildProfileValidator.SanitizeDiagnosticValue(options.OutputPath),
                Issues = [pathIssue!]
            };
        }

        var entries = ValidateCatalogEntries(options, catalogEntries.ToArray(), out var catalogIssues);
        if (catalogIssues.Count > 0)
        {
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.InvalidCatalog,
                OutputPath = relativeOutputPath!,
                Issues = catalogIssues
            };
        }

        var manifest = CreateManifest(profile, options, entries);
        var json = JsonSerializer.Serialize(manifest, JsonOptions) + Environment.NewLine;
        if (!TryReadExistingOutput(outputFilePath, relativeOutputPath!, out var existingJson, out var readIssue))
        {
            return BuildIoFailureResult(relativeOutputPath!, manifest, json, readIssue!);
        }

        if (existingJson is not null &&
            string.Equals(existingJson, json, StringComparison.Ordinal))
        {
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.Unchanged,
                OutputPath = relativeOutputPath!,
                Json = json,
                Manifest = manifest,
                Changed = false
            };
        }

        try
        {
            var directory = Path.GetDirectoryName(outputFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(outputFilePath, json, Encoding.UTF8);
            return new ResourceManifestGenerationResult
            {
                Status = ResourceManifestGenerationStatus.Generated,
                OutputPath = relativeOutputPath!,
                Json = json,
                Manifest = manifest,
                Changed = true
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return BuildIoFailureResult(
                relativeOutputPath!,
                manifest,
                json,
                IoFailureIssue(relativeOutputPath!, ex.GetType().Name));
        }
    }

    private static BaselineResourceManifest CreateManifest(
        BuildProfile profile,
        ResourceManifestGenerationOptions options,
        IReadOnlyList<ResourceManifestCatalogEntry> entries)
    {
        var packageEntries = entries
            .GroupBy(entry => entry.PackageId, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => CreatePackageEntry(group.Key, group.OrderBy(entry => entry.ResourceKey, StringComparer.Ordinal).ToArray()))
            .ToArray();

        return new BaselineResourceManifest
        {
            ManifestFormatVersion = ResourceManifestGenerationOptions.CurrentManifestFormatVersion,
            AppVersion = profile.AppVersion.Trim(),
            ResourceManifestVersion = profile.ResourceManifestVersion.Trim(),
            BuildId = ResolveBuildId(profile, options),
            ConfigBuildId = options.ConfigBuildId.Trim(),
            Channel = profile.Channel.Trim(),
            Platform = profile.TargetPlatform.Trim(),
            MinimumAppVersion = string.IsNullOrWhiteSpace(options.MinimumAppVersion) ? null : options.MinimumAppVersion.Trim(),
            CatalogEntries = entries.OrderBy(entry => entry.ResourceKey, StringComparer.Ordinal).ToArray(),
            PackageEntries = packageEntries
        };
    }

    private static ResourceManifestPackageEntry CreatePackageEntry(
        string packageId,
        IReadOnlyList<ResourceManifestCatalogEntry> entries)
    {
        var identityBuilder = new StringBuilder();
        foreach (var entry in entries)
        {
            identityBuilder
                .Append(entry.ResourceKey)
                .Append('|')
                .Append(entry.BaselinePath)
                .Append('|')
                .Append(entry.ContentHash)
                .Append('\n');
        }

        return new ResourceManifestPackageEntry
        {
            PackageId = packageId,
            Baseline = true,
            ResourceCount = entries.Count,
            SizeBytes = entries.Sum(entry => entry.SizeBytes),
            ContentHash = Sha256Hex(Encoding.UTF8.GetBytes(identityBuilder.ToString()))
        };
    }

    private static IReadOnlyList<ResourceManifestCatalogEntry> ValidateCatalogEntries(
        ResourceManifestGenerationOptions options,
        IReadOnlyList<ResourceManifestCatalogEntryDefinition> definitions,
        out IReadOnlyList<ResourceManifestGenerationIssue> issues)
    {
        var repositoryRoot = string.IsNullOrWhiteSpace(options.RepositoryRoot)
            ? Directory.GetCurrentDirectory()
            : Path.GetFullPath(options.RepositoryRoot);
        var defaultPackageId = NormalizePackageId(options.DefaultPackageId, "defaultPackageId", out var packageIssue);
        var issueList = new List<ResourceManifestGenerationIssue>();
        if (packageIssue is not null)
        {
            issueList.Add(packageIssue);
        }

        if (definitions.Count == 0)
        {
            issueList.Add(Issue(
                "gf.build.resource_manifest.catalog_empty",
                "catalogEntries",
                "Baseline resource manifest catalog cannot be empty.",
                "Provide at least one local bundled resource entry before generating the manifest.",
                new Dictionary<string, string>(StringComparer.Ordinal)));
        }

        var keyCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            var key = NormalizeResourceKey(definition.ResourceKey, "resourceKey", issueList);
            if (key is not null)
            {
                keyCounts[key] = keyCounts.GetValueOrDefault(key) + 1;
            }
        }

        foreach (var duplicate in keyCounts.Where(pair => pair.Value > 1).Select(pair => pair.Key).Order(StringComparer.Ordinal))
        {
            issueList.Add(Issue(
                "gf.build.resource_manifest.duplicate_resource_key",
                "resourceKey",
                "Duplicate resource key is not allowed in a baseline resource manifest.",
                "Assign each baseline resource a unique stable key.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["resource_key"] = duplicate
                }));
        }

        var entries = new List<ResourceManifestCatalogEntry>();
        foreach (var definition in definitions)
        {
            var beforeCount = issueList.Count;
            var resourceKey = NormalizeResourceKey(definition.ResourceKey, "resourceKey", issueList);
            var logicalType = NormalizeEnumLike(
                definition.LogicalType,
                "logicalType",
                "gf.build.resource_manifest.logical_type_invalid",
                SupportedLogicalTypes,
                issueList);
            var loadMode = NormalizeEnumLike(
                definition.LoadMode,
                "loadMode",
                "gf.build.resource_manifest.load_mode_invalid",
                SupportedLoadModes,
                issueList);
            var cachePolicy = NormalizeEnumLike(
                definition.CachePolicy,
                "cachePolicy",
                "gf.build.resource_manifest.cache_policy_invalid",
                SupportedCachePolicies,
                issueList);
            var source = NormalizeEnumLike(
                definition.Source,
                "source",
                "gf.build.resource_manifest.source_invalid",
                SupportedSources,
                issueList);
            var packageId = string.IsNullOrWhiteSpace(definition.PackageId)
                ? defaultPackageId
                : NormalizePackageId(definition.PackageId, "packageId", out packageIssue);
            if (packageIssue is not null)
            {
                issueList.Add(packageIssue);
            }

            var expectedType = NormalizePlainValue(
                definition.ExpectedType,
                "expectedType",
                "gf.build.resource_manifest.expected_type_invalid",
                issueList);
            var dependencies = NormalizeDependencies(definition.Dependencies, issueList);
            var path = NormalizeBaselinePath(repositoryRoot, definition.BaselinePath, resourceKey, issueList, out var filePath);

            if (beforeCount != issueList.Count ||
                resourceKey is null ||
                logicalType is null ||
                loadMode is null ||
                cachePolicy is null ||
                source is null ||
                packageId is null ||
                expectedType is null ||
                path is null ||
                filePath is null ||
                keyCounts.GetValueOrDefault(resourceKey) > 1)
            {
                continue;
            }

            var fileInfo = new FileInfo(filePath);
            entries.Add(new ResourceManifestCatalogEntry
            {
                ResourceKey = resourceKey,
                LogicalType = logicalType,
                BaselinePath = path,
                ExpectedType = expectedType,
                LoadMode = loadMode,
                CachePolicy = cachePolicy,
                Source = source,
                PackageId = packageId,
                ContentHash = Sha256File(filePath),
                SizeBytes = fileInfo.Length,
                Dependencies = dependencies,
                RequiredForBoot = definition.RequiredForBoot
            });
        }

        issues = issueList;
        return entries;
    }

    private static string? NormalizeResourceKey(
        string? value,
        string field,
        List<ResourceManifestGenerationIssue> issues)
    {
        var normalized = NormalizePlainValue(value, field, "gf.build.resource_manifest.resource_key_invalid", issues);
        if (normalized is null)
        {
            return null;
        }

        if (!ResourceKeyPattern().IsMatch(normalized))
        {
            issues.Add(Issue(
                "gf.build.resource_manifest.resource_key_invalid",
                field,
                "Resource key is malformed.",
                "Use lowercase stable ids containing letters, numbers, '.', '_' or '-'.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["resource_key"] = BuildProfileValidator.SanitizeDiagnosticValue(normalized)
                }));
            return null;
        }

        return normalized;
    }

    private static string? NormalizeEnumLike(
        string? value,
        string field,
        string code,
        IReadOnlySet<string> supportedValues,
        List<ResourceManifestGenerationIssue> issues)
    {
        var normalized = NormalizePlainValue(value, field, code, issues)?.ToLowerInvariant();
        if (normalized is null)
        {
            return null;
        }

        if (supportedValues.Contains(normalized))
        {
            return normalized;
        }

        issues.Add(Issue(
            code,
            field,
            "Resource manifest catalog value is not supported.",
            "Use one of the supported baseline manifest values.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["field_name"] = field,
                ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(normalized),
                ["supported_values"] = string.Join(",", supportedValues.Order(StringComparer.Ordinal))
            }));
        return null;
    }

    private static string? NormalizePackageId(
        string? value,
        string field,
        out ResourceManifestGenerationIssue? issue)
    {
        issue = null;
        if (string.IsNullOrWhiteSpace(value) || BuildProfileValidator.ContainsUnsafeValue(value))
        {
            issue = Issue(
                "gf.build.resource_manifest.package_id_invalid",
                field,
                "Resource manifest package id is blank or unsafe.",
                "Use a stable package id such as base or project_default.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(value)
                });
            return null;
        }

        var normalized = value.Trim();
        if (!PackageIdPattern().IsMatch(normalized))
        {
            issue = Issue(
                "gf.build.resource_manifest.package_id_invalid",
                field,
                "Resource manifest package id is malformed.",
                "Use lowercase letters, numbers, '.', '_' or '-'.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(normalized)
                });
            return null;
        }

        return normalized;
    }

    private static string? NormalizePlainValue(
        string? value,
        string field,
        string code,
        List<ResourceManifestGenerationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value) || BuildProfileValidator.ContainsUnsafeValue(value))
        {
            issues.Add(Issue(
                code,
                field,
                "Resource manifest catalog value is blank or unsafe.",
                "Use stable project-owned plain metadata values.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = field,
                    ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(value)
                }));
            return null;
        }

        return value.Trim();
    }

    private static IReadOnlyList<string> NormalizeDependencies(
        IReadOnlyList<string> dependencies,
        List<ResourceManifestGenerationIssue> issues)
    {
        var normalized = new List<string>();
        foreach (var dependency in dependencies)
        {
            var key = NormalizeResourceKey(dependency, "dependencies", issues);
            if (key is not null)
            {
                normalized.Add(key);
            }
        }

        return normalized.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    private static string? NormalizeBaselinePath(
        string repositoryRoot,
        string? baselinePath,
        string? resourceKey,
        List<ResourceManifestGenerationIssue> issues,
        out string? filePath)
    {
        filePath = null;
        if (string.IsNullOrWhiteSpace(baselinePath))
        {
            issues.Add(PathIssue(
                "gf.build.resource_manifest.baseline_path_empty",
                "baselinePath",
                resourceKey,
                baselinePath,
                "Baseline resource path is required.",
                "Provide a local res:// bundled resource path."));
            return null;
        }

        var normalized = baselinePath.Trim().Replace('\\', '/');
        if (!normalized.StartsWith("res://", StringComparison.Ordinal) ||
            normalized.Contains("://", StringComparison.Ordinal) && !normalized.StartsWith("res://", StringComparison.Ordinal) ||
            normalized["res://".Length..].Contains("://", StringComparison.Ordinal) ||
            normalized.StartsWith("user://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.Contains("/../", StringComparison.Ordinal) ||
            normalized.EndsWith("/..", StringComparison.Ordinal) ||
            normalized.Contains("../", StringComparison.Ordinal))
        {
            issues.Add(PathIssue(
                "gf.build.resource_manifest.baseline_path_unsafe",
                "baselinePath",
                resourceKey,
                normalized,
                "Baseline resource path is not a safe bundled res:// project path.",
                "Keep remote, patch, user, and absolute paths out of the baseline manifest."));
            return null;
        }

        var relativePath = normalized["res://".Length..];
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            issues.Add(PathIssue(
                "gf.build.resource_manifest.baseline_path_empty",
                "baselinePath",
                resourceKey,
                normalized,
                "Baseline resource path must include a project-local file.",
                "Provide a local res:// resource file path."));
            return null;
        }

        try
        {
            filePath = PathSafety.ResolveInside(repositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        }
        catch (InvalidDataException)
        {
            issues.Add(PathIssue(
                "gf.build.resource_manifest.baseline_path_unsafe",
                "baselinePath",
                resourceKey,
                normalized,
                "Baseline resource path escapes the project root.",
                "Use a normalized res:// path that stays inside the project."));
            return null;
        }

        if (!File.Exists(filePath))
        {
            issues.Add(PathIssue(
                "gf.build.resource_manifest.baseline_path_missing",
                "baselinePath",
                resourceKey,
                normalized,
                "Baseline resource path does not point to a local committed file.",
                "Create the file or update the baseline catalog path."));
            return null;
        }

        return normalized;
    }

    private static ResourceManifestGenerationIssue? ValidateGenerationInputs(
        BuildProfile profile,
        ResourceManifestGenerationOptions options)
    {
        foreach (var pair in new[]
        {
            ("configBuildId", options.ConfigBuildId),
            ("buildId", ResolveBuildId(profile, options)),
            ("manifestFormatVersion", ResourceManifestGenerationOptions.CurrentManifestFormatVersion)
        })
        {
            if (string.IsNullOrWhiteSpace(pair.Item2) || BuildProfileValidator.ContainsUnsafeValue(pair.Item2))
            {
                return Issue(
                    "gf.build.resource_manifest.unsafe_metadata",
                    pair.Item1,
                    "Resource manifest metadata input is blank, secret-like, or machine-local.",
                    "Use stable plain metadata values generated by GF-BUILD preflight.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = pair.Item1,
                        ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(pair.Item2)
                    });
            }
        }

        if (!string.IsNullOrWhiteSpace(options.MinimumAppVersion) &&
            BuildProfileValidator.ContainsUnsafeValue(options.MinimumAppVersion))
        {
            return Issue(
                "gf.build.resource_manifest.unsafe_metadata",
                "minimumAppVersion",
                "Resource manifest minimum app version is unsafe.",
                "Use a stable plain version value.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = "minimumAppVersion",
                    ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(options.MinimumAppVersion)
                });
        }

        foreach (var pair in new[]
        {
            ("channel", profile.Channel, BuildProfileSchema.SupportedChannels),
            ("environment", profile.Environment, BuildProfileSchema.SupportedEnvironments),
            ("platform", profile.TargetPlatform, BuildProfileSchema.SupportedTargetPlatforms),
            ("buildMode", profile.BuildMode, BuildProfileSchema.SupportedBuildModes)
        })
        {
            if (!pair.Item3.Contains(pair.Item2))
            {
                return Issue(
                    "gf.build.resource_manifest.unsupported_version_schema_value",
                    pair.Item1,
                    "Build profile value is not supported by the current GF-VERSION resource manifest schema.",
                    "Use a target/channel/environment/build mode supported by GF-VERSION or add a schema/version ADR before generating metadata.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = pair.Item1,
                        ["actual_value"] = BuildProfileValidator.SanitizeDiagnosticValue(pair.Item2),
                        ["supported_values"] = string.Join(",", pair.Item3.Order(StringComparer.Ordinal))
                    });
            }
        }

        return null;
    }

    private static bool TryResolveOutputPath(
        ResourceManifestGenerationOptions options,
        out string outputFilePath,
        out string? relativeOutputPath,
        out ResourceManifestGenerationIssue? issue)
    {
        outputFilePath = string.Empty;
        relativeOutputPath = null;
        issue = null;

        if (string.IsNullOrWhiteSpace(options.RepositoryRoot) ||
            string.IsNullOrWhiteSpace(options.OutputPath) ||
            Path.IsPathRooted(options.OutputPath) ||
            BuildProfileValidator.ContainsUnsafeValue(options.OutputPath))
        {
            issue = UnsafeOutputPathIssue(options.OutputPath);
            return false;
        }

        var repositoryRoot = Path.GetFullPath(options.RepositoryRoot);
        var candidate = Path.GetFullPath(Path.Combine(repositoryRoot, options.OutputPath.Replace('/', Path.DirectorySeparatorChar)));
        var relative = Path.GetRelativePath(repositoryRoot, candidate).Replace('\\', '/');
        if (relative.StartsWith("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(relative) ||
            relative.Contains("/../", StringComparison.Ordinal) ||
            string.Equals(relative, "..", StringComparison.Ordinal) ||
            !relative.StartsWith("addons/game_framework/generated/resource/", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(Path.GetFileName(candidate)))
        {
            issue = UnsafeOutputPathIssue(options.OutputPath);
            return false;
        }

        outputFilePath = candidate;
        relativeOutputPath = relative;
        return true;
    }

    private static bool TryReadExistingOutput(
        string outputFilePath,
        string relativeOutputPath,
        out string? existingJson,
        out ResourceManifestGenerationIssue? issue)
    {
        existingJson = null;
        issue = null;
        if (!File.Exists(outputFilePath))
        {
            return true;
        }

        try
        {
            existingJson = File.ReadAllText(outputFilePath);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            issue = IoFailureIssue(relativeOutputPath, ex.GetType().Name);
            return false;
        }
    }

    private static ResourceManifestGenerationResult BuildIoFailureResult(
        string relativeOutputPath,
        BaselineResourceManifest manifest,
        string json,
        ResourceManifestGenerationIssue issue)
    {
        return new ResourceManifestGenerationResult
        {
            Status = ResourceManifestGenerationStatus.WriteFailed,
            OutputPath = relativeOutputPath,
            Manifest = manifest,
            Json = json,
            Changed = false,
            Issues = [issue]
        };
    }

    private static string ResolveBuildId(BuildProfile profile, ResourceManifestGenerationOptions options)
    {
        return string.IsNullOrWhiteSpace(options.BuildId)
            ? $"{profile.ProfileId.Trim()}-{profile.BuildNumber.Trim()}"
            : options.BuildId.Trim();
    }

    private static string Sha256File(string filePath)
    {
        return Sha256Hex(File.ReadAllBytes(filePath));
    }

    private static string Sha256Hex(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static ResourceManifestGenerationIssue UnsafeOutputPathIssue(string outputPath)
    {
        return Issue(
            "gf.build.resource_manifest.unsafe_output_path",
            "outputPath",
            "Resource manifest output path is unsafe.",
            "Use a repository-relative output path inside addons/game_framework/generated/resource.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["output_path"] = BuildProfileValidator.SanitizeDiagnosticValue(outputPath)
            });
    }

    private static ResourceManifestGenerationIssue IoFailureIssue(string relativeOutputPath, string exceptionType)
    {
        return Issue(
            "gf.build.resource_manifest.write_failed",
            "outputPath",
            "Resource manifest could not be read or written.",
            "Check that the output path is a writable file path inside the repository.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["output_path"] = relativeOutputPath,
                ["exception_type"] = exceptionType
            });
    }

    private static ResourceManifestGenerationIssue PathIssue(
        string code,
        string field,
        string? resourceKey,
        string? path,
        string message,
        string action)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["path"] = BuildProfileValidator.SanitizeDiagnosticValue(path)
        };
        if (!string.IsNullOrWhiteSpace(resourceKey))
        {
            context["resource_key"] = resourceKey.Trim();
        }

        return Issue(code, field, message, action, context);
    }

    private static ResourceManifestGenerationIssue ToGenerationIssue(BuildProfileIssue issue)
    {
        return new ResourceManifestGenerationIssue
        {
            Code = issue.Code,
            Severity = issue.Severity,
            Field = issue.Field,
            Message = issue.Message,
            Action = issue.Action,
            Context = issue.Context
        };
    }

    private static ResourceManifestGenerationIssue Issue(
        string code,
        string field,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new ResourceManifestGenerationIssue
        {
            Code = code,
            Severity = BuildProfileIssueSeverity.Blocking,
            Field = field,
            Message = message,
            Action = action,
            Context = context
        };
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex ResourceKeyPattern();

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$")]
    private static partial Regex PackageIdPattern();
}
