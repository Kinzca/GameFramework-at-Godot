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

            if (!seen.Add(addon.Id))
            {
                throw new InvalidDataException($"Duplicate addon id '{addon.Id}' in {sourceName}.");
            }

            if (addon.SourceKind.Equals("zip", StringComparison.OrdinalIgnoreCase))
            {
                Require(addon.SourceUrl, sourceName, $"source_url for {addon.Id}");
                RejectMovingSource(addon, sourceName);
            }

            if (addon.Kind.Equals("external_tool", StringComparison.OrdinalIgnoreCase))
            {
                RequireExternalToolTarget(addon, sourceName);
            }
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
