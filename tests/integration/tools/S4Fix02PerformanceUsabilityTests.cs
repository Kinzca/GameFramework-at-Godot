internal static class S4Fix02PerformanceUsabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-performance-usability.md";
    private const string SessionOneRelativePath = "ccgs-data/production/playtests/s4-fix-02-usability-session-01-install-validate.md";
    private const string SessionTwoRelativePath = "ccgs-data/production/playtests/s4-fix-02-usability-session-02-runtime-observation.md";
    private const string SessionThreeRelativePath = "ccgs-data/production/playtests/s4-fix-02-usability-session-03-diagnostics-handoff.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-006-runtime-performance-baseline-and-developer-usability-sessions.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";

    public static void EvidenceDeclaresPerformanceScopeBudgetAndResult()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-02 Story 006：Performance Baseline And Developer Usability Sessions 证据", "Evidence should declare Story 006 scope.");
        RequireContains(evidence, "当前结果：`S4_FIX_02_PERFORMANCE_USABILITY_BASELINE_CREATED`", "Evidence should record implementation result.");
        RequireContains(evidence, "60 FPS / 16.6ms", "Evidence should reference the technical performance budget.");
        RequireContains(evidence, "| Startup | PASS WITH WARNINGS |", "Evidence should include startup baseline.");
        RequireContains(evidence, "| Loading | PASS WITH WARNINGS |", "Evidence should include Loading baseline.");
        RequireContains(evidence, "| MainMenu | PASS WITH WARNINGS |", "Evidence should include MainMenu baseline.");
        RequireContains(evidence, "| Exact profiler/frame timing | NOT RUN |", "Evidence should avoid claiming exact frame timing.");
        RequireContains(evidence, "| Production -> Polish gate | FAIL |", "Evidence should keep the overall gate failed.");
    }

    public static void EvidenceDocumentsMethodEnvironmentCommandsAndLimits()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Measurement Method", "Evidence should document method.");
        RequireContains(evidence, "Environment:", "Evidence should document environment.");
        RequireContains(evidence, "Project: Godot 4.7 C# framework checkout.", "Evidence should document project environment.");
        RequireContains(evidence, "Commands/manual steps used or expected for this evidence package:", "Evidence should document commands/manual steps.");
        RequireContains(evidence, "`dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false`", "Evidence should include root build command.");
        RequireContains(evidence, "`dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build`", "Evidence should include registered runner command.");
        RequireContains(evidence, "Observed Values And Limits:", "Evidence should document observed values or qualitative limits.");
        RequireContains(evidence, "No exact frame-time sample is claimed", "Evidence should avoid false frame timing claims.");
        RequireContains(evidence, "Godot Profiler C# limitation is explicitly recorded", "Evidence should document profiler limitation.");
    }

    public static void DeveloperUsabilitySessionsExistAndAreSeparate()
    {
        var sessionOne = ReadRepositoryFile(SessionOneRelativePath);
        var sessionTwo = ReadRepositoryFile(SessionTwoRelativePath);
        var sessionThree = ReadRepositoryFile(SessionThreeRelativePath);

        RequireContains(sessionOne, "Session ID: S4PU-01", "Session 01 should have a stable ID.");
        RequireContains(sessionTwo, "Session ID: S4PU-02", "Session 02 should have a stable ID.");
        RequireContains(sessionThree, "Session ID: S4PU-03", "Session 03 should have a stable ID.");
        RequireContains(sessionOne, "Install / Validate / Startup / Default Flow", "Session 01 should cover install/validate/startup/default flow.");
        RequireContains(sessionTwo, "Loading / MainMenu Runtime Observation", "Session 02 should cover runtime observation.");
        RequireContains(sessionThree, "Diagnostics / Handoff Comprehension", "Session 03 should cover diagnostics and handoff comprehension.");

        TestAssert.True(SessionOneRelativePath != SessionTwoRelativePath, "Session 01 and Session 02 should be separate reports.");
        TestAssert.True(SessionTwoRelativePath != SessionThreeRelativePath, "Session 02 and Session 03 should be separate reports.");
    }

    public static void UsabilitySessionsCoverRequiredWorkflowObservationAndConfusionLoops()
    {
        var combined = ReadRepositoryFile(SessionOneRelativePath)
            + "\n" + ReadRepositoryFile(SessionTwoRelativePath)
            + "\n" + ReadRepositoryFile(SessionThreeRelativePath);

        RequireContains(combined, "install/validate/startup/default flow", "Sessions should cover install/validate/startup/default flow.");
        RequireContains(combined, "diagnostics comprehension", "Sessions should cover diagnostics comprehension.");
        RequireContains(combined, "Loading/MainMenu observation", "Sessions should cover Loading/MainMenu observation.");
        RequireContains(combined, "Confusion Loops", "Sessions should document confusion loops.");
        RequireContains(combined, "developer-facing framework usability", "Sessions should frame the work as developer-facing framework usability.");
        RequireContains(combined, "gameplay fun validation", "Sessions should explicitly reject gameplay fun validation.");
    }

    public static void FindingsHaveSeverityAndDispositionCoverage()
    {
        var combined = ReadRepositoryFile(EvidenceRelativePath)
            + "\n" + ReadRepositoryFile(SessionOneRelativePath)
            + "\n" + ReadRepositoryFile(SessionTwoRelativePath)
            + "\n" + ReadRepositoryFile(SessionThreeRelativePath);

        RequireContains(combined, "Severity", "Findings should have severity.");
        RequireContains(combined, "Disposition", "Findings should have disposition.");
        RequireContains(combined, "Fixed", "Findings should include fixed disposition.");
        RequireContains(combined, "Accepted Risk", "Findings should include accepted risk disposition.");
        RequireContains(combined, "Deferred", "Findings should include deferred disposition.");
        RequireContains(combined, "Blocker", "Findings should include blocker disposition.");
        RejectContains(combined, "Unreviewed", "Story 006 should not leave unreviewed findings.");
    }

    public static void EvidenceRejectsGameplayReleaseAndProfilerClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Gameplay fun validation | NOT RUN |", "Evidence should reject gameplay fun validation.");
        RequireContains(evidence, "| Release performance certification | NOT RUN |", "Evidence should reject release performance certification.");
        RequireContains(evidence, "| Full profiler tooling | NOT RUN |", "Evidence should reject full profiler tooling.");
        RequireContains(evidence, "not equivalent to formal platform performance certification", "Evidence should avoid certification claims.");
        RejectContains(evidence, "| Gameplay fun validation | PASS |", "Evidence must not claim gameplay fun validation passed.");
        RejectContains(evidence, "| Exact profiler/frame timing | PASS |", "Evidence must not claim exact profiler timing passed.");
        RejectContains(evidence, "| Production -> Polish gate | PASS |", "Evidence must not claim the gate passed.");
    }

    public static void StoryAndEpicReferencePerformanceUsabilityEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the performance/usability evidence file.");
        RequireContains(story, SessionOneRelativePath, "Story should cite session 01.");
        RequireContains(story, SessionTwoRelativePath, "Story should cite session 02.");
        RequireContains(story, SessionThreeRelativePath, "Story should cite session 03.");
        RequireContains(story, "tests/integration/tools/S4Fix02PerformanceUsabilityTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_PERFORMANCE_USABILITY_BASELINE_CREATED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-FIX-02 stories are in progress or complete after final story closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-006-runtime-performance-baseline-and-developer-usability-sessions.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 006 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 006 as active or complete: " + row);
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

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }
}
