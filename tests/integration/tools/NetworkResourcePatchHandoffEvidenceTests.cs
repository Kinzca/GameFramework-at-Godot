internal static class NetworkResourcePatchHandoffEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-network-resource-patch-handoff.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-network-boundary-offline-safe-adapters/story-007-resource-patch-download-handoff-boundary-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-network-boundary-offline-safe-adapters/EPIC.md";

    public static void EvidenceRecordsPatchHandoffBoundaryAndStatuses()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "GF-NETWORK Resource Patch Handoff Evidence", "Evidence should declare the Story 007 scope.");
        RequireContains(evidence, "Current verdict: `PASS - HANDOFF BOUNDARY / ACTIVATION DEFERRED`", "Evidence should state the current handoff verdict.");
        RequireContains(evidence, "`NetworkResourcePatchHandoffCandidate`", "Evidence should name the handoff candidate model.");
        RequireContains(evidence, "`NetworkResourcePatchHandoffPolicy`", "Evidence should name the handoff policy.");
        RequireContains(evidence, "`DownloadStaged`", "Evidence should distinguish staged downloads.");
        RequireContains(evidence, "`HandoffEligible`", "Evidence should distinguish eligible handoff.");
        RequireContains(evidence, "`ResourceValidationPending`", "Evidence should distinguish pending validation.");
        RequireContains(evidence, "`ResourceValidationFailed`", "Evidence should distinguish validation failure.");
        RequireContains(evidence, "`ActivationDeferred`", "Evidence should distinguish deferred activation.");
        RequireContains(evidence, "candidate id, endpoint id, manifest/resource version ids, approved `user://` staging path, expected hash, expected size, byte count, and sanitized source category", "Evidence should record metadata coverage.");
    }

    public static void EvidenceDocumentsDeferredActivationAndLiveNetworkScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "GF-NETWORK does not activate, deactivate, rollback, mount packs, rewrite active catalogs, or change resource-key precedence.", "Evidence should not overclaim patch ownership.");
        RequireContains(evidence, "No live HTTP adapter, CDN discovery, CDN upload, pack mounting, patch activation, rollback, GeekServer, Protobuf, auth/session, Platform SDK, or remote deployment behavior is implemented by this Story.", "Evidence should list deferred live network and activation scope.");
        RequireContains(evidence, "GF-RESOURCE remains responsible for validation, activation, fallback, rollback, and resource-key precedence.", "Evidence should preserve GF-RESOURCE ownership.");
        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should not include machine-local user paths.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not leave TBD gate states.");
    }

    public static void StoryAndEpicReferencePatchHandoffEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, EvidenceRelativePath, "Story should cite the required evidence file.");
        RequireContains(story, "tests/integration/core/NetworkResourcePatchHandoffTests.cs", "Story should cite handoff integration tests.");
        RequireContains(story, "tests/integration/tools/NetworkResourcePatchHandoffEvidenceTests.cs", "Story should cite evidence tests.");
        RequireContains(epic, "story-007-resource-patch-download-handoff-boundary-evidence.md", "Epic should list Story 007.");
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
