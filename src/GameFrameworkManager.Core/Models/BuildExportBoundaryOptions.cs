namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain options used by GF-BUILD export boundary validation. This type is tooling-only and does not invoke export.
/// </summary>
public sealed class BuildExportBoundaryOptions
{
    /// <summary>Repository root used as the read sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative Godot export presets path.</summary>
    public string ExportPresetsPath { get; init; } = "export_presets.cfg";

    /// <summary>Repository-relative GF-VERSION build-info artifact path.</summary>
    public string BuildInfoPath { get; init; } = BuildInfoGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative GF-RESOURCE baseline manifest path.</summary>
    public string ResourceManifestPath { get; init; } = ResourceManifestGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative addon manifest paths used by approved Platform SDK package checks.</summary>
    public IReadOnlyList<string> ManifestPaths { get; init; } = BuildPreflightOptions.DefaultManifestPaths;

    /// <summary>Repository-relative GF-MANIFEST lock file path.</summary>
    public string LockFilePath { get; init; } = "framework.addons.lock.json";

    /// <summary>Godot tool availability evidence. The boundary service does not probe the executable itself.</summary>
    public BuildToolAvailability Godot { get; init; } = BuildToolAvailability.NotRun(
        "godot",
        "4.7",
        "Godot executable probe was not run.");

    /// <summary>Explicit export invocation evidence. The boundary service does not invoke Godot export itself.</summary>
    public BuildExportInvocationEvidence ExportInvocation { get; init; } = BuildExportInvocationEvidence.NotRun(
        "Godot export command was not run.");

    /// <summary>Platform SDK package ids approved by target-platform ADR evidence.</summary>
    public IReadOnlySet<string> ApprovedPlatformSdkPackages { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Signing-related evidence that must contain ids only and never credentials or local paths.</summary>
    public IReadOnlyDictionary<string, string> SigningContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
