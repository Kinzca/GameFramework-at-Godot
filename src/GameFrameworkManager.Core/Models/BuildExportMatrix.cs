using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Repository-committed GF-BUILD export matrix used by real artifact export commands and hosted CI.
/// </summary>
public sealed class BuildExportMatrix
{
    /// <summary>Schema version for the matrix file.</summary>
    public string SchemaVersion { get; init; } = "1";

    /// <summary>Ordered export entries. Each entry maps one profile to one Godot export preset and artifact path.</summary>
    public IReadOnlyList<BuildExportMatrixEntry> Entries { get; init; } = [];
}

/// <summary>
/// One real-export matrix entry for a Godot debug/preflight artifact.
/// </summary>
public sealed class BuildExportMatrixEntry
{
    /// <summary>Stable entry id, usually matching the profile id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Repository-relative profile path.</summary>
    [JsonPropertyName("profile")]
    public string ProfilePath { get; init; } = string.Empty;

    /// <summary>Godot export preset name.</summary>
    [JsonPropertyName("preset")]
    public string PresetName { get; init; } = string.Empty;

    /// <summary>Repository-relative exported artifact path.</summary>
    [JsonPropertyName("artifact")]
    public string ArtifactPath { get; init; } = string.Empty;

    /// <summary>Expected GF-BUILD target platform id.</summary>
    public string TargetPlatform { get; init; } = string.Empty;

    /// <summary>Preferred hosted CI runner label for this export entry.</summary>
    public string Runner { get; init; } = string.Empty;

    /// <summary>True when hosted CI must attempt this entry during P1 validation.</summary>
    public bool HostedCiRequired { get; init; }

    /// <summary>True when a missing or failed artifact blocks P1 completion.</summary>
    public bool ArtifactRequired { get; init; } = true;

    /// <summary>True when a platform-specific export blocker may be recorded as manual handoff instead of P1-blocking failure.</summary>
    public bool AllowManualHandoff { get; init; }
}
