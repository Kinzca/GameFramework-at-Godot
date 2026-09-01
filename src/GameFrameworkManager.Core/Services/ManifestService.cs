using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class ManifestService
{
    public AddonManifest Load(string manifestPath)
    {
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException("Manifest file was not found.", manifestPath);
        }

        var json = File.ReadAllText(manifestPath);
        var manifest = JsonSerializer.Deserialize<AddonManifest>(json, JsonOptions.Read)
                       ?? throw new InvalidDataException($"Unable to parse manifest: {manifestPath}");
        Validate(manifest, manifestPath);
        return manifest;
    }

    public AddonManifest LoadCombined(params string[] manifestPaths)
    {
        var combined = new AddonManifest();
        foreach (var path in manifestPaths.Where(File.Exists))
        {
            combined.Addons.AddRange(Load(path).Addons);
        }

        Validate(combined, "combined manifests");
        return combined;
    }

    public void Validate(AddonManifest manifest, string sourceName)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var addon in manifest.Addons)
        {
            Require(addon.Id, sourceName, "id");
            Require(addon.Name, sourceName, $"name for {addon.Id}");
            Require(addon.Category, sourceName, $"category for {addon.Id}");
            Require(addon.Version, sourceName, $"version for {addon.Id}");
            Require(addon.TargetPath, sourceName, $"target_path for {addon.Id}");
            ValidateProjectRelativePath(addon.TargetPath, sourceName, $"target_path for {addon.Id}");

            if (!seen.Add(addon.Id))
            {
                throw new InvalidDataException($"Duplicate addon id '{addon.Id}' in {sourceName}.");
            }

            if (addon.IsInstallable)
            {
                if (addon.SourceKind.Equals("local_directory", StringComparison.OrdinalIgnoreCase))
                {
                    Require(addon.SourcePath, sourceName, $"source_path for {addon.Id}");
                    ValidateProjectRelativePath(addon.SourcePath, sourceName, $"source_path for {addon.Id}");
                    if (NormalizePath(addon.SourcePath).Equals(NormalizePath(addon.TargetPath), StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"Manifest {sourceName} local package '{addon.Id}' cannot use its target as its source.");
                    }
                }
                else
                {
                    Require(addon.SourceUrl, sourceName, $"source_url for {addon.Id}");
                    RejectMovingSource(addon, sourceName);
                    ValidateSha256(addon, sourceName);
                }
            }

            if (addon.Kind.Equals("external_tool", StringComparison.OrdinalIgnoreCase))
            {
                RequireExternalToolTarget(addon, sourceName);
            }

            foreach (var requiredFile in addon.RequiredFiles)
            {
                ValidateProjectRelativePath(requiredFile, sourceName, $"required_files entry for {addon.Id}");
            }

            foreach (var ownedPath in addon.OwnedPaths)
            {
                ValidateProjectRelativePath(ownedPath, sourceName, $"owned_paths entry for {addon.Id}");
            }

            foreach (var settingKey in addon.ProjectSettings.Keys.Concat(addon.UninstallProjectSettings.Keys))
            {
                ValidateProjectSettingKey(settingKey, sourceName, addon.Id);
            }
        }


        foreach (var addon in manifest.Addons)
        {
            foreach (var dependency in addon.Dependencies)
            {
                if (!seen.Contains(dependency))
                {
                    throw new InvalidDataException($"Manifest {sourceName} dependency '{dependency}' for {addon.Id} was not found.");
                }
                if (dependency.Equals(addon.Id, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Manifest {sourceName} addon '{addon.Id}' cannot depend on itself.");
                }
            }

            if (addon.Dependencies.Count != addon.Dependencies.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            {
                throw new InvalidDataException($"Manifest {sourceName} addon '{addon.Id}' contains duplicate dependencies.");
            }
        }

        ValidateDependencyCycles(manifest, sourceName);
    }

    private static void ValidateDependencyCycles(AddonManifest manifest, string sourceName)
    {
        var byId = manifest.Addons.ToDictionary(addon => addon.Id, StringComparer.OrdinalIgnoreCase);
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var addon in manifest.Addons)
        {
            Visit(addon);
        }

        void Visit(AddonEntry addon)
        {
            if (state.TryGetValue(addon.Id, out var current))
            {
                if (current == 1)
                {
                    throw new InvalidDataException($"Manifest {sourceName} contains a dependency cycle at '{addon.Id}'.");
                }
                return;
            }

            state[addon.Id] = 1;
            foreach (var dependency in addon.Dependencies)
            {
                Visit(byId[dependency]);
            }
            state[addon.Id] = 2;
        }
    }

    private static void ValidateProjectRelativePath(string value, string sourceName, string field)
    {
        var normalized = NormalizePath(value);
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (Path.IsPathRooted(value) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.Contains(":", StringComparison.Ordinal) ||
            segments.Length == 0 ||
            segments.Any(segment => segment is "." or ".."))
        {
            throw new InvalidDataException($"Manifest {sourceName} uses unsafe project-relative path '{value}' for {field}.");
        }
    }

    private static string NormalizePath(string value) => value.Trim().Replace('\\', '/').TrimEnd('/');

    private static void ValidateProjectSettingKey(string key, string sourceName, string addonId)
    {
        var separator = key.LastIndexOf('/');
        if (separator <= 0 || separator == key.Length - 1 || key.Contains("=", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Manifest {sourceName} uses invalid project setting key '{key}' for {addonId}.");
        }
    }

    private static void Require(string value, string sourceName, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Manifest {sourceName} is missing {field}.");
        }
    }

    private static void RejectMovingSource(AddonEntry addon, string sourceName)
    {
        var movingVersions = new[] { "main", "master", "latest", "head" };
        if (movingVersions.Contains(addon.Version, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Manifest {sourceName} uses moving version '{addon.Version}' for {addon.Id}.");
        }

        if (addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Manifest {sourceName} uses a moving branch URL for {addon.Id}.");
        }
    }

    /// <summary>校验可选的归档摘要，避免错误摘要在下载完成后才被发现。</summary>
    private static void ValidateSha256(AddonEntry addon, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(addon.Sha256))
        {
            return;
        }

        if (addon.Sha256.Length != 64 || addon.Sha256.Any(character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidDataException($"Manifest {sourceName} uses an invalid sha256 value for {addon.Id}.");
        }
    }

    private static void RequireExternalToolTarget(AddonEntry addon, string sourceName)
    {
        var normalizedTarget = addon.TargetPath.Replace('\\', '/');
        if (!normalizedTarget.StartsWith(".godot/gfg_tools/", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Manifest {sourceName} external tool '{addon.Id}' must target .godot/gfg_tools to avoid Godot importing tool test scripts.");
        }
    }
}
