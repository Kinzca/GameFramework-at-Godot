using GameFrameworkManager.Core.Models;
using System.IO.Compression;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Verifies that a real Godot export artifact is safe, present, non-empty, and located under the preflight output tree.
/// </summary>
public sealed class BuildExportArtifactVerifier
{
    private const string PreflightPrefix = "build/preflight/";

    /// <summary>Validates that an export output path is safe before Godot overwrites or creates the artifact.</summary>
    public IReadOnlyList<BuildCliCommandIssue> VerifyOutputPath(
        string repositoryRoot,
        string targetPlatform,
        string artifactPath)
    {
        return Verify(repositoryRoot, targetPlatform, artifactPath, requireArtifact: false);
    }

    /// <summary>Validates the exported artifact path and file evidence for the selected target platform.</summary>
    public IReadOnlyList<BuildCliCommandIssue> Verify(
        string repositoryRoot,
        string targetPlatform,
        string artifactPath)
    {
        return Verify(repositoryRoot, targetPlatform, artifactPath, requireArtifact: true);
    }

    private IReadOnlyList<BuildCliCommandIssue> Verify(
        string repositoryRoot,
        string targetPlatform,
        string artifactPath,
        bool requireArtifact)
    {
        var issues = new List<BuildCliCommandIssue>();
        var root = string.IsNullOrWhiteSpace(repositoryRoot)
            ? Path.GetFullPath(Directory.GetCurrentDirectory())
            : Path.GetFullPath(repositoryRoot);

        if (!TryResolveInside(root, artifactPath, out var fullPath, out var relativePath))
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_path_unsafe",
                "Export artifact path is blank, unsafe, absolute, or outside the repository.",
                "Use a repository-relative path under build/preflight/<platform>/.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["artifact_path"] = Sanitize(artifactPath)
                }));
            return issues;
        }

        var normalizedTarget = Sanitize(targetPlatform).ToLowerInvariant();
        var expectedPrefix = PreflightPrefix + normalizedTarget + "/";
        if (!relativePath.StartsWith(expectedPrefix, StringComparison.Ordinal))
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_path_outside_preflight",
                "Export artifact path is outside the target preflight artifact directory.",
                "Write real export artifacts under build/preflight/<platform>/.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["artifact_path"] = Sanitize(relativePath),
                    ["expected_prefix"] = expectedPrefix
                }));
        }

        if (!HasExpectedExtension(normalizedTarget, relativePath))
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_extension_mismatch",
                "Export artifact path extension does not match the Godot target platform convention.",
                "Use .exe for Windows, .zip for macOS/iOS, .apk for Android, or .x86_64 for Linux preflight artifacts.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["target_platform"] = normalizedTarget,
                    ["artifact_path"] = Sanitize(relativePath)
                }));
        }

        if (!requireArtifact)
        {
            return issues;
        }

        if (!File.Exists(fullPath))
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_missing",
                "Godot export did not produce the expected artifact file.",
                "Re-run export and keep the captured artifact path aligned with the selected preset.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["artifact_path"] = Sanitize(relativePath)
                }));
            return issues;
        }

        if (new FileInfo(fullPath).Length == 0)
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_empty",
                "Godot export produced an empty artifact file.",
                "Re-run export after fixing Godot/export-template errors.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["artifact_path"] = Sanitize(relativePath)
                }));
        }

        AddDesktopDotNetSidecarIssues(root, normalizedTarget, fullPath, relativePath, issues);
        AddMacosDotNetZipIssues(root, normalizedTarget, fullPath, relativePath, issues);

        return issues;
    }

    private static void AddMacosDotNetZipIssues(
        string repositoryRoot,
        string targetPlatform,
        string artifactFullPath,
        string artifactRelativePath,
        List<BuildCliCommandIssue> issues)
    {
        if (!targetPlatform.Equals("macos", StringComparison.Ordinal) ||
            !IsGodotDotNetProject(repositoryRoot))
        {
            return;
        }

        try
        {
            using var archive = ZipFile.OpenRead(artifactFullPath);
            var hasGodotSharp = archive.Entries.Any(entry => entry.FullName.EndsWith("/GodotSharp.dll", StringComparison.Ordinal));
            var hasProjectAssembly = archive.Entries.Any(entry => entry.FullName.EndsWith("/GameFramework-at-Godot.dll", StringComparison.Ordinal));
            if (hasGodotSharp && hasProjectAssembly)
            {
                return;
            }
        }
        catch (InvalidDataException)
        {
            issues.Add(Issue(
                "gf.build.real_export.artifact_zip_invalid",
                "Godot macOS export artifact is not a readable ZIP archive.",
                "Re-run macOS export and verify the artifact can be inspected before upload.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["artifact_path"] = Sanitize(artifactRelativePath)
                }));
            return;
        }

        issues.Add(Issue(
            "gf.build.real_export.artifact_dotnet_payload_missing",
            "Godot macOS export artifact is missing required .NET payload files.",
            "Run Godot export without redirecting stdout/stderr and verify the ZIP contains GodotSharp.dll and the project assembly.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["artifact_path"] = Sanitize(artifactRelativePath),
                ["required_files"] = "GodotSharp.dll,GameFramework-at-Godot.dll"
            }));
    }

    private static void AddDesktopDotNetSidecarIssues(
        string repositoryRoot,
        string targetPlatform,
        string artifactFullPath,
        string artifactRelativePath,
        List<BuildCliCommandIssue> issues)
    {
        if (targetPlatform is not ("linux" or "windows") ||
            !IsGodotDotNetProject(repositoryRoot))
        {
            return;
        }

        var artifactDirectory = Path.GetDirectoryName(artifactFullPath);
        if (string.IsNullOrWhiteSpace(artifactDirectory))
        {
            return;
        }

        var artifactName = Path.GetFileNameWithoutExtension(artifactFullPath);
        var pckPath = Path.Combine(artifactDirectory, artifactName + ".pck");
        var dataDirectory = FindDesktopDotNetDataDirectory(artifactDirectory, artifactName, targetPlatform);
        if (!File.Exists(pckPath) || new FileInfo(pckPath).Length == 0)
        {
            issues.Add(DotNetPayloadIssue(
                artifactRelativePath,
                targetPlatform,
                artifactName + ".pck"));
        }

        if (dataDirectory is null ||
            !File.Exists(Path.Combine(dataDirectory, "GodotSharp.dll")) ||
            !File.Exists(Path.Combine(dataDirectory, artifactName + ".dll")))
        {
            issues.Add(DotNetPayloadIssue(
                artifactRelativePath,
                targetPlatform,
                $"data_{artifactName}_{targetPlatform}_*/GodotSharp.dll,{artifactName}.dll"));
        }
    }

    private static string? FindDesktopDotNetDataDirectory(
        string artifactDirectory,
        string artifactName,
        string targetPlatform)
    {
        if (!Directory.Exists(artifactDirectory))
        {
            return null;
        }

        var targetToken = targetPlatform == "linux" ? "linuxbsd" : "windows";
        return Directory
            .EnumerateDirectories(artifactDirectory, $"data_{artifactName}_*", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(path => Path.GetFileName(path).Contains(targetToken, StringComparison.Ordinal));
    }

    private static BuildCliCommandIssue DotNetPayloadIssue(
        string artifactRelativePath,
        string targetPlatform,
        string requiredFiles)
    {
        return Issue(
            "gf.build.real_export.artifact_dotnet_payload_missing",
            "Godot .NET desktop export artifact is missing required sidecar payload files.",
            "Upload and verify the executable together with its .pck file and data_* .NET payload directory.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["artifact_path"] = Sanitize(artifactRelativePath),
                ["target_platform"] = Sanitize(targetPlatform),
                ["required_files"] = Sanitize(requiredFiles)
            });
    }

    private static bool IsGodotDotNetProject(string repositoryRoot)
    {
        var projectPath = Path.Combine(repositoryRoot, "GameFramework-at-Godot.csproj");
        return File.Exists(projectPath) &&
            File.ReadAllText(projectPath).Contains("Godot.NET.Sdk", StringComparison.Ordinal);
    }

    private static bool HasExpectedExtension(string targetPlatform, string relativePath)
    {
        var extension = Path.GetExtension(relativePath).ToLowerInvariant();
        return targetPlatform switch
        {
            "windows" => extension == ".exe",
            "macos" => extension == ".zip",
            "android" => extension == ".apk",
            "ios" => extension == ".zip",
            "linux" => extension is ".x86_64" or ".x86",
            _ => true
        };
    }

    private static bool TryResolveInside(
        string repositoryRoot,
        string relativePath,
        out string fullPath,
        out string normalizedRelativePath)
    {
        fullPath = string.Empty;
        normalizedRelativePath = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath) ||
            BuildProfileValidator.ContainsUnsafeValue(relativePath))
        {
            return false;
        }

        var root = Path.GetFullPath(repositoryRoot);
        var candidate = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!candidate.Equals(root, StringComparison.Ordinal) &&
            !candidate.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            return false;
        }

        fullPath = candidate;
        normalizedRelativePath = Path.GetRelativePath(root, candidate).Replace(Path.DirectorySeparatorChar, '/');
        return true;
    }

    private static BuildCliCommandIssue Issue(
        string code,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildCliCommandIssue
        {
            Code = Sanitize(code),
            Severity = "Error",
            Message = Sanitize(message),
            Action = Sanitize(action),
            Context = context.ToDictionary(pair => Sanitize(pair.Key), pair => Sanitize(pair.Value), StringComparer.Ordinal)
        };
    }

    private static string Sanitize(string? value)
    {
        return BuildProfileValidator.SanitizeDiagnosticValue(value);
    }
}
