using System.Reflection;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class CoreValidationReportTests
{
    public static void ReportModelExposesStableCoreValidationSections()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));
        File.WriteAllText(Path.Combine(project.Root, "addons", "core", "plugin.cfg"), "[plugin]");

        var report = new CoreValidationService().ValidateProject(
            project.Root,
            CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core", enablePlugin: true)),
            CreateLock("gf_core", "core", "1.0.0", "addons/core"));

        TestAssert.Equal(CoreValidationStatus.Healthy, report.OverallStatus);
        TestAssert.True(report.CoreBootable, "Healthy Core report should be bootable.");
        TestAssert.Equal(CoreValidationSection.CoreInstalledState, report.CoreInstalledState.Section);
        TestAssert.Equal(CoreValidationSection.AutoloadReadiness, report.AutoloadReadiness.Section);
        TestAssert.Equal(CoreValidationSection.BootablePreflight, report.BootablePreflight.Section);
        TestAssert.Equal(CoreValidationSection.DiagnosticsSummary, report.DiagnosticsSummary.Section);
        TestAssert.Equal(CoreValidationSection.ManifestValidation, report.ManifestValidation.Section);
        TestAssert.Equal(CoreValidationSection.Installability, report.Installability.Section);
        TestAssert.Equal(CoreValidationSection.LocalFilePresence, report.LocalFilePresence.Section);
        TestAssert.Equal(CoreValidationSection.EditorProjectReadiness, report.EditorProjectReadiness.Section);
        TestAssert.Equal(CoreValidationSection.AiTooling, report.AiToolingState.Section);
        TestAssert.True(report.Findings.Count > 0, "Report should include stable findings.");
        TestAssert.True(report.ManualActionItems.Count == 0, "Healthy report should not create manual action items.");
        AssertHasFinding(report, "gf.core.runtime_script_present", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.boot.autoload_ready", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.boot.preflight_passed", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.diagnostics.preflight_ready", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.manifest.valid", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.ai.tooling_ready", CoreValidationSeverity.Info, blocksCoreBoot: false);
    }

    public static void ReportKeepsValidationConceptsSeparate()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        var addon = CreateInstallableAddon("optional_tool", "optional", "addons/optional-missing", enablePlugin: false);
        var manual = new AddonEntry
        {
            Id = "manual_platform",
            Name = "Manual Platform",
            Category = "platform_optional",
            Version = "1.0.0",
            SourceKind = "manual",
            TargetPath = "addons/manual-platform",
            ManualRequirements = ["Configure platform SDK outside Core boot."]
        };

        var report = new CoreValidationService().ValidateProject(
            project.Root,
            CreateManifest(addon, manual),
            CreateLock("optional_tool", "optional", "0.9.0", "addons/optional-old"));

        TestAssert.True(report.CoreBootable, "Optional lock drift must not block Core bootability.");
        AssertHasFinding(report, "gf.manifest.valid", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.manifest.manual_source", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.manifest.manual_requirement", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.lock.version_drift", CoreValidationSeverity.Warning, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.lock.target_drift", CoreValidationSeverity.Warning, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.local.target_missing", CoreValidationSeverity.Error, blocksCoreBoot: false);
        TestAssert.True(
            report.Installability.Findings.Any(finding => finding.Id == "gf.manifest.manual_source"),
            "Manual guidance should live in Installability.");
        TestAssert.True(
            report.LocalFilePresence.Findings.Any(finding => finding.Id == "gf.local.target_missing"),
            "Missing local target should live in LocalFilePresence.");
    }

    /// <summary>验证 Standard 编辑器探针会阻断 C# Core，而 .NET 编辑器保持可启动。</summary>
    public static void StandardGodotProbeBlocksCSharpCoreBoot()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        var manifest = CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core"));

        var blocked = new CoreValidationService().ValidateProject(
            project.Root,
            manifest,
            new LockFile(),
            godotAvailability: BuildToolAvailability.VersionMismatch(
                "godot",
                "4.7 .NET",
                "4.7.stable.official",
                "Standard build selected."));

        TestAssert.True(!blocked.CoreBootable, "The Standard Godot build cannot load the C# Core Autoload.");
        AssertHasFinding(blocked, "gf.boot.godot_dotnet_required", CoreValidationSeverity.Error, blocksCoreBoot: true);

        var available = new CoreValidationService().ValidateProject(
            project.Root,
            manifest,
            new LockFile(),
            godotAvailability: BuildToolAvailability.Available(
                "godot",
                "4.7 .NET",
                "4.7.stable.mono.official"));

        TestAssert.True(available.CoreBootable, "A matching Godot .NET probe should keep Core bootable.");
        AssertHasFinding(available, "gf.boot.godot_dotnet_available", CoreValidationSeverity.Info, blocksCoreBoot: false);
    }

    public static void MissingLockedToolTargetsDoNotBlockRuntimeCoreBoot()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        var report = new CoreValidationService().ValidateProject(
            project.Root,
            CreateManifest(CreateInstallableAddon("luban", "core", ".godot/gfg_tools/luban")),
            CreateLock("luban", "core", "1.0.0", ".godot/gfg_tools/luban"));

        TestAssert.True(report.CoreBootable, "Missing locked tooling targets should degrade validation but not block Runtime Core boot.");
        AssertHasFinding(report, "gf.local.target_missing", CoreValidationSeverity.Error, blocksCoreBoot: false);
    }

    public static void FindingsAreActionableAndStableForBootFailures()
    {
        using var missing = CreateProject(includeAutoload: false, includeCoreScript: false, includeReadyAiState: true);
        var missingReport = new CoreValidationService().ValidateProject(
            missing.Root,
            CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core")),
            new LockFile());

        TestAssert.Equal(CoreValidationStatus.Failed, missingReport.OverallStatus);
        TestAssert.True(!missingReport.CoreBootable, "Missing Autoload and script should block Core bootability.");
        AssertHasFinding(missingReport, "gf.boot.missing_autoload", CoreValidationSeverity.Error, blocksCoreBoot: true);
        AssertHasFinding(missingReport, "gf.boot.autoload_script_missing", CoreValidationSeverity.Error, blocksCoreBoot: true);
        AssertHasFinding(missingReport, "gf.boot.preflight_blocked_by_autoload", CoreValidationSeverity.Error, blocksCoreBoot: true);

        using var wrongPath = CreateProject(
            includeAutoload: true,
            includeCoreScript: true,
            includeReadyAiState: true,
            projectSettingsText: "[autoload]" + Environment.NewLine + "GameFrameworkRoot=\"*res://wrong/GameFrameworkRoot.cs\"" + Environment.NewLine);
        var wrongPathReport = new CoreValidationService().ValidateProject(
            wrongPath.Root,
            CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core")),
            new LockFile());

        AssertHasFinding(wrongPathReport, "gf.boot.wrong_autoload_path", CoreValidationSeverity.Error, blocksCoreBoot: true);
        foreach (var finding in missingReport.Findings.Concat(wrongPathReport.Findings).Where(finding => finding.BlocksCoreBoot))
        {
            TestAssert.True(finding.Id.StartsWith("gf.", StringComparison.Ordinal), "Blocking findings should have stable gf.* ids.");
            TestAssert.True(finding.SystemId.StartsWith("GF-", StringComparison.Ordinal), "Blocking findings should have stable system ids.");
            TestAssert.True(finding.Message.Length > 0, "Blocking findings should include messages.");
            TestAssert.True(finding.Action.Length > 0, "Blocking findings should include actions.");
        }
    }

    public static void DeferredPackagesAndAiLocalStateDoNotBlockCoreBoot()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var manifest = CreateManifest(
            ManualAddon("optional_dialogue", "optional", "addons/dialogue", "Install only if dialogue is enabled."),
            ManualAddon("platform_steam", "platform_optional", "addons/steam", "Configure Steam SDK only for Steam builds."),
            ManualAddon("default_ui", "project_default", "addons/default-ui", "Project Default UI remains replaceable."));

        var report = new CoreValidationService().ValidateProject(project.Root, manifest, new LockFile());

        TestAssert.True(report.CoreBootable, "Deferred package and AI local-state absence must not block Core bootability.");
        TestAssert.Equal(CoreValidationStatus.Healthy, report.BootablePreflight.Status);
        AssertHasFinding(report, "gf.ai.core_missing", CoreValidationSeverity.Info, blocksCoreBoot: false);
        AssertHasFinding(report, "gf.ai.ignore_rules_missing", CoreValidationSeverity.Warning, blocksCoreBoot: false);
        TestAssert.True(
            report.Findings
                .Where(finding => finding.Context.TryGetValue("category", out var category) &&
                                  (category == "optional" || category == "platform_optional" || category == "project_default"))
                .All(finding => !finding.BlocksCoreBoot),
            "Optional, platform, and project-default package findings should remain non-blocking.");
    }

    public static void UnsafeAiPathsBecomeNonBlockingFindings()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var config = AiFrameworkConfig.CreateDefault();
        config.CorePath = "../outside-core";
        config.UpstreamPath = Path.Combine(Path.GetTempPath(), "gfg-ai-upstream");
        config.GeneratedPaths.Add("../outside-data/");

        var report = new CoreValidationService().ValidateProject(
            project.Root,
            CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core")),
            new LockFile(),
            config);

        TestAssert.True(report.CoreBootable, "Unsafe local AI paths should not block Runtime Core boot.");
        AssertHasFinding(report, "gf.ai.config_path_not_relative", CoreValidationSeverity.Warning, blocksCoreBoot: false);
        TestAssert.True(
            !report.Findings.Any(finding => finding.Id == "gf.ai.core_missing"),
            "Unsafe AI config should stop path-based AI status probing before resolving local paths.");
    }

    public static void ReportPayloadsStaySanitizedAndPlain()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var report = new CoreValidationService().ValidateProject(
            project.Root,
            CreateManifest(ManualAddon("manual_optional", "optional", "addons/manual", "Do not include local generated content.")),
            new LockFile());

        foreach (var type in new[] { typeof(CoreValidationReport), typeof(CoreValidationSectionReport), typeof(CoreValidationFinding) })
        {
            AssertPublicApiIsPlain(type);
        }

        foreach (var finding in report.Findings)
        {
            AssertNoAbsoluteProjectPath(project.Root, finding.Message);
            AssertNoAbsoluteProjectPath(project.Root, finding.Action);
            foreach (var value in finding.Context.Values)
            {
                AssertNoAbsoluteProjectPath(project.Root, value);
            }
        }
    }

    public static void RepeatedValidationIsDeterministicAndNonMutating()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        var manifest = CreateManifest(CreateInstallableAddon("gf_core", "core", "addons/core"));
        var before = File.ReadAllText(Path.Combine(project.Root, "project.godot"));
        var service = new CoreValidationService();

        var first = service.ValidateProject(project.Root, manifest, new LockFile());
        var second = service.ValidateProject(project.Root, manifest, new LockFile());
        var after = File.ReadAllText(Path.Combine(project.Root, "project.godot"));

        TestAssert.Equal(before, after);
        TestAssert.Equal(first.OverallStatus, second.OverallStatus);
        TestAssert.Equal(
            string.Join("|", first.Findings.Select(FindingSignature)),
            string.Join("|", second.Findings.Select(FindingSignature)));
    }

    private static TempProject CreateProject(
        bool includeAutoload,
        bool includeCoreScript,
        bool includeReadyAiState,
        string? projectSettingsText = null)
    {
        var project = new TempProject();
        var settings = projectSettingsText ??
                       "[application]" + Environment.NewLine +
                       "config/name=\"Validation Test\"" + Environment.NewLine +
                       Environment.NewLine +
                       "[autoload]" + Environment.NewLine +
                       (includeAutoload
                           ? "GameFrameworkRoot=\"*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs\"" + Environment.NewLine
                           : "");
        File.WriteAllText(Path.Combine(project.Root, "project.godot"), settings);

        if (includeCoreScript)
        {
            var scriptPath = Path.Combine(project.Root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);
            File.WriteAllText(scriptPath, "using Godot; public partial class GameFrameworkRoot : Node { }" + Environment.NewLine);
        }

        if (includeReadyAiState)
        {
            Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-upstream"));
            Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-core"));
            Directory.CreateDirectory(Path.Combine(project.Root, "ccgs-data"));
            Directory.CreateDirectory(Path.Combine(project.Root, ".agents"));
            File.WriteAllText(Path.Combine(project.Root, ".ccgs-core", "init.sh"), "#!/bin/bash" + Environment.NewLine);
            File.WriteAllText(Path.Combine(project.Root, "AGENTS.md"), "local entry" + Environment.NewLine);
            File.WriteAllText(
                Path.Combine(project.Root, ".gitignore"),
                string.Join(
                    Environment.NewLine,
                    AiFrameworkConfig.CreateDefault().GeneratedPaths) + Environment.NewLine);
        }

        return project;
    }

    private static AddonManifest CreateManifest(params AddonEntry[] addons)
    {
        return new AddonManifest
        {
            ManifestVersion = "1",
            GodotVersion = "4.7",
            Addons = addons.ToList()
        };
    }

    private static AddonEntry CreateInstallableAddon(string id, string category, string targetPath, bool enablePlugin = false)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = category,
            Version = "1.0.0",
            SourceKind = "zip",
            SourceUrl = "https://example.invalid/" + id + ".zip",
            TargetPath = targetPath,
            EnablePlugin = enablePlugin,
            PluginName = enablePlugin ? id : ""
        };
    }

    private static AddonEntry ManualAddon(string id, string category, string targetPath, string requirement)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = category,
            Version = "1.0.0",
            SourceKind = "manual",
            TargetPath = targetPath,
            ManualRequirements = [requirement]
        };
    }

    private static LockFile CreateLock(string id, string category, string version, string targetPath)
    {
        return new LockFile
        {
            Installed =
            [
                new LockEntry
                {
                    Id = id,
                    Name = id,
                    Category = category,
                    Version = version,
                    TargetPath = targetPath,
                    Enabled = false
                }
            ]
        };
    }

    private static void AssertHasFinding(
        CoreValidationReport report,
        string id,
        CoreValidationSeverity severity,
        bool blocksCoreBoot)
    {
        var finding = report.Findings.FirstOrDefault(candidate => candidate.Id == id);
        TestAssert.True(finding is not null, $"Expected finding {id}.");
        TestAssert.Equal(severity, finding!.Severity);
        TestAssert.Equal(blocksCoreBoot, finding.BlocksCoreBoot);
        TestAssert.True(finding.SystemId.Length > 0, $"{id} should include system id.");
        TestAssert.True(finding.Message.Length > 0, $"{id} should include message.");
        TestAssert.True(finding.Action.Length > 0, $"{id} should include action.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var propertyType = property.PropertyType;
            TestAssert.True(
                propertyType.FullName is null || !propertyType.FullName.StartsWith("Godot.", StringComparison.Ordinal),
                $"{type.Name}.{property.Name} should not expose Godot objects.");
            TestAssert.True(
                IsAllowedPlainType(propertyType),
                $"{type.Name}.{property.Name} should be a plain report payload type, got {propertyType.FullName}.");
        }
    }

    private static bool IsAllowedPlainType(Type type)
    {
        if (type == typeof(string) ||
            type == typeof(bool) ||
            type == typeof(int) ||
            type.IsEnum ||
            type == typeof(CoreValidationSectionReport))
        {
            return true;
        }

        if (!type.IsGenericType)
        {
            return false;
        }

        var definition = type.GetGenericTypeDefinition();
        var arguments = type.GetGenericArguments();
        if (definition == typeof(IReadOnlyList<>))
        {
            return arguments[0] == typeof(CoreValidationFinding);
        }

        return definition == typeof(IReadOnlyDictionary<,>) &&
               arguments[0] == typeof(string) &&
               arguments[1] == typeof(string);
    }

    private static void AssertNoAbsoluteProjectPath(string projectRoot, string value)
    {
        TestAssert.True(
            !value.Contains(projectRoot, StringComparison.Ordinal),
            "Validation payload should not expose the temporary absolute project path.");
    }

    private static string FindingSignature(CoreValidationFinding finding)
    {
        return finding.Id + ":" + finding.SystemId + ":" + finding.Severity + ":" + finding.Section + ":" + finding.BlocksCoreBoot;
    }
}
