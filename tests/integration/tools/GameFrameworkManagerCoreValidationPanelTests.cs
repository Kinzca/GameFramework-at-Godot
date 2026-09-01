using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class GameFrameworkManagerCoreValidationPanelTests
{
    public static void PanelConsumesSharedCoreValidationReportAndDockUsesPresenter()
    {
        var dockSource = File.ReadAllText(Path.Combine(RepositoryRoot(), "addons", "game_framework_manager", "src", "GameFrameworkManagerDock.cs"));

        TestAssert.True(dockSource.Contains("CoreValidationService", StringComparison.Ordinal), "Dock should consume shared CoreValidationService.");
        TestAssert.True(dockSource.Contains("CoreValidationPanelPresenter.Present", StringComparison.Ordinal), "Dock should render the shared panel presenter output.");
        TestAssert.True(!dockSource.Contains("ValidationService _validationService", StringComparison.Ordinal), "Dock should not rely only on the legacy flat ValidationService field.");

        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));
        var report = Validate(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), Lock("gf_core", "core", "1.0.0", "addons/core"));
        var panel = CoreValidationPanelPresenter.Present(report);

        AssertSummary(panel, "Overall Status", "Healthy");
        AssertSummary(panel, "Core Bootable", "yes");
        AssertSummary(panel, "Exit Code Status", "0");
        AssertSection(panel, "Core Installed State", CoreValidationStatus.Healthy);
        AssertSection(panel, "Autoload Readiness", CoreValidationStatus.Healthy);
        AssertSection(panel, "Diagnostics Summary", CoreValidationStatus.Healthy);
        AssertSection(panel, "Manifest Validation", CoreValidationStatus.Healthy);
        AssertSection(panel, "Local File Presence", CoreValidationStatus.Healthy);
        AssertSection(panel, "AI Tooling State", CoreValidationStatus.Healthy);
    }

    public static void PanelSummarySectionsAreDeterministic()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));
        var report = Validate(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), Lock("gf_core", "core", "1.0.0", "addons/core"));

        var first = CoreValidationPanelPresenter.Present(report);
        var second = CoreValidationPanelPresenter.Present(report);

        TestAssert.Equal(string.Join("|", first.SummaryRows.Select(row => row.Label + "=" + row.Value)), string.Join("|", second.SummaryRows.Select(row => row.Label + "=" + row.Value)));
        TestAssert.Equal(
            "Core Installed State|Autoload Readiness|Bootable Preflight|Diagnostics Summary|Manifest Validation|Installability|Local File Presence|Editor Project Readiness|AI Tooling State",
            string.Join("|", first.Sections.Select(section => section.Name)));
        TestAssert.Equal(string.Join("|", first.Sections.Select(SectionSignature)), string.Join("|", second.Sections.Select(SectionSignature)));
        TestAssert.True(first.NextActions.Count > 0, "Panel should always render a Next Actions block.");
    }

    public static void PanelShowsMissingLockedToolTargetsAsNonBlockingDegraded()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        var report = Validate(
            project.Root,
            Manifest(InstallableAddon("luban", "core", ".godot/gfg_tools/luban")),
            Lock("luban", "core", "1.0.0", ".godot/gfg_tools/luban"));
        var panel = CoreValidationPanelPresenter.Present(report);

        TestAssert.True(report.CoreBootable, "Missing locked tooling targets should not block Runtime Core boot.");
        AssertSummary(panel, "Overall Status", "Degraded");
        AssertSummary(panel, "Core Bootable", "yes");
        AssertSummary(panel, "Exit Code Status", "0");

        var localFinding = panel.Sections
            .Single(section => section.Name == "Local File Presence")
            .Findings
            .Single(finding => finding.Id == "gf.local.target_missing");
        TestAssert.Equal("NON-BLOCKING", localFinding.BlockingLabel);
        TestAssert.Equal(CoreValidationSeverity.Error, localFinding.Severity);
        TestAssert.True(panel.NextActions.Any(action => action.Contains("gf.local.target_missing", StringComparison.Ordinal)), "Panel should surface the missing local target action.");
    }

    public static void PanelValidationRefreshIsNonMutatingAndDeferredSafe()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var manifest = Manifest(
            ManualAddon("default_ui", "project_default", "addons/default-ui", "Project Default UI remains replaceable."),
            ManualAddon("optional_dialogue", "optional", "addons/dialogue", "Install only if dialogue is enabled."),
            ManualAddon("platform_steam", "platform_optional", "addons/platform/steam", "Configure Steam SDK only for Steam builds."));
        var settingsPath = Path.Combine(project.Root, "project.godot");
        var before = File.ReadAllText(settingsPath);

        var report = Validate(project.Root, manifest, new LockFile());
        var panel = CoreValidationPanelPresenter.Present(report);
        var after = File.ReadAllText(settingsPath);

        TestAssert.Equal(before, after);
        TestAssert.True(report.CoreBootable, "Deferred project default, optional, platform, and AI tooling absence must not block Runtime Core boot.");
        TestAssert.True(panel.NextActions.Any(action => action.Contains("gf.manifest.manual_source", StringComparison.Ordinal)), "Manual package guidance should remain visible.");
        TestAssert.True(panel.Limits.Any(limit => limit.Contains("does not enable plugins", StringComparison.Ordinal)), "Panel limits should document non-mutating refresh behavior.");
        TestAssert.True(panel.Limits.Any(limit => limit.Contains("write local AI state", StringComparison.Ordinal)), "Panel limits should document AI write avoidance.");
    }

    public static void PanelOutputDocumentsNoFalseEditorHeadlessClaims()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var report = Validate(project.Root, Manifest(ManualAddon("manual_optional", "optional", "addons/manual", "Do not include local generated content.")), new LockFile());
        var text = Flatten(CoreValidationPanelPresenter.Present(report));

        TestAssert.True(!text.Contains(project.Root, StringComparison.Ordinal), "Panel output should not leak absolute temporary project paths.");
        TestAssert.True(!text.Contains("EditorInterface", StringComparison.Ordinal), "Panel output should not claim direct editor API validation.");
        TestAssert.True(!text.Contains("GdUnit pass", StringComparison.OrdinalIgnoreCase), "Panel output should not claim GdUnit/headless execution.");
        TestAssert.True(text.Contains("does not enable plugins", StringComparison.Ordinal), "Panel output should document plugin enablement is not performed by validation refresh.");
        TestAssert.True(text.Contains("Godot editor/manual/screenshot evidence must be recorded separately as RUN or NOT RUN.", StringComparison.Ordinal), "Panel output should require explicit manual evidence status.");
    }

    public static void SprintEvidenceDocumentsPanelValidation()
    {
        var evidencePath = Path.Combine(RepositoryRoot(), "ccgs-data", "production", "qa", "evidence", "sprint-2-editor-core-validation-panel.md");
        var evidence = File.ReadAllText(evidencePath);

        TestAssert.True(evidence.Contains("GameFrameworkManagerCoreValidationPanelTests.cs", StringComparison.Ordinal), "Evidence should cite the panel integration test.");
        TestAssert.True(evidence.Contains("CoreValidationPanelPresenter", StringComparison.Ordinal), "Evidence should document the presenter binding.");
        TestAssert.True(evidence.Contains("Godot editor visual/manual walkthrough: NOT RUN", StringComparison.Ordinal), "Evidence should honestly record manual editor status.");
        TestAssert.True(evidence.Contains("Headless Godot/GdUnit: NOT RUN", StringComparison.Ordinal), "Evidence should honestly record headless/GdUnit status.");
        TestAssert.True(evidence.Contains("No screenshot captured", StringComparison.Ordinal), "Evidence should record screenshot status.");
    }

    private static CoreValidationReport Validate(string projectRoot, AddonManifest manifest, LockFile lockFile)
    {
        return new CoreValidationService().ValidateProject(projectRoot, manifest, lockFile);
    }

    private static TempProject CreateProject(bool includeAutoload, bool includeCoreScript, bool includeReadyAiState)
    {
        var project = new TempProject();
        var settings = "[application]" + Environment.NewLine +
                       "config/name=\"Core Validation Panel Test\"" + Environment.NewLine +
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
                string.Join(Environment.NewLine, AiFrameworkConfig.CreateDefault().GeneratedPaths) + Environment.NewLine);
        }

        return project;
    }

    private static AddonManifest Manifest(params AddonEntry[] addons)
    {
        return new AddonManifest
        {
            ManifestVersion = "1",
            GodotVersion = "4.7",
            Addons = addons.ToList()
        };
    }

    private static AddonEntry InstallableAddon(string id, string category, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = category,
            Version = "1.0.0",
            SourceKind = "zip",
            SourceUrl = "https://example.invalid/" + id + ".zip",
            TargetPath = targetPath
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

    private static LockFile Lock(string id, string category, string version, string targetPath)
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

    private static void AssertSummary(CoreValidationPanelReport panel, string label, string expected)
    {
        var row = panel.SummaryRows.Single(summary => summary.Label == label);
        TestAssert.Equal(expected, row.Value);
    }

    private static void AssertSection(CoreValidationPanelReport panel, string sectionName, CoreValidationStatus expectedStatus)
    {
        var section = panel.Sections.Single(item => item.Name == sectionName);
        TestAssert.Equal(expectedStatus, section.Status);
    }

    private static string SectionSignature(CoreValidationPanelSection section)
    {
        return section.Name + ":" + section.Status + ":" + string.Join(",", section.Findings.Select(finding => finding.BlockingLabel + "/" + finding.Severity + "/" + finding.Id));
    }

    private static string Flatten(CoreValidationPanelReport panel)
    {
        var lines = new List<string>();
        lines.AddRange(panel.SummaryRows.Select(row => row.Label + ": " + row.Value));
        foreach (var section in panel.Sections)
        {
            lines.Add(section.Name + ": " + section.Status + " - " + section.Summary);
            lines.AddRange(section.Findings.Select(finding => $"{finding.BlockingLabel} {finding.Severity}: {finding.Id} {finding.SystemId} {finding.Message} {finding.Action}"));
        }

        lines.AddRange(panel.NextActions);
        lines.AddRange(panel.Limits);
        return string.Join(Environment.NewLine, lines);
    }

    private static string RepositoryRoot()
    {
        var current = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (File.Exists(Path.Combine(current, "GameFramework-at-Godot.csproj")))
            {
                return current;
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }

        throw new DirectoryNotFoundException("Repository root was not found.");
    }
}
