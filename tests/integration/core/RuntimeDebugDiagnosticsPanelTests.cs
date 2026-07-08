using GameFrameworkAtGodot.Core;

internal static class RuntimeDebugDiagnosticsPanelTests
{
    private const string StoryDocumentPath =
        "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/story-002-diagnostics-and-health-sections.md";

    public static void DiagnosticsPanelCapturesBootHealthRecentBlockingAndActions()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 8, 0, 0, TimeSpan.Zero);
        var diagnostics = CreateInitializedDiagnostics(capturedAtUtc);
        var snapshot = new FrameworkRuntimeProbeSnapshot(
            RootInstantiated: true,
            BootState: "Booted",
            ServiceDescriptorCount: 18,
            RequiredCoreServiceDescriptorCount: 8,
            ProjectDefaultServiceDescriptorCount: 10,
            ProcedureServiceAvailable: true,
            CurrentProcedureId: "default.enter_main",
            ProjectDefaultProcedureCount: 4,
            ConfigServiceAvailable: true,
            ConfigLoaded: true,
            ResourceServiceAvailable: true,
            UiServiceAvailable: true);
        var blocking = CreateRecord(
            "gf.boot.runtime_blocked",
            FrameworkDiagnosticSeverity.Critical,
            blocksBoot: true,
            audience: FrameworkDiagnosticAudience.QA,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Open Story",
                    "Open the diagnostics and health section story.",
                    documentPath: StoryDocumentPath)
            ],
            timestampUtc: capturedAtUtc.AddSeconds(3));

        diagnostics.RegisterReporter(new StaticReporter("core", "GF-BOOT", HealthStatus.Healthy, "Core boot is ready."));
        diagnostics.Emit(CreateRecord("gf.log.info", FrameworkDiagnosticSeverity.Info, timestampUtc: capturedAtUtc.AddSeconds(1)));
        diagnostics.Emit(CreateRecord("gf.resource.warning", FrameworkDiagnosticSeverity.Warning, timestampUtc: capturedAtUtc.AddSeconds(2)));
        diagnostics.Emit(blocking);

        var report = RuntimeDebugDiagnosticsPanelBuilder.Build(
            diagnostics,
            snapshot,
            capturedAtUtc: capturedAtUtc);

        var boot = FindSection(report, RuntimeDebugPanelSectionIds.Boot);
        var health = FindSection(report, RuntimeDebugPanelSectionIds.Health);
        var diagnosticsSection = FindSection(report, RuntimeDebugPanelSectionIds.Diagnostics);
        var bootRow = FindRow(boot, "boot.runtime");
        var healthSummary = FindRow(health, "health.summary");
        var blockingRow = diagnosticsSection.Rows.Single(row => HasValue(row, "diagnostics.recent.3.code", blocking.Code));

        TestAssert.Equal("gf-debug.diagnostics", report.Source);
        TestAssert.Equal(capturedAtUtc, report.CapturedAtUtc);
        TestAssert.Equal(RuntimeDebugPanelStatus.Visible, boot.Status);
        TestAssert.Equal("Booted", FindValue(bootRow, "boot.state").DisplayValue);
        TestAssert.Equal("true", FindValue(bootRow, "boot.root_instantiated").DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelStatus.Failed, health.Status);
        TestAssert.Equal("Failed", FindValue(healthSummary, "health.status").DisplayValue);
        TestAssert.Equal("1", FindValue(healthSummary, "health.blocking_count").DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelStatus.Failed, diagnosticsSection.Status);
        TestAssert.Equal("gf.boot.runtime_blocked", FindValue(blockingRow, "diagnostics.recent.3.code").DisplayValue);
        TestAssert.Equal("Critical", FindValue(blockingRow, "diagnostics.recent.3.severity").DisplayValue);
        TestAssert.Equal("GF-BOOT", FindValue(blockingRow, "diagnostics.recent.3.system").DisplayValue);
        TestAssert.Equal("QA", FindValue(blockingRow, "diagnostics.recent.3.audience").DisplayValue);
        TestAssert.Equal("true", FindValue(blockingRow, "diagnostics.recent.3.blocks_boot").DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelActionKind.OpenDocument, blockingRow.Actions[0].Kind);
        TestAssert.Equal(StoryDocumentPath, blockingRow.Actions[0].Target);
    }

    public static void HealthSectionReportsHealthyDegradedFailedAndUnknownFromDiagnosticsService()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 8, 30, 0, TimeSpan.Zero);
        var healthy = CreateInitializedDiagnostics(capturedAtUtc);
        var degraded = CreateInitializedDiagnostics(capturedAtUtc);
        var failed = CreateInitializedDiagnostics(capturedAtUtc);
        var unknown = new DiagnosticsService(8, () => capturedAtUtc);

        healthy.RegisterReporter(new StaticReporter("healthy", "GF-BOOT", HealthStatus.Healthy, "Healthy."));
        degraded.RegisterReporter(new StaticReporter("degraded", "GF-RESOURCE", HealthStatus.Degraded, "Degraded."));
        failed.RegisterReporter(new StaticReporter("failed", "GF-LOG", HealthStatus.Failed, "Failed."));

        AssertHealthStatus(healthy, HealthStatus.Healthy, RuntimeDebugPanelStatus.Visible, capturedAtUtc);
        AssertHealthStatus(degraded, HealthStatus.Degraded, RuntimeDebugPanelStatus.Degraded, capturedAtUtc);
        AssertHealthStatus(failed, HealthStatus.Failed, RuntimeDebugPanelStatus.Failed, capturedAtUtc);
        AssertHealthStatus(unknown, HealthStatus.Unknown, RuntimeDebugPanelStatus.Unsupported, capturedAtUtc);
    }

    public static void DiagnosticsPanelReReadsServiceStateWithoutDuplicatingDiagnostics()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 9, 0, 0, TimeSpan.Zero);
        var diagnostics = CreateInitializedDiagnostics(capturedAtUtc, capacity: 2);

        diagnostics.Emit(CreateRecord("gf.log.first", FrameworkDiagnosticSeverity.Info, timestampUtc: capturedAtUtc.AddSeconds(1)));
        var firstReport = RuntimeDebugDiagnosticsPanelBuilder.Build(diagnostics, capturedAtUtc: capturedAtUtc);

        diagnostics.Emit(CreateRecord("gf.log.second", FrameworkDiagnosticSeverity.Info, timestampUtc: capturedAtUtc.AddSeconds(2)));
        diagnostics.Emit(CreateRecord("gf.log.third", FrameworkDiagnosticSeverity.Warning, timestampUtc: capturedAtUtc.AddSeconds(3)));
        var secondReport = RuntimeDebugDiagnosticsPanelBuilder.Build(diagnostics, capturedAtUtc: capturedAtUtc.AddSeconds(4));

        TestAssert.True(
            ContainsDiagnosticCode(firstReport, "gf.log.first"),
            "First capture should reflect the diagnostics service state at capture time.");
        TestAssert.True(
            !ContainsDiagnosticCode(secondReport, "gf.log.first"),
            "New captures should not retain stale diagnostics outside the diagnostics service bounded buffer.");
        TestAssert.True(
            ContainsDiagnosticCode(secondReport, "gf.log.second") &&
            ContainsDiagnosticCode(secondReport, "gf.log.third"),
            "New captures should re-read the current diagnostics service records.");
        TestAssert.Equal(
            string.Join(",", diagnostics.Recent().Select(record => record.Code)),
            string.Join(",", DiagnosticCodes(secondReport)));
    }

    public static void DiagnosticsPanelRemainsReadableForPartialStateAndHidesUnsafeActionTargets()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 9, 30, 0, TimeSpan.Zero);
        var diagnostics = CreateInitializedDiagnostics(capturedAtUtc);
        diagnostics.RegisterReporter(new ThrowingReporter());
        diagnostics.Emit(CreateRecord(
            "gf.log.unsafe_action",
            FrameworkDiagnosticSeverity.Warning,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Open unsafe path",
                    "This action should be kept as a disabled hint.",
                    documentPath: "/Users/chengyibo/.codex/token.txt")
            ],
            timestampUtc: capturedAtUtc.AddSeconds(1)));

        var report = RuntimeDebugDiagnosticsPanelBuilder.Build(diagnostics, capturedAtUtc: capturedAtUtc);
        var boot = FindSection(report, RuntimeDebugPanelSectionIds.Boot);
        var health = FindSection(report, RuntimeDebugPanelSectionIds.Health);
        var diagnosticsSection = FindSection(report, RuntimeDebugPanelSectionIds.Diagnostics);
        var unsafeActionRow = diagnosticsSection.Rows.Single(row => HasValue(row, "diagnostics.recent.1.code", "gf.log.unsafe_action"));
        var failedReporter = health.Rows.Single(row => row.RowId == "health.reporter.1");

        TestAssert.Equal(RuntimeDebugPanelStatus.Unsupported, boot.Status);
        TestAssert.Equal(RuntimeDebugPanelStatus.Failed, health.Status);
        TestAssert.Equal("Failed", FindValue(failedReporter, "health.reporter.1.status").DisplayValue);
        TestAssert.Equal("1", FindValue(failedReporter, "health.reporter.1.diagnostic_count").DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelActionKind.Unsupported, unsafeActionRow.Actions[0].Kind);
        TestAssert.True(!unsafeActionRow.Actions[0].Enabled, "Unsafe diagnostic document paths should become disabled action hints.");
        TestAssert.Equal(string.Empty, unsafeActionRow.Actions[0].Target);
        TestAssert.True(
            PublicStrings(report).All(value => !value.Contains("/Users/chengyibo", StringComparison.Ordinal)),
            "Runtime debug diagnostics report should not expose local absolute paths.");
    }

    public static void DiagnosticsPanelRedactsUnsafeDiagnosticHealthAndActionText()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 10, 0, 0, TimeSpan.Zero);
        var diagnostics = CreateInitializedDiagnostics(capturedAtUtc);
        diagnostics.RegisterReporter(new StaticReporter(
            "/Users/chengyibo/.codex/token-reporter",
            "https://api.example.test/system",
            HealthStatus.Degraded,
            "Reporter saw /Users/chengyibo/.codex/token.txt"));
        diagnostics.Emit(new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Warning,
            "gf.log.unsafe_text",
            "GF-LOG",
            "Token leaked from /Users/chengyibo/.codex/token.txt",
            "Endpoint https://api.example.test/login?token=should-not-leak failed.",
            [
                new FrameworkDiagnosticAction(
                    "Open /Users/chengyibo/.codex/token.txt",
                    "Inspect secret token should-not-leak before continuing.",
                    documentPath: StoryDocumentPath)
            ],
            context: null,
            relatedAdrIds: ["ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-017"],
            capturedAtUtc.AddSeconds(1),
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer));

        var report = RuntimeDebugDiagnosticsPanelBuilder.Build(diagnostics, capturedAtUtc: capturedAtUtc);
        var health = FindSection(report, RuntimeDebugPanelSectionIds.Health);
        var diagnosticsSection = FindSection(report, RuntimeDebugPanelSectionIds.Diagnostics);
        var reporter = FindRow(health, "health.reporter.1");
        var unsafeText = diagnosticsSection.Rows.Single(row => HasValue(row, "diagnostics.recent.1.code", "gf.log.unsafe_text"));

        TestAssert.Equal("Health Reporter", reporter.Label);
        TestAssert.True(FindValue(reporter, "health.reporter.1.id").IsRedacted, "Unsafe reporter id should be redacted.");
        TestAssert.True(FindValue(reporter, "health.reporter.1.system").IsRedacted, "Unsafe reporter system should be redacted.");
        TestAssert.True(FindValue(reporter, "health.reporter.1.summary").IsRedacted, "Unsafe reporter summary should be redacted.");
        TestAssert.True(FindValue(unsafeText, "diagnostics.recent.1.title").IsRedacted, "Unsafe diagnostic title should be redacted.");
        TestAssert.True(FindValue(unsafeText, "diagnostics.recent.1.message").IsRedacted, "Unsafe diagnostic message should be redacted.");
        TestAssert.Equal("Diagnostic action", unsafeText.Actions[0].Label);
        TestAssert.Equal(
            "Diagnostic action text was hidden because it contained sensitive debug data.",
            unsafeText.Actions[0].Description);
        TestAssert.True(
            PublicStrings(report).All(IsSafePublicString),
            "Runtime debug diagnostics report should not expose unsafe diagnostic, health, or action text.");
    }

    private static DiagnosticsService CreateInitializedDiagnostics(
        DateTimeOffset capturedAtUtc,
        int capacity = 16)
    {
        var diagnostics = new DiagnosticsService(capacity, () => capturedAtUtc);
        diagnostics.InitializeAsync(new FrameworkContext(new ServiceRegistry(), diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return diagnostics;
    }

    private static FrameworkDiagnosticRecord CreateRecord(
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot = false,
        FrameworkDiagnosticAudience audience = FrameworkDiagnosticAudience.Developer,
        IReadOnlyList<FrameworkDiagnosticAction>? actions = null,
        DateTimeOffset? timestampUtc = null)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            FrameworkDiagnosticRecord.InferSystemId(code),
            code,
            $"{code} message",
            actions ??
            [
                new FrameworkDiagnosticAction(
                    "Inspect",
                    "Inspect the diagnostics section.")
            ],
            context: null,
            relatedAdrIds: ["ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-017"],
            timestampUtc ?? DateTimeOffset.UnixEpoch,
            blocksBoot,
            audience);
    }

    private static void AssertHealthStatus(
        IDiagnosticsService diagnostics,
        HealthStatus expectedHealthStatus,
        RuntimeDebugPanelStatus expectedPanelStatus,
        DateTimeOffset capturedAtUtc)
    {
        var report = RuntimeDebugDiagnosticsPanelBuilder.Build(diagnostics, capturedAtUtc: capturedAtUtc);
        var health = FindSection(report, RuntimeDebugPanelSectionIds.Health);
        var summary = FindRow(health, "health.summary");

        TestAssert.Equal(expectedPanelStatus, health.Status);
        TestAssert.Equal(expectedHealthStatus.ToString(), FindValue(summary, "health.status").DisplayValue);
    }

    private static RuntimeDebugPanelSection FindSection(RuntimeDebugPanelReport report, string sectionId)
    {
        return report.Sections.Single(section => section.SectionId == sectionId);
    }

    private static RuntimeDebugPanelRow FindRow(RuntimeDebugPanelSection section, string rowId)
    {
        return section.Rows.Single(row => row.RowId == rowId);
    }

    private static RuntimeDebugPanelValue FindValue(RuntimeDebugPanelRow row, string key)
    {
        return row.Values.Single(value => value.Key == key);
    }

    private static bool HasValue(RuntimeDebugPanelRow row, string key, string displayValue)
    {
        return row.Values.Any(value => value.Key == key && value.DisplayValue == displayValue);
    }

    private static bool ContainsDiagnosticCode(RuntimeDebugPanelReport report, string code)
    {
        return DiagnosticCodes(report).Contains(code);
    }

    private static IEnumerable<string> DiagnosticCodes(RuntimeDebugPanelReport report)
    {
        return FindSection(report, RuntimeDebugPanelSectionIds.Diagnostics)
            .Rows
            .SelectMany(row => row.Values)
            .Where(value => value.Key.EndsWith(".code", StringComparison.Ordinal))
            .Select(value => value.DisplayValue);
    }

    private static IEnumerable<string> PublicStrings(RuntimeDebugPanelReport report)
    {
        yield return report.Source;
        foreach (var section in report.Sections)
        {
            yield return section.SectionId;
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
                yield return row.RowId;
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

    private static bool IsSafePublicString(string value)
    {
        return !value.Contains("/Users/chengyibo", StringComparison.Ordinal) &&
               !value.Contains(".codex", StringComparison.Ordinal) &&
               !value.Contains("should-not-leak", StringComparison.Ordinal) &&
               !value.Contains("https://api.example.test", StringComparison.Ordinal);
    }

    private sealed class StaticReporter : IDiagnosticReporter
    {
        private readonly HealthStatus _status;
        private readonly string _summary;

        public StaticReporter(string reporterId, string systemId, HealthStatus status, string summary)
        {
            ReporterId = reporterId;
            SystemId = systemId;
            _status = status;
            _summary = summary;
        }

        public string ReporterId { get; }

        public string SystemId { get; }

        public HealthCheckResult CheckHealth(HealthCheckContext context)
        {
            return new HealthCheckResult(ReporterId, SystemId, _status, _summary, diagnostics: null);
        }
    }

    private sealed class ThrowingReporter : IDiagnosticReporter
    {
        public string ReporterId => "throwing";

        public string SystemId => "GF-LOG";

        public HealthCheckResult CheckHealth(HealthCheckContext context)
        {
            throw new InvalidOperationException("Reporter intentionally failed.");
        }
    }
}
