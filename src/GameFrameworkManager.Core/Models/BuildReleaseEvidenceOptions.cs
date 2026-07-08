namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Options for the final GF-BUILD release evidence and gate handoff report.
/// </summary>
public sealed class BuildReleaseEvidenceOptions
{
    /// <summary>Repository root used as the read/write sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative release profile JSON path used by the CLI command evidence stage.</summary>
    public string ProfilePath { get; init; } = string.Empty;

    /// <summary>Repository-relative final release evidence path.</summary>
    public string EvidencePath { get; init; } = "ccgs-data/production/qa/evidence/gf-build-release-evidence.md";

    /// <summary>Repository-relative build/test handoff evidence path.</summary>
    public string BuildTestEvidencePath { get; init; } = "ccgs-data/production/qa/evidence/gf-build-build-test-evidence.md";

    /// <summary>Repository-relative CLI evidence path used by the GF-BUILD command stage.</summary>
    public string CliEvidencePath { get; init; } = "ccgs-data/production/qa/evidence/gf-build-cli-commands.md";

    /// <summary>Repository-relative build-info output path.</summary>
    public string BuildInfoOutputPath { get; init; } = BuildInfoGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative baseline resource manifest output path.</summary>
    public string ResourceManifestOutputPath { get; init; } = ResourceManifestGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative Godot export presets path.</summary>
    public string ExportPresetsPath { get; init; } = "export_presets.cfg";

    /// <summary>Framework version stamped into build-info.</summary>
    public string FrameworkVersion { get; init; } = "0.1.0-dev";

    /// <summary>Generated config build id stamped into build-info and baseline manifest.</summary>
    public string ConfigBuildId { get; init; } = "local-config-placeholder";

    /// <summary>Optional explicit immutable build id.</summary>
    public string? BuildId { get; init; }

    /// <summary>True only when authoritative release metadata is explicitly allowed.</summary>
    public bool AllowReleaseAuthoritative { get; init; }

    /// <summary>True when export evidence should remain dry-run.</summary>
    public bool DryRun { get; init; } = true;

    /// <summary>Repository-relative exported artifact path when a real export already produced one.</summary>
    public string ExportedArtifactPath { get; init; } = string.Empty;

    /// <summary>Local Godot tool evidence.</summary>
    public BuildToolAvailability Godot { get; init; } = BuildToolAvailability.NotRun(
        "godot",
        "4.7",
        "Godot executable probe was not run.");

    /// <summary>Local .NET tool evidence.</summary>
    public BuildToolAvailability DotNet { get; init; } = BuildToolAvailability.NotRun(
        "dotnet",
        "8.0",
        ".NET SDK probe was not run.");

    /// <summary>Platform SDK package ids approved by target-platform ADR evidence.</summary>
    public IReadOnlySet<string> ApprovedPlatformSdkPackages { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Signing context. Values must be ids only and are sanitized before evidence is written.</summary>
    public IReadOnlyDictionary<string, string> SigningContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Additional release diagnostics context scanned by preflight.</summary>
    public IReadOnlyDictionary<string, string> DiagnosticContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Optional catalog entries used by manifest generation.</summary>
    public IReadOnlyList<ResourceManifestCatalogEntryDefinition> ResourceCatalogEntries { get; init; } = [];

    /// <summary>Build/test/smoke commands recorded in the handoff evidence.</summary>
    public IReadOnlyList<string> BuildTestCommands { get; init; } =
    [
        "dotnet build GameFramework-at-Godot.csproj --no-restore",
        "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore",
        "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
        "git diff --check"
    ];

    /// <summary>Optional actual command results. When empty, BuildTestCommands are emitted as NotRun rows.</summary>
    public IReadOnlyList<BuildReleaseBuildTestCommandResult> BuildTestCommandResults { get; init; } = [];

    /// <summary>True when Markdown evidence should be written.</summary>
    public bool WriteEvidence { get; init; } = true;
}
