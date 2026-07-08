internal static class VersionRuntimeHealthEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-version-runtime-health.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-version-environment-compatibility-service/story-006-root-integration-version-health-evidence-and-build-handoff.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-version-environment-compatibility-service/EPIC.md";

    public static void EvidenceRecordsRootIntegrationAndHealthSnapshot()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "GF-VERSION Runtime Health Evidence", "Evidence should declare the Story 006 scope.");
        RequireContains(evidence, "Current verdict: `PASS - ROOT INTEGRATED / LOCAL PLACEHOLDER METADATA`", "Evidence should state the current root integration verdict.");
        RequireContains(evidence, "`IVersionService` is registered by `FrameworkRootRuntime` as a required Core lifecycle service.", "Evidence should record root registration.");
        RequireContains(evidence, "`VersionService.GetHealthSnapshot()` exposes sanitized runtime identity fields.", "Evidence should record the health snapshot API.");
        RequireContains(evidence, "`HealthStatus.Degraded` when build-info metadata is missing or malformed, without blocking Core boot.", "Evidence should document degraded metadata behavior.");
        RequireContains(evidence, "FrameworkVersion=`0.1.0-dev`", "Evidence should record framework version.");
        RequireContains(evidence, "AppVersion=`0.1.0-dev`", "Evidence should record app version.");
        RequireContains(evidence, "BuildId=`local-editor-placeholder`", "Evidence should record the committed local/editor placeholder build id.");
        RequireContains(evidence, "BuildNumber=`0`", "Evidence should record build number.");
        RequireContains(evidence, "ConfigBuildId=`local-config-placeholder`", "Evidence should record config build id.");
        RequireContains(evidence, "ResourceManifestVersion=`local-resource-placeholder`", "Evidence should record resource manifest version.");
        RequireContains(evidence, "Channel=`dev`", "Evidence should record channel.");
        RequireContains(evidence, "Environment=`local`", "Evidence should record environment.");
        RequireContains(evidence, "Platform=`editor`", "Evidence should record platform.");
        RequireContains(evidence, "BuildMode=`Development`", "Evidence should record build mode.");
    }

    public static void EvidenceDefinesGfBuildHandoffBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "GF-BUILD Handoff Boundary", "Evidence should include the GF-BUILD handoff.");
        RequireContains(evidence, "GF-VERSION consumes `addons/game_framework/generated/version/build-info.json` but does not generate release metadata.", "Evidence should separate runtime consumption from build generation.");
        RequireContains(evidence, "Future GF-BUILD must replace placeholder metadata with authoritative framework/app/build/config/resource/channel/environment/platform/build mode fields.", "Evidence should name future authoritative metadata ownership.");
        RequireContains(evidence, "No BuildCLI, export profile, signing, CDN upload, patch manifest download, platform SDK, or network transport is implemented by this Story.", "Evidence should keep deferred build/release systems out of scope.");
        RequireContains(evidence, "Missing or malformed metadata emits `gf.version.build_info.*` diagnostics and leaves Core boot valid.", "Evidence should record non-blocking diagnostics.");
        RequireContains(evidence, "No user-home absolute paths, tokens, credentials, or machine-local paths are recorded.", "Evidence should state sanitization.");
        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should not include machine-local user paths.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not leave TBD gate states.");
    }

    public static void StoryAndEpicReferenceRuntimeHealthEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, EvidenceRelativePath, "Story should cite the required evidence file.");
        RequireContains(story, "tests/integration/core/VersionServiceRootIntegrationTests.cs", "Story should cite root integration tests.");
        RequireContains(story, "tests/integration/tools/VersionRuntimeHealthEvidenceTests.cs", "Story should cite evidence tests.");
        RequireContains(epic, "story-006-root-integration-version-health-evidence-and-build-handoff.md", "Epic should list Story 006.");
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
