namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain request passed to the GF-BUILD minimal command orchestrator.
/// </summary>
public sealed class BuildCliCommandRequest
{
    /// <summary>Stable command name, such as gf-build-preflight.</summary>
    public string CommandName { get; init; } = string.Empty;

    /// <summary>Repository root used as the read/write sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative release profile JSON path.</summary>
    public string ProfilePath { get; init; } = string.Empty;

    /// <summary>Repository-relative evidence output path.</summary>
    public string EvidencePath { get; init; } = "ccgs-data/production/qa/evidence/gf-build-cli-commands.md";

    /// <summary>Repository-relative build-info output path.</summary>
    public string BuildInfoOutputPath { get; init; } = BuildInfoGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative baseline resource manifest output path.</summary>
    public string ResourceManifestOutputPath { get; init; } = ResourceManifestGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative Godot export presets path.</summary>
    public string ExportPresetsPath { get; init; } = "export_presets.cfg";

    /// <summary>Godot export preset name used by real export commands.</summary>
    public string ExportPresetName { get; init; } = string.Empty;

    /// <summary>Repository-relative export matrix path used by batch export commands.</summary>
    public string ExportMatrixPath { get; init; } = string.Empty;

    /// <summary>Framework version stamped into generated build metadata.</summary>
    public string FrameworkVersion { get; init; } = "0.1.0-dev";

    /// <summary>Config build id stamped into generated build metadata and resource manifest.</summary>
    public string ConfigBuildId { get; init; } = "local-config-placeholder";

    /// <summary>Optional explicit build id.</summary>
    public string? BuildId { get; init; }

    /// <summary>True when authoritative release metadata generation is explicitly allowed.</summary>
    public bool AllowReleaseAuthoritative { get; init; }

    /// <summary>True when export validation should use dry-run evidence instead of real invocation evidence.</summary>
    public bool DryRun { get; init; } = true;

    /// <summary>Repository-relative exported artifact path when a real export has already produced one.</summary>
    public string ExportedArtifactPath { get; init; } = string.Empty;

    /// <summary>Local Godot tool evidence supplied by caller or tests.</summary>
    public BuildToolAvailability Godot { get; init; } = BuildToolAvailability.NotRun(
        "godot",
        "4.7",
        "Godot executable probe was not run.");

    /// <summary>Local .NET tool evidence supplied by caller or tests.</summary>
    public BuildToolAvailability DotNet { get; init; } = BuildToolAvailability.NotRun(
        "dotnet",
        "8.0",
        ".NET SDK probe was not run.");

    /// <summary>Platform SDK package ids approved by target-platform ADR evidence.</summary>
    public IReadOnlySet<string> ApprovedPlatformSdkPackages { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Signing context. Values must be ids only and are sanitized before diagnostics.</summary>
    public IReadOnlyDictionary<string, string> SigningContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Additional release diagnostics context scanned by preflight.</summary>
    public IReadOnlyDictionary<string, string> DiagnosticContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Optional catalog entries used by manifest generation. Empty uses the Project Default baseline catalog.</summary>
    public IReadOnlyList<ResourceManifestCatalogEntryDefinition> ResourceCatalogEntries { get; init; } = [];

    /// <summary>True when the command should write Markdown evidence.</summary>
    public bool WriteEvidence { get; init; } = true;

    /// <summary>Sanitized command-line argument labels used only for diagnostics/evidence.</summary>
    public IReadOnlyList<string> ArgumentLabels { get; init; } = [];
}
