internal static class S4Fix02UxArtBaselineTests
{
    private const string UxSpecRelativePath = "ccgs-data/design/ux/default-flow-minimal-ux-accessibility.md";
    private const string ArtBaselineRelativePath = "ccgs-data/design/art/framework-whitebox-art-baseline.md";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-ux-art-baseline.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-003-default-flow-ux-accessibility-and-art-baseline.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";

    public static void UxAccessibilitySpecExistsAndCoversDefaultFlow()
    {
        var ux = ReadRepositoryFile(UxSpecRelativePath);

        RequireContains(ux, "Default Flow 最小 UX 与可访问性基线", "UX spec should declare the default flow baseline.");
        RequireContains(ux, "BootScene -> Loading -> MainMenu", "UX spec should cover the current default runtime path.");
        RequireContains(ux, "Loading/MainMenu 最小 UX 规则", "UX spec should name the minimum UX rule scope.");
        RequireContains(ux, "默认最短可见时长：`750ms`", "UX spec should preserve the current Loading visibility baseline.");
        RequireContains(ux, "该延迟的默认启动预算：`1000ms`", "UX spec should preserve the Loading delay budget.");
        RequireContains(ux, "MainMenu 可到达不等于 Loading 可见。", "UX spec should reject false substitution.");
    }

    public static void UxAccessibilitySpecDefinesStatusInputReadabilityAndQaSteps()
    {
        var ux = ReadRepositoryFile(UxSpecRelativePath);

        RequireContains(ux, "状态优先级：Error > Degraded > Warning > Info > Idle", "UX spec should define status priority.");
        RequireContains(ux, "焦点与基础输入", "UX spec should define basic focus/input expectations.");
        RequireContains(ux, "`Enter` 或 `Space` 应触发当前 focus 的主操作", "UX spec should cover keyboard activation.");
        RequireContains(ux, "当前白盒基线允许 `Esc` 未绑定", "UX spec should cover Esc behavior without overclaiming.");
        RequireContains(ux, "对比度与可读性", "UX spec should define readability baseline.");
        RequireContains(ux, "本基线不声明正式 WCAG compliance。", "UX spec should avoid false accessibility compliance claims.");
        RequireContains(ux, "人工 QA 步骤", "UX spec should include manual QA steps.");
        RequireContains(ux, "将 Loading 结果记录为 `PASS`、`PASS WITH WARNINGS`、`NOT RUN` 或 `UNAVAILABLE`。", "UX spec should use approved evidence states.");
    }

    public static void WhiteboxArtBaselineExistsAndDefinesVisualRules()
    {
        var art = ReadRepositoryFile(ArtBaselineRelativePath);

        RequireContains(art, "Framework 白盒美术基线", "Art baseline should declare whitebox scope.");
        RequireContains(art, "白盒视觉基线", "Art baseline should define visual baseline.");
        RequireContains(art, "字体排版", "Art baseline should define typography.");
        RequireContains(art, "间距", "Art baseline should define spacing.");
        RequireContains(art, "占位风格", "Art baseline should define placeholder style.");
        RequireContains(art, "状态颜色", "Art baseline should define status colors.");
        RequireContains(art, "最终美术范围", "Art baseline should define final-art boundary.");
        RequireContains(art, "这些颜色只是白盒 UI 的审查指导，不是最终调色板批准。", "Art baseline should avoid final palette claims.");
    }

    public static void UxAndArtDocumentsDeferOutOfScopeSystems()
    {
        var ux = ReadRepositoryFile(UxSpecRelativePath);
        var art = ReadRepositoryFile(ArtBaselineRelativePath);
        var combined = ux + "\n" + art;

        RequireContains(combined, "FairyGUI/UIForm：本修复包范围外。", "Documents should defer FairyGUI/UIForm.");
        RequireContains(combined, "Final art：本修复包范围外。", "Documents should defer final art.");
        RequireContains(combined, "Audio/input/camera adapters：本修复包范围外。", "Documents should defer audio/input/camera adapters.");
        RequireContains(combined, "Full accessibility settings：本修复包范围外。", "Documents should defer full accessibility settings.");
        RequireContains(combined, "Complete Art Bible：本修复包范围外。", "Documents should defer complete Art Bible.");
        RequireContains(combined, "Complete UX pattern library：本修复包范围外。", "Documents should defer complete UX pattern library.");
    }

    public static void EvidenceLinksGateBlockerDocsAndCoverageStates()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-02 Story 003：UX 可访问性与美术基线证据", "Evidence should declare Story 003 scope.");
        RequireContains(evidence, "当前结果：`S4_FIX_02_UX_ART_BASELINE_CREATED`", "Evidence should record implementation result.");
        RequireContains(evidence, "ccgs-data/production/gate-checks/gate-production-to-polish-sprint-4-2026-07-01.md", "Evidence should link failed gate report.");
        RequireContains(evidence, "UX, accessibility, and visual source-of-truth artifacts are missing", "Evidence should map the target blocker.");
        RequireContains(evidence, UxSpecRelativePath, "Evidence should cite UX spec.");
        RequireContains(evidence, ArtBaselineRelativePath, "Evidence should cite art baseline.");
        RequireContains(evidence, "| Story 003 UX/art source docs | PASS |", "Evidence should mark the source docs as PASS.");
        RequireContains(evidence, "| Manual Godot editor walkthrough using the new checklist | NOT RUN |", "Evidence should not claim manual walkthrough ran.");
        RequireContains(evidence, "| Screenshot of Loading/MainMenu against the art baseline | UNAVAILABLE |", "Evidence should not claim screenshot automation.");
        RequireContains(evidence, "| Production -> Polish gate | FAIL |", "Evidence should keep the overall gate failed.");
        RequireContains(evidence, "| Stage advancement to Polish | NOT RUN |", "Evidence should not advance the stage.");
    }

    public static void StoryAndEpicReferenceUxArtEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, UxSpecRelativePath, "Story should cite the UX spec.");
        RequireContains(story, ArtBaselineRelativePath, "Story should cite the art baseline.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the evidence file.");
        RequireContains(story, "tests/integration/tools/S4Fix02UxArtBaselineTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_UX_ART_BASELINE_CREATED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-FIX-02 stories are in progress or complete after final story closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-003-default-flow-ux-accessibility-and-art-baseline.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 003 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 003 as active or complete: " + row);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }
}
