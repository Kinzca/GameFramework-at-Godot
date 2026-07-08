namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain GF-BUILD options used when generating GF-VERSION build metadata.
/// </summary>
public sealed class BuildInfoGenerationOptions
{
    /// <summary>Default repository-relative build-info output path.</summary>
    public const string DefaultOutputPath = "addons/game_framework/generated/version/build-info.json";

    /// <summary>Current build-info schema version consumed by GF-VERSION.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Repository root used as the write sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative output path for generated metadata.</summary>
    public string OutputPath { get; init; } = DefaultOutputPath;

    /// <summary>Framework package version stamped into generated metadata.</summary>
    public string FrameworkVersion { get; init; } = "0.1.0-dev";

    /// <summary>Generated config build identifier stamped into generated metadata.</summary>
    public string ConfigBuildId { get; init; } = "local-config-placeholder";

    /// <summary>Optional explicit immutable build id. When blank, GF-BUILD derives one from profile id and build number.</summary>
    public string? BuildId { get; init; }

    /// <summary>True only when release preflight has allowed authoritative release metadata.</summary>
    public bool AllowReleaseAuthoritative { get; init; }
}
