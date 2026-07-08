namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain GF-BUILD release profile metadata consumed by tooling before build, export, and release evidence commands.
/// </summary>
public sealed class BuildProfile
{
    /// <summary>Stable profile identifier selected by CLI or editor tooling.</summary>
    public string ProfileId { get; init; } = string.Empty;

    /// <summary>Target platform identifier for export and generated metadata.</summary>
    public string TargetPlatform { get; init; } = string.Empty;

    /// <summary>Distribution channel identifier.</summary>
    public string Channel { get; init; } = string.Empty;

    /// <summary>Runtime environment identifier stamped into generated metadata.</summary>
    public string Environment { get; init; } = string.Empty;

    /// <summary>Build mode used for diagnostics and release restrictions.</summary>
    public string BuildMode { get; init; } = string.Empty;

    /// <summary>True when Project Default package surfaces are included in the selected build profile.</summary>
    public bool IncludeProjectDefault { get; init; }

    /// <summary>Optional package ids selected by this profile as plain data.</summary>
    public IReadOnlyList<string> SelectedOptionalPackages { get; init; } = [];

    /// <summary>Platform SDK package ids selected by this profile as plain data only.</summary>
    public IReadOnlyList<string> SelectedPlatformSdkPackages { get; init; } = [];

    /// <summary>Application version that later GF-BUILD metadata generation will stamp into build-info.json.</summary>
    public string AppVersion { get; init; } = string.Empty;

    /// <summary>Build number or build id component that later GF-BUILD metadata generation will stamp.</summary>
    public string BuildNumber { get; init; } = string.Empty;

    /// <summary>Resource manifest version selected by this profile.</summary>
    public string ResourceManifestVersion { get; init; } = string.Empty;

    /// <summary>Optional signing profile id. The profile id must not contain signing credentials or local paths.</summary>
    public string? SigningProfileId { get; init; }
}
