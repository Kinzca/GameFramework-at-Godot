internal static class NetworkRuntimeHealthEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-network-runtime-health.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-network-boundary-offline-safe-adapters/story-006-root-integration-network-health-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-network-boundary-offline-safe-adapters/EPIC.md";

    public static void EvidenceRecordsRootIntegrationAndNetworkHealthSnapshot()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "GF-NETWORK Runtime Health Evidence", "Evidence should declare the Story 006 scope.");
        RequireContains(evidence, "Current verdict: `PASS - ROOT INTEGRATED / OFFLINE-SAFE FALLBACK`", "Evidence should state the current root integration verdict.");
        RequireContains(evidence, "`INetworkRequestService`, `IDownloadService`, and `IRealtimeConnectionService` are registered by `FrameworkRootRuntime` as non-required replaceable Core adapter slots.", "Evidence should record adapter slot registration.");
        RequireContains(evidence, "`INetworkHealthService` is registered as a non-required Core aggregation service.", "Evidence should record network health service registration.");
        RequireContains(evidence, "`NetworkHealthSnapshot` exposes request/download/realtime availability, adapter kind, offline state, endpoint policy status, last issue code, and boot-blocking state.", "Evidence should record the snapshot model.");
        RequireContains(evidence, "`HealthStatus.Degraded` when only offline fallback adapters are present, without blocking Core boot.", "Evidence should document fallback degraded behavior.");
        RequireContains(evidence, "`gf.network.request.adapter.unavailable`", "Evidence should include request fallback diagnostic code.");
        RequireContains(evidence, "`gf.network.download.adapter.unavailable`", "Evidence should include download fallback diagnostic code.");
        RequireContains(evidence, "`gf.network.realtime.adapter.unavailable`", "Evidence should include realtime fallback diagnostic code.");
    }

    public static void EvidenceDefinesDeferredLiveNetworkBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Deferred Live Network Scope", "Evidence should include deferred scope.");
        RequireContains(evidence, "No live HTTP transport, WebSocket transport, TCP transport, GeekServer integration, Protobuf protocol generation, CDN upload/download deployment, Platform SDK network feature, or patch activation is implemented by this Story.", "Evidence should not overclaim deferred live network work.");
        RequireContains(evidence, "Endpoint policy checks remain pre-transport gates and do not open sockets.", "Evidence should document endpoint policy boundaries.");
        RequireContains(evidence, "Download results remain staged-only and do not activate GF-RESOURCE patch catalogs.", "Evidence should keep download/resource responsibilities separate.");
        RequireContains(evidence, "No tokens, cookies, authorization headers, request bodies, local machine paths, or raw transport objects are recorded.", "Evidence should document redaction policy.");
        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should not include machine-local user paths.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not leave TBD gate states.");
    }

    public static void StoryAndEpicReferenceNetworkRuntimeHealthEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, EvidenceRelativePath, "Story should cite the required evidence file.");
        RequireContains(story, "tests/integration/core/NetworkServiceRootIntegrationTests.cs", "Story should cite root integration tests.");
        RequireContains(story, "tests/integration/tools/NetworkRuntimeHealthEvidenceTests.cs", "Story should cite evidence tests.");
        RequireContains(epic, "story-006-root-integration-network-health-evidence.md", "Epic should list Story 006.");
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
