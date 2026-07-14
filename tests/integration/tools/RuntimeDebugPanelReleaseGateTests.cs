using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class RuntimeDebugPanelReleaseGateTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-debugger-runtime-panel.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/story-005-release-gating-redaction-and-debug-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/EPIC.md";

    public static void ReleaseModeDisablesProjectDefaultPanelAndReturnsReleaseDisabledReport()
    {
        var host = new RecordingRuntimeDebugPanelHost();
        var adapter = CreateAdapter(
            host,
            new ProjectDefaultRuntimeDebugPanelOptions(),
            VersionBuildMode.Release);

        var result = adapter.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!result.Succeeded, "Release mode should not open the visible runtime debug panel.");
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Disabled, result.Status);
        TestAssert.Equal("gf.debug.panel.release_disabled", result.ErrorCode);
        TestAssert.Equal(0, host.OpenCount);
        TestAssert.True(result.Report is not null, "Release-disabled result should still carry safe evidence model.");
        TestAssert.Equal("gf-debug.project-default", result.Report!.Source);
        TestAssert.Equal(1, result.Report.Sections.Count);

        var build = result.Report.Sections.Single();
        TestAssert.Equal(RuntimeDebugPanelSectionIds.Build, build.SectionId);
        TestAssert.Equal(RuntimeDebugPanelStatus.ReleaseDisabled, build.Status);
        TestAssert.Equal(RuntimeDebugPanelStatus.ReleaseDisabled, build.Rows.Single().Status);
        RequireValue(build.Rows.Single(), "debug_ui", "release-disabled");
        RequireValue(build.Rows.Single(), "remote_debugger", "release-disabled");
        RequireValue(build.Rows.Single(), "redaction", "required");
        TestAssert.True(!adapter.IsOpen, "Release-disabled open should not leave an adapter-owned panel.");
    }

    public static void ReleaseGateRedactsSensitivePanelRowsAndActions()
    {
        const string token = "Bearer sk-test-token";
        const string localPath = "/Users/chengyibo/.codex/local-ai-state.json";
        const string endpoint = "https://api.example.com/login";
        const string cookie = "session_cookie=abc123";
        const string platformSecret = "platform secret signing key";
        const string unsafeLabel = "/Users/chengyibo/.codex/local-ai-state-label";

        var report = new RuntimeDebugPanelReport(
            DateTimeOffset.UnixEpoch,
            [
                new RuntimeDebugPanelSection(
                    RuntimeDebugPanelSectionIds.Network,
                    "Network",
                    RuntimeDebugPanelStatus.Visible,
                    [
                        new RuntimeDebugPanelRow(
                            "network.unsafe",
                            "Network Context",
                            RuntimeDebugPanelStatus.Visible,
                            [
                                RuntimeDebugPanelValue.Plain("network.authorization", "Authorization", token),
                                RuntimeDebugPanelValue.Plain("build.local_path", "Local Path", localPath),
                                RuntimeDebugPanelValue.Plain("network.endpoint", "Endpoint", endpoint),
                                RuntimeDebugPanelValue.Plain("network.cookie", "Cookie", cookie),
                                RuntimeDebugPanelValue.Plain("platform.signing", "Platform Secret", platformSecret),
                                RuntimeDebugPanelValue.Plain("build.local_label", unsafeLabel, "label-only-safe"),
                                RuntimeDebugPanelValue.Plain("network.safe", "Safe", "offline")
                            ],
                            [
                                new RuntimeDebugPanelAction(
                                    "open.unsafe_reference",
                                    "Open endpoint",
                                    "Open " + endpoint,
                                    RuntimeDebugPanelActionKind.OpenDocument)
                            ])
                    ])
            ],
            "unsafe-test");

        var gated = RuntimeDebugPanelReleaseGatePolicy.Apply(
            report,
            new RuntimeDebugPanelReleaseGateOptions(VersionBuildMode.Development));
        var output = string.Join('\n', PublicStrings(gated.Report));

        TestAssert.Equal(RuntimeDebugPanelReleaseGateStatus.Allowed, gated.Status);
        RejectContains(output, token, "Token value should be redacted.");
        RejectContains(output, localPath, "Local path should be redacted.");
        RejectContains(output, endpoint, "Raw endpoint should be redacted.");
        RejectContains(output, cookie, "Cookie value should be redacted.");
        RejectContains(output, platformSecret, "Platform secret should be redacted.");
        RejectContains(output, unsafeLabel, "Unsafe value labels should be redacted.");
        RequireContains(output, "[redacted]", "Sanitized report should include redacted placeholders.");
        TestAssert.True(
            gated.Report.Sections.SelectMany(section => section.Rows).SelectMany(row => row.Values).Count(value => value.IsRedacted) >= 6,
            "Every unsafe row value should be marked redacted.");
        TestAssert.Equal(
            RuntimeDebugPanelActionKind.Unsupported,
            gated.Report.Sections.Single().Rows.Single().Actions.Single().Kind);
    }

    public static void ReadOnlyAuditRejectsMutationLikeActionMetadata()
    {
        var unsafeReport = new RuntimeDebugPanelReport(
            DateTimeOffset.UnixEpoch,
            [
                new RuntimeDebugPanelSection(
                    RuntimeDebugPanelSectionIds.Services,
                    "Services",
                    RuntimeDebugPanelStatus.Visible,
                    [
                        new RuntimeDebugPanelRow(
                            "services.reset",
                            "Service Reset",
                            RuntimeDebugPanelStatus.Visible,
                            [RuntimeDebugPanelValue.Plain("state", "State", "ready")],
                            [
                                new RuntimeDebugPanelAction(
                                    "reset.service",
                                    "Reset Service",
                                    "Reset a runtime service.",
                                    RuntimeDebugPanelActionKind.Unsupported)
                            ])
                    ])
            ]);

        var failedAudit = RuntimeDebugPanelReleaseGatePolicy.AuditReadOnly(unsafeReport);
        TestAssert.Equal(RuntimeDebugPanelReadOnlyAuditStatus.Failed, failedAudit.Status);
        TestAssert.True(failedAudit.Issues.Count == 1, "Mutation-like action metadata should produce an audit issue.");

        var releaseDisabled = RuntimeDebugPanelReleaseGatePolicy.Apply(
            unsafeReport,
            new RuntimeDebugPanelReleaseGateOptions(VersionBuildMode.Release));
        TestAssert.Equal(RuntimeDebugPanelReleaseGateStatus.ReleaseDisabled, releaseDisabled.Status);
        TestAssert.True(releaseDisabled.ReadOnlyAudit.Succeeded, "Release-disabled evidence report should be read-only.");
    }

    public static void EvidenceDocumentsReleaseGateRedactionReadOnlyAndDeferredScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "Current implementation result: `GF_DEBUGGER_STORY_005_RELEASE_GATE_READY`", "Evidence should record the Story 005 result marker.");
        RequireContains(evidence, "| Release/export runtime debug UI | `DISABLED_BY_DEFAULT` |", "Evidence should record release-disabled policy.");
        RequireContains(evidence, "| Sensitive values in panel rows and evidence | `REDACTED` |", "Evidence should record redaction policy.");
        RequireContains(evidence, "| Runtime debug v1 mutation commands | `NONE` |", "Evidence should record read-only policy.");
        RequireContains(evidence, "Automated checks: `RuntimeDebugPanelReleaseGateTests`", "Evidence should cite automated checks.");
        RequireContains(evidence, "Manual Godot/editor verification still required", "Evidence should separate manual verification.");
        RequireContains(evidence, "Profiler baseline: pure C# `RuntimeProfilerService` is implemented; Godot `Performance` monitors remain deferred.", "Evidence should list the Stage 3 profiler baseline.");
        RequireContains(evidence, "Deferred: Godot `Performance` monitors, editor debugger tab, remote bridge, mutation commands.", "Evidence should list deferred scope.");
        RejectContains(evidence, "/Users/", "Evidence should not expose local absolute paths.");
        RejectContains(evidence, "sk-test-token", "Evidence should not expose token examples.");

        RequireContains(story, "**Status**: [x] Created and passing locally", "Story evidence status should be updated.");
        RequireContains(story, "Current implementation result: `GF_DEBUGGER_STORY_005_RELEASE_GATE_READY`", "Story should record implementation result.");
        RequireContains(epic, "| 005 | [Release Gating Redaction And Debug Evidence](story-005-release-gating-redaction-and-debug-evidence.md) | Integration | Complete |", "Epic should mirror Story 005 as complete.");
    }

    private static ProjectDefaultRuntimeDebugPanelAdapter CreateAdapter(
        IProjectDefaultRuntimeDebugPanelHost host,
        ProjectDefaultRuntimeDebugPanelOptions options,
        VersionBuildMode buildMode)
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var source = new ProjectDefaultRuntimeDebugPanelReportSource(diagnostics, registry);
        return new ProjectDefaultRuntimeDebugPanelAdapter(
            source,
            host,
            new TestVersionService(buildMode),
            options);
    }

    private static void RequireValue(RuntimeDebugPanelRow row, string key, string expectedValue)
    {
        var value = row.Values.FirstOrDefault(item => item.Key == key);
        TestAssert.True(value is not null, "Missing debug value: " + key);
        TestAssert.Equal(expectedValue, value!.DisplayValue);
    }

    private static IEnumerable<string> PublicStrings(RuntimeDebugPanelReport report)
    {
        foreach (var section in report.Sections)
        {
            yield return section.Title;
            yield return section.Summary;
            foreach (var action in section.Actions)
            {
                yield return action.ActionId;
                yield return action.Label;
                yield return action.Description;
                yield return action.Target;
            }

            foreach (var row in section.Rows)
            {
                yield return row.Label;
                foreach (var value in row.Values)
                {
                    yield return value.Key;
                    yield return value.Label;
                    yield return value.DisplayValue;
                    yield return value.RedactionReason;
                }

                foreach (var action in row.Actions)
                {
                    yield return action.ActionId;
                    yield return action.Label;
                    yield return action.Description;
                    yield return action.Target;
                }
            }
        }
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        return File.ReadAllText(Path.Combine(root, relativePath));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static void RejectContains(string source, string unexpected, string message)
    {
        TestAssert.True(!source.Contains(unexpected, StringComparison.Ordinal), message + " Unexpected: " + unexpected);
    }

    private sealed class RecordingRuntimeDebugPanelHost : IProjectDefaultRuntimeDebugPanelHost
    {
        public string HostName => "recording.release_gate_runtime_debug_panel";

        public int ActivePanelCount => 0;

        public int OpenCount { get; private set; }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
            Guid panelId,
            string panelTitle,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenCount++;
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Opened());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
            Guid panelId,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
