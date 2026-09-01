using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class Sprint4ReadinessToolchainSyncTests
{
    public static void SprintStatusEvidenceDocumentsCurrentTaskAndCarryoverDrift()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence(root);
        var story = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "epics", "sprint-4-readiness-toolchain-sync", "story-001-sprint-4-readiness-toolchain-sync-evidence.md"));
        var epic = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "epics", "sprint-4-readiness-toolchain-sync", "EPIC.md"));
        var sprintStatus = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "sprint-status.yaml"));

        RequireEvidence(evidence, "Sprint 4 Readiness Toolchain Sync Evidence");
        RequireEvidence(evidence, "| Sprint 4 active status | PASS |");
        RequireEvidence(evidence, "| Sprint 3 S3-01 carryover | DOCUMENTED |");
        RequireEvidence(evidence, "ccgs-data is ignored by git");
        RequireEvidence(evidence, "S4-01");
        TestAssert.True(sprintStatus.Contains("sprint: 4", StringComparison.Ordinal), "Sprint status should point at Sprint 4.");
        TestAssert.True(sprintStatus.Contains("id: \"S4-01\"", StringComparison.Ordinal), "S4-01 should be present in sprint status.");
        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) ||
            story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should no longer be Todo after dev-story starts.");
        TestAssert.True(
            epic.Contains("| 001 | [Sprint 4 Readiness Toolchain Sync Evidence](story-001-sprint-4-readiness-toolchain-sync-evidence.md) | Integration | In Progress |", StringComparison.Ordinal) ||
            epic.Contains("| 001 | [Sprint 4 Readiness Toolchain Sync Evidence](story-001-sprint-4-readiness-toolchain-sync-evidence.md) | Integration | Complete |", StringComparison.Ordinal),
            "Sprint 4 readiness epic table should mirror the active story state.");
    }

    public static void GfDefaultFlowEpicStatusDriftIsResolved()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence(root);
        var epic = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "epics", "gf-default-flow", "EPIC.md"));

        TestAssert.True(epic.Contains("status: \"Complete\"", StringComparison.Ordinal), "gf-default-flow Epic frontmatter should be Complete.");
        RequireEvidence(evidence, "| gf-default-flow Epic frontmatter | RESOLVED |");
        RequireEvidence(evidence, "`Ready` -> `Complete`");
        for (var storyNumber = 1; storyNumber <= 6; storyNumber++)
        {
            var marker = $"| 00{storyNumber} |";
            var line = epic
                .Split([Environment.NewLine], StringSplitOptions.None)
                .FirstOrDefault(candidate => candidate.StartsWith(marker, StringComparison.Ordinal));
            TestAssert.True(line is not null && line.Contains("| Complete |", StringComparison.Ordinal), $"{marker} should be Complete.");
        }
    }

    public static void CoreValidateSeparatesBootabilityFromToolingDrift()
    {
        using var project = CreateBootableProject();
        var manifest = Manifest(
            InstallableAddon("gdscript_toolkit", "core", ".godot/gfg_tools/gdscript-toolkit"),
            InstallableAddon("luban", "core", ".godot/gfg_tools/luban"));
        var lockFile = Lock(
            ("gdscript_toolkit", "core", "1.0.0", ".godot/gfg_tools/gdscript-toolkit"),
            ("luban", "core", "1.0.0", ".godot/gfg_tools/luban"));

        var report = new CoreValidationService().ValidateProject(project.Root, manifest, lockFile);
        var output = CoreValidationCliOutput.Format(report);

        TestAssert.Equal(CoreValidationStatus.Degraded, report.OverallStatus);
        TestAssert.True(report.CoreBootable, "Missing locked tool targets should not block Runtime Core boot.");
        TestAssert.Equal(0, CoreValidationCliOutput.GetExitCode(report));
        AssertMissingTarget(report, "gdscript_toolkit", ".godot/gfg_tools/gdscript-toolkit");
        AssertMissingTarget(report, "luban", ".godot/gfg_tools/luban");
        AssertContains(output, "Overall Status: Degraded");
        AssertContains(output, "Core Bootable: yes");
        AssertContains(output, "Exit Code: 0");
        AssertContains(output, "Error: gf.local.target_missing (GF-MANIFEST) BlocksCoreBoot=no");
    }

    public static void EvidenceRecordsManifestLockTargetDriftForSprint4Prerequisites()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence(root);
        var manifest = File.ReadAllText(Path.Combine(root, "framework.addons.json"));
        var lockFile = File.ReadAllText(Path.Combine(root, "framework.addons.lock.json"));

        foreach (var addonId in new[] { "gdscript_toolkit", "luban", "gdunit4", "godot_mcp", "input_helper", "phantom_camera", "godotsize" })
        {
            TestAssert.True(manifest.Contains($"\"id\": \"{addonId}\"", StringComparison.Ordinal), $"Manifest should contain {addonId}.");
            TestAssert.True(lockFile.Contains($"\"id\": \"{addonId}\"", StringComparison.Ordinal), $"Lock file should contain {addonId}.");
            RequireEvidence(evidence, $"| `{addonId}` |");
        }

        RequireEvidence(evidence, "| `gdscript_toolkit` | `.godot/gfg_tools/gdscript-toolkit` | MISSING | Error | no |");
        RequireEvidence(evidence, "| `luban` | `.godot/gfg_tools/luban` | MISSING | Error | no |");
        RequireEvidence(evidence, "| `godot_mcp` | `addons/godot_mcp` | PRESENT | Info | no |");
    }

    public static void EvidenceRecordsExactCommandsAndHonestUnavailableBoundaries()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence(root);

        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate");
        RequireEvidence(evidence, "git diff --check");
        RequireEvidence(evidence, "| Godot editor | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Export presets | MISSING |");
        RequireEvidence(evidence, "| CI workflow | MISSING |");
        RejectFalsePass(evidence, "Godot editor");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Export presets");
        RejectFalsePass(evidence, "CI workflow");
    }

    public static void ScopeBoundaryExcludesRuntimeSceneLubanConfigResourceAndUiWork()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence(root);
        var story = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "epics", "sprint-4-readiness-toolchain-sync", "story-001-sprint-4-readiness-toolchain-sync-evidence.md"));

        RequireEvidence(evidence, "No `.tscn` scene files were created in this story.");
        RequireEvidence(evidence, "No Luban baseline was copied in this story.");
        RequireEvidence(evidence, "No `IConfigService`, `IResourceService`, scene transition implementation, or UI adapter was added in this story.");
        TestAssert.True(story.Contains("does not create Godot scenes", StringComparison.Ordinal), "Story scope should exclude scene creation.");
        TestAssert.True(story.Contains("copy Luban files", StringComparison.Ordinal), "Story scope should exclude Luban copy.");
        TestAssert.True(story.Contains("implement `IConfigService`", StringComparison.Ordinal), "Story scope should exclude config implementation.");
        TestAssert.True(story.Contains("implement `IResourceService`", StringComparison.Ordinal), "Story scope should exclude resource implementation.");
        TestAssert.True(story.Contains("add UI adapters", StringComparison.Ordinal), "Story scope should exclude UI adapters.");
    }

    private static TempProject CreateBootableProject()
    {
        var project = new TempProject();
        File.WriteAllText(
            Path.Combine(project.Root, "project.godot"),
            "[application]" + Environment.NewLine +
            "config/name=\"Sprint4 Readiness\"" + Environment.NewLine +
            Environment.NewLine +
            "[autoload]" + Environment.NewLine +
            "GameFrameworkRoot=\"*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs\"" + Environment.NewLine);

        var scriptPath = Path.Combine(project.Root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);
        File.WriteAllText(scriptPath, "using Godot; public partial class GameFrameworkRoot : Node { }" + Environment.NewLine);

        Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-upstream"));
        Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-core"));
        Directory.CreateDirectory(Path.Combine(project.Root, "ccgs-data"));
        Directory.CreateDirectory(Path.Combine(project.Root, ".agents"));
        File.WriteAllText(Path.Combine(project.Root, ".ccgs-core", "init.sh"), "#!/bin/bash" + Environment.NewLine);
        File.WriteAllText(Path.Combine(project.Root, "AGENTS.md"), "local entry" + Environment.NewLine);
        File.WriteAllText(
            Path.Combine(project.Root, ".gitignore"),
            string.Join(Environment.NewLine, AiFrameworkConfig.CreateDefault().GeneratedPaths) + Environment.NewLine);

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
            Kind = "external_tool",
            SourceKind = "zip",
            SourceUrl = "https://example.invalid/" + id + ".zip",
            TargetPath = targetPath
        };
    }

    private static LockFile Lock(params (string Id, string Category, string Version, string TargetPath)[] entries)
    {
        return new LockFile
        {
            Installed = entries
                .Select(entry => new LockEntry
                {
                    Id = entry.Id,
                    Name = entry.Id,
                    Category = entry.Category,
                    Version = entry.Version,
                    TargetPath = entry.TargetPath,
                    Enabled = false
                })
                .ToList()
        };
    }

    private static void AssertMissingTarget(CoreValidationReport report, string addonId, string targetPath)
    {
        var finding = report.LocalFilePresence.Findings.FirstOrDefault(candidate =>
            candidate.Id == "gf.local.target_missing" &&
            candidate.Context.TryGetValue("addon_id", out var id) &&
            id == addonId);

        TestAssert.True(finding is not null, $"Expected missing target finding for {addonId}.");
        TestAssert.Equal(CoreValidationSeverity.Error, finding!.Severity);
        TestAssert.True(!finding.BlocksCoreBoot, $"{addonId} local drift should not block Core boot.");
        TestAssert.True(
            finding.Context.TryGetValue("target_path", out var actualTargetPath) && actualTargetPath == targetPath,
            $"{addonId} target path should be recorded.");
    }

    private static string ReadEvidence(string root)
    {
        var evidencePath = Path.Combine(root, "ccgs-data", "production", "qa", "evidence", "sprint-4-readiness-toolchain-sync.md");
        TestAssert.True(File.Exists(evidencePath), "Sprint 4 readiness evidence should exist.");
        return File.ReadAllText(evidencePath);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), "Evidence should include: " + expected);
    }

    private static void AssertContains(IReadOnlyList<string> lines, string expected)
    {
        TestAssert.True(lines.Any(line => line.Contains(expected, StringComparison.Ordinal)), "Expected output line containing: " + expected);
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }
}
