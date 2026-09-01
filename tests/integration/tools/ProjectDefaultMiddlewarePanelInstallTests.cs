using GameFrameworkManager.Core.Services;

internal static class ProjectDefaultMiddlewarePanelInstallTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-middleware-panel-installability.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/story-004-panel-middleware-install-workflow-and-diagnostics-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/EPIC.md";

    public static void PanelReportShowsFairyGuiAndSoundManagerInstallabilityRows()
    {
        var report = LoadReport();
        var fairyGui = Row(report, "fairygui");
        var soundManager = Row(report, "sound_manager");

        TestAssert.Equal("ACTIONABLE", report.OverallStatus);
        TestAssert.True(report.CoreBootable, "Middleware panel report must keep Runtime Core bootable.");
        TestAssert.True(!report.DefaultFlowBlocked, "Middleware absence must not block the current Default Flow fallback.");

        TestAssert.Equal("ui_middleware", fairyGui.Kind);
        TestAssert.Equal("LOCAL_DIRECTORY", fairyGui.SourceState);
        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", fairyGui.Installability);
        TestAssert.True(fairyGui.CanInstallFromPanel, "FairyGUI package source should expose a deterministic one-click install plan.");
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", fairyGui.ProjectReadiness);
        TestAssert.Equal("TARGET_MISSING", fairyGui.LocalFilePresence);
        TestAssert.Equal("NOT_ENABLED", fairyGui.EditorPluginEnablement);
        RequireContains(fairyGui.InstallCommand, "install-addon fairygui", "FairyGUI row should expose the local package install command.");

        TestAssert.Equal("audio_middleware", soundManager.Kind);
        TestAssert.Equal("PINNED_ZIP", soundManager.SourceState);
        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", soundManager.Installability);
        TestAssert.True(soundManager.CanInstallFromPanel, "SoundManager pinned zip should expose an install plan.");
        RequireContains(soundManager.InstallCommand, "install-addon sound_manager", "SoundManager row should expose executable CLI install evidence.");
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", soundManager.ProjectReadiness);
    }

    public static void ReportSeparatesCliLocalEditorAndProjectReadiness()
    {
        var report = LoadReport();
        var soundManager = Row(report, "sound_manager");

        RequireContains(string.Join('\n', report.EvidenceBoundaries), "CLI file installation:", "Report should separate CLI file installation.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Local file presence:", "Report should separate local file presence.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Godot editor plugin enablement:", "Report should separate editor plugin enablement.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Project readiness:", "Report should separate project readiness.");

        TestAssert.Equal("ABSENT", soundManager.LockState);
        TestAssert.Equal("TARGET_MISSING", soundManager.LocalFilePresence);
        TestAssert.Equal("NOT_ENABLED", soundManager.EditorPluginEnablement);
        TestAssert.True(soundManager.ProjectReadiness != "READY", "Install plan availability must not be collapsed into project readiness.");
    }

    public static void DiagnosticsCoverRequiredInstallFailureStates()
    {
        var report = LoadReport();
        var codes = report.Diagnostics.Select(diagnostic => diagnostic.Code).ToHashSet(StringComparer.Ordinal);
        var catalogCodes = report.DiagnosticCatalog.Select(diagnostic => diagnostic.Code).ToHashSet(StringComparer.Ordinal);

        RequireDiagnostic(codes, "gf.middleware.lock_absent");
        RequireDiagnostic(codes, "gf.middleware.target_missing");
        RequireDiagnostic(codes, "gf.middleware.plugin_not_enabled");
        RequireDiagnostic(codes, "gf.middleware.install_plan_available");
        TestAssert.True(!codes.Contains("gf.middleware.manual_only"), "Reproducible local package sources must not be reported as manual-only.");
        RequireDiagnostic(catalogCodes, "gf.middleware.download_unavailable");
        RequireDiagnostic(catalogCodes, "gf.middleware.download_failed");
        RequireDiagnostic(catalogCodes, "gf.middleware.archive_subdir_mismatch");
        RequireDiagnostic(catalogCodes, "gf.middleware.rollback_required");
        RequireDiagnostic(catalogCodes, "gf.middleware.recovery_required");
        TestAssert.True(!codes.Contains("gf.middleware.download_failed"), "Active diagnostics must not render unoccurred catalog-only download failures.");
        TestAssert.True(!codes.Contains("gf.middleware.rollback_required"), "Active diagnostics must not render unoccurred catalog-only rollback states.");

        TestAssert.True(report.Diagnostics.All(diagnostic => !diagnostic.BlocksCoreBoot), "Middleware install diagnostics must not block Runtime Core boot.");
        TestAssert.True(report.Diagnostics.All(diagnostic => !diagnostic.BlocksDefaultFlow), "Middleware install diagnostics must not block current Default Flow fallback.");
        TestAssert.True(report.DiagnosticCatalog.All(diagnostic => !diagnostic.BlocksCoreBoot), "Middleware diagnostic catalog entries must not block Runtime Core boot.");
        TestAssert.True(report.DiagnosticCatalog.All(diagnostic => !diagnostic.BlocksDefaultFlow), "Middleware diagnostic catalog entries must not block current Default Flow fallback.");
    }

    public static void DriftFixtureReportsLockDriftAndPluginCfgMissingSeparately()
    {
        using var temp = new TempProject();
        CopyRepositoryFile("framework.addons.json", temp.Root);
        Directory.CreateDirectory(Path.Combine(temp.Root, "addons", "sound_manager"));
        File.WriteAllText(
            Path.Combine(temp.Root, "framework.addons.lock.json"),
            """
            {
              "lock_version": "1",
              "installed": [
                {
                  "id": "sound_manager",
                  "name": "Sound Manager",
                  "category": "project_default",
                  "version": "old",
                  "source_url": "https://example.invalid/old.zip",
                  "target_path": "addons/sound_manager",
                  "enabled": true
                }
              ]
            }
            """);
        File.WriteAllText(Path.Combine(temp.Root, "project.godot"), "");

        var report = new ProjectDefaultMiddlewarePanelReportProxy(ProjectDefaultMiddlewarePanelPresenter.Present(temp.Root));
        var soundManager = Row(report, "sound_manager");
        var codes = soundManager.Diagnostics.Select(diagnostic => diagnostic.Code).ToHashSet(StringComparer.Ordinal);

        TestAssert.Equal("DRIFT", soundManager.LockState);
        TestAssert.Equal("PLUGIN_CFG_MISSING", soundManager.LocalFilePresence);
        RequireDiagnostic(codes, "gf.middleware.lock_drift");
        RequireDiagnostic(codes, "gf.middleware.plugin_cfg_missing");
    }

    public static void EvidenceDocumentsPanelCliBoundariesAndCoreFallback()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_FIX_04_MIDDLEWARE_PANEL_INSTALLABILITY_READY`", "Evidence should record implementation result.");
        RequireContains(evidence, "| `fairygui` | `MANUAL_ONLY` | `MANUAL_ONLY` | `ABSENT` | `PRESENT` | `ENABLED` | `LOCAL_PLUGIN_READY_MANUAL` |", "Evidence should record FairyGUI local manual row.");
        RequireContains(evidence, "| `sound_manager` | `PINNED_ZIP` | `INSTALL_PLAN_AVAILABLE` |", "Evidence should record SoundManager install plan row.");
        RequireContains(evidence, "CLI file installation", "Evidence should separate CLI file installation.");
        RequireContains(evidence, "Local file presence", "Evidence should separate local file presence.");
        RequireContains(evidence, "Godot editor plugin enablement", "Evidence should separate editor enablement.");
        RequireContains(evidence, "Project readiness", "Evidence should separate project readiness.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should record non-Core-blocking state.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should record Default Flow fallback as non-blocking.");
        RejectContains(evidence, "| FairyGUI automatic install | PASS |", "Evidence must not claim FairyGUI automatic install success.");
        RejectContains(evidence, "| SoundManager editor enablement | PASS |", "Evidence must not claim editor enablement success.");
    }

    public static void StoryAndEpicReferencePanelInstallEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite middleware panel installability evidence.");
        RequireContains(story, "tests/integration/tools/ProjectDefaultMiddlewarePanelInstallTests.cs", "Story should cite the targeted panel installability test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-panel-middleware-install-workflow-and-diagnostics-evidence.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);
    }

    private static ProjectDefaultMiddlewarePanelReportProxy LoadReport()
    {
        var report = ProjectDefaultMiddlewarePanelPresenter.Present(TestRepository.FindRepositoryRoot());
        return new ProjectDefaultMiddlewarePanelReportProxy(report);
    }

    private static ProjectDefaultMiddlewarePanelRowProxy Row(ProjectDefaultMiddlewarePanelReportProxy report, string id)
    {
        var row = report.Rows.SingleOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        TestAssert.True(row is not null, "Expected middleware row: " + id);
        return new ProjectDefaultMiddlewarePanelRowProxy(row!);
    }

    private static void CopyRepositoryFile(string relativePath, string destinationRoot)
    {
        var source = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        var target = Path.Combine(destinationRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: true);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireDiagnostic(ISet<string> codes, string code)
    {
        TestAssert.True(codes.Contains(code), "Expected diagnostic code: " + code);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }

    private sealed class ProjectDefaultMiddlewarePanelReportProxy
    {
        public ProjectDefaultMiddlewarePanelReportProxy(GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelReport report)
        {
            OverallStatus = report.OverallStatus;
            CoreBootable = report.CoreBootable;
            DefaultFlowBlocked = report.DefaultFlowBlocked;
            Rows = report.Rows;
            Diagnostics = report.Diagnostics;
            DiagnosticCatalog = report.DiagnosticCatalog;
            EvidenceBoundaries = report.EvidenceBoundaries;
        }

        public string OverallStatus { get; }

        public bool CoreBootable { get; }

        public bool DefaultFlowBlocked { get; }

        public IReadOnlyList<GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelRow> Rows { get; }

        public IReadOnlyList<GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelDiagnostic> Diagnostics { get; }

        public IReadOnlyList<GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelDiagnostic> DiagnosticCatalog { get; }

        public IReadOnlyList<string> EvidenceBoundaries { get; }
    }

    private sealed class ProjectDefaultMiddlewarePanelRowProxy
    {
        public ProjectDefaultMiddlewarePanelRowProxy(GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelRow row)
        {
            Id = row.Id;
            Kind = row.Kind;
            SourceState = row.SourceState;
            Installability = row.Installability;
            LockState = row.LockState;
            LocalFilePresence = row.LocalFilePresence;
            EditorPluginEnablement = row.EditorPluginEnablement;
            ProjectReadiness = row.ProjectReadiness;
            CanInstallFromPanel = row.CanInstallFromPanel;
            InstallCommand = row.InstallCommand;
            ManualBlocker = row.ManualBlocker;
            Diagnostics = row.Diagnostics;
        }

        public string Id { get; }

        public string Kind { get; }

        public string SourceState { get; }

        public string Installability { get; }

        public string LockState { get; }

        public string LocalFilePresence { get; }

        public string EditorPluginEnablement { get; }

        public string ProjectReadiness { get; }

        public bool CanInstallFromPanel { get; }

        public string InstallCommand { get; }

        public string ManualBlocker { get; }

        public IReadOnlyList<GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelDiagnostic> Diagnostics { get; }
    }
}
