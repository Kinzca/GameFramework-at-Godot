namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain GF-BUILD options used when generating the baseline GF-RESOURCE manifest.
/// </summary>
public sealed class ResourceManifestGenerationOptions
{
    /// <summary>Default repository-relative baseline resource manifest output path.</summary>
    public const string DefaultOutputPath = "addons/game_framework/generated/resource/baseline-resource-manifest.json";

    /// <summary>Current baseline manifest format accepted by GF-VERSION.</summary>
    public const string CurrentManifestFormatVersion = "manifest-v1";

    /// <summary>Repository root used as the read/write sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative output path for generated baseline resource metadata.</summary>
    public string OutputPath { get; init; } = DefaultOutputPath;

    /// <summary>Generated config build identifier stamped into the manifest for GF-VERSION checks.</summary>
    public string ConfigBuildId { get; init; } = "local-config-placeholder";

    /// <summary>Optional explicit immutable build id. When blank, GF-BUILD derives one from profile id and build number.</summary>
    public string? BuildId { get; init; }

    /// <summary>Optional minimum app version required by this baseline manifest.</summary>
    public string? MinimumAppVersion { get; init; }

    /// <summary>Baseline package id used when entries do not declare a package.</summary>
    public string DefaultPackageId { get; init; } = "base";
}
