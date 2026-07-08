namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain options used by GF-BUILD preflight. This type is tooling-only and does not invoke export.
/// </summary>
public sealed class BuildPreflightOptions
{
    /// <summary>Default generated config files required before export preflight can pass.</summary>
    public static readonly IReadOnlyList<string> DefaultRequiredGeneratedConfigPaths =
    [
        "addons/game_framework/generated/config/ProjectDefault/DefaultStartupConfig.cs",
        "addons/game_framework/generated/config/ProjectDefault/StartupConfig.cs",
        "addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes"
    ];

    /// <summary>Default manifest paths read by preflight. Missing optional paths are reported only when selected packages require them.</summary>
    public static readonly IReadOnlyList<string> DefaultManifestPaths =
    [
        "framework.addons.json",
        "platform_sdks.json"
    ];

    /// <summary>Repository root used as the read sandbox.</summary>
    public string RepositoryRoot { get; init; } = string.Empty;

    /// <summary>Repository-relative GF-VERSION build-info artifact path.</summary>
    public string BuildInfoPath { get; init; } = BuildInfoGenerationOptions.DefaultOutputPath;

    /// <summary>Repository-relative generated config files that must already exist.</summary>
    public IReadOnlyList<string> RequiredGeneratedConfigPaths { get; init; } = DefaultRequiredGeneratedConfigPaths;

    /// <summary>Repository-relative addon manifest paths used by package checks.</summary>
    public IReadOnlyList<string> ManifestPaths { get; init; } = DefaultManifestPaths;

    /// <summary>Repository-relative GF-MANIFEST lock file path.</summary>
    public string LockFilePath { get; init; } = "framework.addons.lock.json";

    /// <summary>Repository-relative Godot C# project file used for static toolchain baseline checks.</summary>
    public string ProjectFilePath { get; init; } = "GameFramework-at-Godot.csproj";

    /// <summary>Godot tool availability evidence. The preflight service does not probe the executable itself.</summary>
    public BuildToolAvailability Godot { get; init; } = BuildToolAvailability.NotRun(
        "godot",
        "4.7",
        "Godot executable probe was not run.");

    /// <summary>.NET SDK availability evidence. The preflight service does not run dotnet itself.</summary>
    public BuildToolAvailability DotNet { get; init; } = BuildToolAvailability.NotRun(
        "dotnet",
        "8.0",
        ".NET SDK probe was not run.");

    /// <summary>Platform SDK package ids approved by target-platform ADR evidence.</summary>
    public IReadOnlySet<string> ApprovedPlatformSdkPackages { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>True when a release build would expose debug UI.</summary>
    public bool ReleaseDebugUiEnabled { get; init; }

    /// <summary>True when a release build would expose remote debugger channels.</summary>
    public bool ReleaseRemoteDebuggerEnabled { get; init; }

    /// <summary>True when a release build would expose verbose diagnostics surfaces.</summary>
    public bool ReleaseVerboseDiagnosticsEnabled { get; init; }

    /// <summary>Additional release diagnostics context that must be scanned and redacted.</summary>
    public IReadOnlyDictionary<string, string> DiagnosticContext { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
