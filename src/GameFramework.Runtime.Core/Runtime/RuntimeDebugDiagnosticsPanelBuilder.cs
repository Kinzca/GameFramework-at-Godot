namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Builds the GF-DEBUG diagnostics and health sections from the existing diagnostics service.
/// </summary>
public static class RuntimeDebugDiagnosticsPanelBuilder
{
    /// <summary>Default number of recent diagnostic records included in the debug panel snapshot.</summary>
    public const int DefaultRecentDiagnosticLimit = 20;

    /// <summary>
    /// Captures boot, health, and diagnostics sections as a read-only debug panel report.
    /// </summary>
    public static RuntimeDebugPanelReport Build(
        IDiagnosticsService diagnosticsService,
        FrameworkRuntimeProbeSnapshot? runtimeSnapshot = null,
        int recentDiagnosticLimit = DefaultRecentDiagnosticLimit,
        DateTimeOffset? capturedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(diagnosticsService);
        if (recentDiagnosticLimit <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(recentDiagnosticLimit),
                "Runtime debug diagnostics recent limit must be positive.");
        }

        var captured = (capturedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var healthReport = diagnosticsService.GetHealthReport(new HealthReportOptions(captured));
        var recentDiagnostics = diagnosticsService.Recent(new FrameworkDiagnosticQuery(limit: recentDiagnosticLimit));

        return new RuntimeDebugPanelReport(
            captured,
            [
                BuildBootSection(runtimeSnapshot, captured),
                BuildHealthSection(healthReport, captured),
                BuildDiagnosticsSection(recentDiagnostics, healthReport.BlockingDiagnostics, captured),
                BuildConsoleSection(recentDiagnostics, captured)
            ],
            "gf-debug.diagnostics");
    }

    private static RuntimeDebugPanelSection BuildBootSection(
        FrameworkRuntimeProbeSnapshot? snapshot,
        DateTimeOffset capturedAtUtc)
    {
        if (snapshot is null)
        {
            return new RuntimeDebugPanelSection(
                RuntimeDebugPanelSectionIds.Boot,
                "Boot",
                RuntimeDebugPanelStatus.Unsupported,
                [
                    new RuntimeDebugPanelRow(
                        "boot.snapshot",
                        "Runtime Probe",
                        RuntimeDebugPanelStatus.Unsupported,
                        [
                        RuntimeDebugPanelValue.Plain(
                            "boot.state",
                            "State",
                            HealthStatus.Unknown.ToString(),
                            RuntimeDebugPanelValueKind.Status),
                            RuntimeDebugPanelValue.Plain(
                                "boot.snapshot_available",
                                "Snapshot Available",
                                "false",
                                RuntimeDebugPanelValueKind.Boolean)
                        ],
                        updatedAtUtc: capturedAtUtc)
                ],
                summary: "Runtime probe snapshot is unavailable; diagnostics and health remain readable.",
                updatedAtUtc: capturedAtUtc);
        }

        var sectionStatus = MapBootStatus(snapshot);
        return new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Boot,
            "Boot",
            sectionStatus,
            [
                new RuntimeDebugPanelRow(
                    "boot.runtime",
                    "Runtime Boot",
                    sectionStatus,
                    [
                        RuntimeDebugPanelValue.Plain(
                            "boot.root_instantiated",
                            "Root Instantiated",
                            FormatBoolean(snapshot.RootInstantiated),
                            RuntimeDebugPanelValueKind.Boolean),
                        SafeTextValue(
                            "boot.state",
                            "State",
                            snapshot.BootState,
                            RuntimeDebugPanelValueKind.Status),
                        RuntimeDebugPanelValue.Plain(
                            "boot.service_descriptor_count",
                            "Services",
                            snapshot.ServiceDescriptorCount.ToString(),
                            RuntimeDebugPanelValueKind.Count),
                        RuntimeDebugPanelValue.Plain(
                            "boot.required_core_service_descriptor_count",
                            "Required Core Services",
                            snapshot.RequiredCoreServiceDescriptorCount.ToString(),
                            RuntimeDebugPanelValueKind.Count),
                        RuntimeDebugPanelValue.Plain(
                            "boot.project_default_service_descriptor_count",
                            "Project Default Services",
                            snapshot.ProjectDefaultServiceDescriptorCount.ToString(),
                            RuntimeDebugPanelValueKind.Count)
                    ],
                    updatedAtUtc: capturedAtUtc),
                new RuntimeDebugPanelRow(
                    "boot.default_flow",
                    "Default Flow",
                    MapAvailabilityStatus(snapshot.ProcedureServiceAvailable && snapshot.ConfigServiceAvailable && snapshot.ResourceServiceAvailable && snapshot.UiServiceAvailable),
                    [
                        RuntimeDebugPanelValue.Plain(
                            "boot.procedure_service_available",
                            "Procedure",
                            FormatBoolean(snapshot.ProcedureServiceAvailable),
                            RuntimeDebugPanelValueKind.Boolean),
                        SafeTextValue(
                            "boot.current_procedure_id",
                            "Current Procedure",
                            NormalizeDisplayText(snapshot.CurrentProcedureId, "none"),
                            RuntimeDebugPanelValueKind.Text),
                        RuntimeDebugPanelValue.Plain(
                            "boot.project_default_procedure_count",
                            "Default Procedures",
                            snapshot.ProjectDefaultProcedureCount.ToString(),
                            RuntimeDebugPanelValueKind.Count),
                        RuntimeDebugPanelValue.Plain(
                            "boot.config_loaded",
                            "Config Loaded",
                            FormatBoolean(snapshot.ConfigLoaded),
                            RuntimeDebugPanelValueKind.Boolean),
                        RuntimeDebugPanelValue.Plain(
                            "boot.resource_service_available",
                            "Resource",
                            FormatBoolean(snapshot.ResourceServiceAvailable),
                            RuntimeDebugPanelValueKind.Boolean),
                        RuntimeDebugPanelValue.Plain(
                            "boot.ui_service_available",
                            "UI",
                            FormatBoolean(snapshot.UiServiceAvailable),
                            RuntimeDebugPanelValueKind.Boolean)
                    ],
                    updatedAtUtc: capturedAtUtc)
            ],
            summary: SafeSummaryText(
                $"Boot state: {NormalizeDisplayText(snapshot.BootState, HealthStatus.Unknown.ToString())}.",
                "Boot state was hidden because it contained sensitive debug data."),
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelSection BuildHealthSection(
        FrameworkHealthReport healthReport,
        DateTimeOffset capturedAtUtc)
    {
        var rows = new List<RuntimeDebugPanelRow>
        {
            new(
                "health.summary",
                "Framework Health",
                MapHealthStatus(healthReport.Status),
                [
                    RuntimeDebugPanelValue.Plain(
                        "health.status",
                        "Status",
                        healthReport.Status.ToString(),
                        RuntimeDebugPanelValueKind.Status),
                    RuntimeDebugPanelValue.Plain(
                        "health.reporter_count",
                        "Reporters",
                        healthReport.Results.Count.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "health.blocking_count",
                        "Blocking Diagnostics",
                        healthReport.BlockingDiagnostics.Count.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "health.captured_at_utc",
                        "Captured",
                        healthReport.CapturedAtUtc.ToString("O"),
                        RuntimeDebugPanelValueKind.Timestamp)
                ],
                updatedAtUtc: healthReport.CapturedAtUtc)
        };

        if (healthReport.Results.Count == 0)
        {
            rows.Add(new RuntimeDebugPanelRow(
                "health.reporters.none",
                "Health Reporters",
                RuntimeDebugPanelStatus.Unsupported,
                [
                    RuntimeDebugPanelValue.Plain(
                        "health.reporters.status",
                        "Status",
                        HealthStatus.Unknown.ToString(),
                        RuntimeDebugPanelValueKind.Status),
                    RuntimeDebugPanelValue.Plain(
                        "health.reporters.summary",
                        "Summary",
                        "No diagnostic reporters are registered.",
                        RuntimeDebugPanelValueKind.Text)
                ],
                updatedAtUtc: capturedAtUtc));
        }
        else
        {
            for (var index = 0; index < healthReport.Results.Count; index++)
            {
                rows.Add(BuildHealthReporterRow(healthReport.Results[index], index, healthReport.CapturedAtUtc));
            }
        }

        return new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Health,
            "Health",
            MapHealthStatus(healthReport.Status),
            rows,
            [
                new RuntimeDebugPanelAction(
                    "health.inspect_diagnostics",
                    "Inspect diagnostics",
                    "Open the read-only diagnostics section for recent and blocking records.",
                    RuntimeDebugPanelActionKind.Inspect,
                    RuntimeDebugPanelSectionIds.Diagnostics)
            ],
            $"Framework health is {healthReport.Status}.",
            healthReport.CapturedAtUtc);
    }

    private static RuntimeDebugPanelRow BuildHealthReporterRow(
        HealthCheckResult result,
        int index,
        DateTimeOffset capturedAtUtc)
    {
        return new RuntimeDebugPanelRow(
            $"health.reporter.{index + 1}",
            SafeDisplayText(result.ReporterId, "Health Reporter"),
            MapHealthStatus(result.Status),
            [
                SafeTextValue(
                    $"health.reporter.{index + 1}.id",
                    "Reporter",
                    result.ReporterId,
                    RuntimeDebugPanelValueKind.Text),
                SafeTextValue(
                    $"health.reporter.{index + 1}.system",
                    "System",
                    result.SystemId,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"health.reporter.{index + 1}.status",
                    "Status",
                    result.Status.ToString(),
                    RuntimeDebugPanelValueKind.Status),
                SafeTextValue(
                    $"health.reporter.{index + 1}.summary",
                    "Summary",
                    result.Summary,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"health.reporter.{index + 1}.diagnostic_count",
                    "Diagnostics",
                    result.Diagnostics.Count.ToString(),
                    RuntimeDebugPanelValueKind.Count)
            ],
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelSection BuildDiagnosticsSection(
        IReadOnlyList<FrameworkDiagnosticRecord> recentDiagnostics,
        IReadOnlyList<FrameworkDiagnosticRecord> blockingDiagnostics,
        DateTimeOffset capturedAtUtc)
    {
        var rows = new List<RuntimeDebugPanelRow>
        {
            new(
                "diagnostics.summary",
                "Diagnostics Summary",
                MapDiagnosticsStatus(recentDiagnostics, blockingDiagnostics),
                [
                    RuntimeDebugPanelValue.Plain(
                        "diagnostics.recent_count",
                        "Recent",
                        recentDiagnostics.Count.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "diagnostics.blocking_count",
                        "Blocking",
                        blockingDiagnostics.Count.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "diagnostics.blocking_codes",
                        "Blocking Codes",
                        JoinDiagnosticCodes(blockingDiagnostics),
                        RuntimeDebugPanelValueKind.Text)
                ],
                updatedAtUtc: capturedAtUtc)
        };

        if (recentDiagnostics.Count == 0)
        {
            rows.Add(new RuntimeDebugPanelRow(
                "diagnostics.recent.none",
                "Recent Diagnostics",
                RuntimeDebugPanelStatus.Visible,
                [
                    RuntimeDebugPanelValue.Plain(
                        "diagnostics.recent.status",
                        "Status",
                        "None",
                        RuntimeDebugPanelValueKind.Status)
                ],
                updatedAtUtc: capturedAtUtc));
        }
        else
        {
            for (var index = 0; index < recentDiagnostics.Count; index++)
            {
                rows.Add(BuildDiagnosticRow(recentDiagnostics[index], "diagnostics.recent", index, capturedAtUtc));
            }
        }

        var recentKeys = recentDiagnostics
            .Select(CreateDiagnosticIdentity)
            .ToHashSet(StringComparer.Ordinal);
        var missingBlockingDiagnostics = blockingDiagnostics
            .Where(record => !recentKeys.Contains(CreateDiagnosticIdentity(record)))
            .ToArray();

        for (var index = 0; index < missingBlockingDiagnostics.Length; index++)
        {
            rows.Add(BuildDiagnosticRow(missingBlockingDiagnostics[index], "diagnostics.blocking", index, capturedAtUtc));
        }

        return new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Diagnostics,
            "Diagnostics",
            MapDiagnosticsStatus(recentDiagnostics, blockingDiagnostics),
            rows,
            [
                new RuntimeDebugPanelAction(
                    "diagnostics.refresh",
                    "Refresh",
                    "Request a fresh read-only diagnostics snapshot from the future panel adapter.",
                    RuntimeDebugPanelActionKind.Refresh,
                    RuntimeDebugPanelSectionIds.Diagnostics)
            ],
            $"{recentDiagnostics.Count} recent diagnostics, {blockingDiagnostics.Count} blocking diagnostics.",
            capturedAtUtc);
    }

    private static RuntimeDebugPanelSection BuildConsoleSection(
        IReadOnlyList<FrameworkDiagnosticRecord> recentDiagnostics,
        DateTimeOffset capturedAtUtc)
    {
        var warningCount = recentDiagnostics.Count(record => record.Severity == FrameworkDiagnosticSeverity.Warning);
        var errorCount = recentDiagnostics.Count(record => record.Severity is FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical);
        var lastRecord = recentDiagnostics.LastOrDefault();
        var rows = new List<RuntimeDebugPanelRow>
        {
            new(
                "console.summary",
                "Console Summary",
                MapConsoleStatus(recentDiagnostics),
                [
                    RuntimeDebugPanelValue.Plain(
                        "console.entry_count",
                        "Entries",
                        recentDiagnostics.Count.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "console.warning_count",
                        "Warnings",
                        warningCount.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    RuntimeDebugPanelValue.Plain(
                        "console.error_count",
                        "Errors",
                        errorCount.ToString(),
                        RuntimeDebugPanelValueKind.Count),
                    SafeTextValue(
                        "console.last_code",
                        "Last Code",
                        lastRecord?.Code ?? "none",
                        RuntimeDebugPanelValueKind.Text),
                    RuntimeDebugPanelValue.Plain(
                        "console.captured_at_utc",
                        "Captured",
                        capturedAtUtc.ToString("O"),
                        RuntimeDebugPanelValueKind.Timestamp)
                ],
                updatedAtUtc: capturedAtUtc)
        };

        if (recentDiagnostics.Count == 0)
        {
            rows.Add(new RuntimeDebugPanelRow(
                "console.empty",
                "Console",
                RuntimeDebugPanelStatus.Visible,
                [
                    RuntimeDebugPanelValue.Plain(
                        "console.empty.status",
                        "Status",
                        "No recent diagnostics.",
                        RuntimeDebugPanelValueKind.Status)
                ],
                updatedAtUtc: capturedAtUtc));
        }
        else
        {
            for (var index = 0; index < recentDiagnostics.Count; index++)
            {
                rows.Add(BuildConsoleRow(recentDiagnostics[index], index, capturedAtUtc));
            }
        }

        return new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Console,
            "Console",
            MapConsoleStatus(recentDiagnostics),
            rows,
            [
                new RuntimeDebugPanelAction(
                    "console.inspect_diagnostics",
                    "Inspect diagnostics",
                    "Open the read-only diagnostics section for the structured version of these console records.",
                    RuntimeDebugPanelActionKind.Inspect,
                    RuntimeDebugPanelSectionIds.Diagnostics)
            ],
            $"{recentDiagnostics.Count} recent diagnostic record(s) mirrored as console output.",
            capturedAtUtc);
    }

    private static RuntimeDebugPanelRow BuildConsoleRow(
        FrameworkDiagnosticRecord record,
        int index,
        DateTimeOffset fallbackTimestampUtc)
    {
        var rowId = $"console.entry.{index + 1}";
        return new RuntimeDebugPanelRow(
            rowId,
            SafeDisplayText(record.Code, "Console Entry"),
            MapDiagnosticSeverity(record.Severity, record.BlocksBoot),
            [
                SafeTextValue(
                    $"{rowId}.code",
                    "Code",
                    record.Code,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.severity",
                    "Severity",
                    record.Severity.ToString(),
                    RuntimeDebugPanelValueKind.Status),
                SafeTextValue(
                    $"{rowId}.system",
                    "System",
                    record.SystemId,
                    RuntimeDebugPanelValueKind.Text),
                SafeTextValue(
                    $"{rowId}.message",
                    "Message",
                    record.Message,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.blocks_boot",
                    "Blocks Boot",
                    FormatBoolean(record.BlocksBoot),
                    RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.timestamp_utc",
                    "Timestamp",
                    (record.TimestampUtc == default ? fallbackTimestampUtc : record.TimestampUtc).ToString("O"),
                    RuntimeDebugPanelValueKind.Timestamp)
            ],
            updatedAtUtc: record.TimestampUtc == default ? fallbackTimestampUtc : record.TimestampUtc);
    }

    private static RuntimeDebugPanelRow BuildDiagnosticRow(
        FrameworkDiagnosticRecord record,
        string prefix,
        int index,
        DateTimeOffset fallbackTimestampUtc)
    {
        var rowId = $"{prefix}.{index + 1}";
        return new RuntimeDebugPanelRow(
            rowId,
            record.Code,
            MapDiagnosticSeverity(record.Severity, record.BlocksBoot),
            [
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.code",
                    "Code",
                    record.Code,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.severity",
                    "Severity",
                    record.Severity.ToString(),
                    RuntimeDebugPanelValueKind.Status),
                SafeTextValue(
                    $"{rowId}.system",
                    "System",
                    record.SystemId,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.audience",
                    "Audience",
                    record.Audience.ToString(),
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.blocks_boot",
                    "Blocks Boot",
                    FormatBoolean(record.BlocksBoot),
                    RuntimeDebugPanelValueKind.Boolean),
                SafeTextValue(
                    $"{rowId}.title",
                    "Title",
                    record.Title,
                    RuntimeDebugPanelValueKind.Text),
                SafeTextValue(
                    $"{rowId}.message",
                    "Message",
                    record.Message,
                    RuntimeDebugPanelValueKind.Text),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.timestamp_utc",
                    "Timestamp",
                    record.TimestampUtc.ToString("O"),
                    RuntimeDebugPanelValueKind.Timestamp),
                RuntimeDebugPanelValue.Plain(
                    $"{rowId}.action_count",
                    "Actions",
                    record.Actions.Count.ToString(),
                    RuntimeDebugPanelValueKind.Count)
            ],
            BuildDiagnosticActions(record, rowId),
            record.TimestampUtc == default ? fallbackTimestampUtc : record.TimestampUtc);
    }

    private static IReadOnlyList<RuntimeDebugPanelAction> BuildDiagnosticActions(
        FrameworkDiagnosticRecord record,
        string rowId)
    {
        if (record.Actions.Count == 0)
        {
            return Array.Empty<RuntimeDebugPanelAction>();
        }

        var actions = new List<RuntimeDebugPanelAction>(record.Actions.Count);
        for (var index = 0; index < record.Actions.Count; index++)
        {
            actions.Add(BuildDiagnosticAction(record.Actions[index], $"{rowId}.action.{index + 1}"));
        }

        return actions;
    }

    private static RuntimeDebugPanelAction BuildDiagnosticAction(
        FrameworkDiagnosticAction action,
        string actionId)
    {
        var target = string.IsNullOrWhiteSpace(action.DocumentPath)
            ? RuntimeDebugPanelSectionIds.Diagnostics
            : action.DocumentPath;
        var kind = string.IsNullOrWhiteSpace(action.DocumentPath)
            ? RuntimeDebugPanelActionKind.Inspect
            : RuntimeDebugPanelActionKind.OpenDocument;
        var label = SafeActionText(action.Label, "Diagnostic action");
        var description = SafeActionText(
            action.Description,
            "Diagnostic action text was hidden because it contained sensitive debug data.");

        try
        {
            return new RuntimeDebugPanelAction(
                actionId,
                label,
                description,
                kind,
                target);
        }
        catch (ArgumentException)
        {
            return new RuntimeDebugPanelAction(
                actionId,
                label,
                "Diagnostic action target was hidden because it is not a safe project-relative path.",
                RuntimeDebugPanelActionKind.Unsupported,
                enabled: false);
        }
    }

    private static RuntimeDebugPanelStatus MapBootStatus(FrameworkRuntimeProbeSnapshot snapshot)
    {
        if (!snapshot.RootInstantiated ||
            snapshot.BootState.Contains("failed", StringComparison.OrdinalIgnoreCase))
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        if (!snapshot.ProcedureServiceAvailable ||
            !snapshot.ConfigServiceAvailable ||
            !snapshot.ResourceServiceAvailable ||
            !snapshot.UiServiceAvailable ||
            snapshot.BootState.Contains("booting", StringComparison.OrdinalIgnoreCase) ||
            snapshot.BootState.Contains("not", StringComparison.OrdinalIgnoreCase))
        {
            return RuntimeDebugPanelStatus.Degraded;
        }

        return RuntimeDebugPanelStatus.Visible;
    }

    private static RuntimeDebugPanelStatus MapAvailabilityStatus(bool available)
    {
        return available ? RuntimeDebugPanelStatus.Visible : RuntimeDebugPanelStatus.Degraded;
    }

    private static RuntimeDebugPanelStatus MapHealthStatus(HealthStatus status)
    {
        return status switch
        {
            HealthStatus.Healthy => RuntimeDebugPanelStatus.Visible,
            HealthStatus.Degraded => RuntimeDebugPanelStatus.Degraded,
            HealthStatus.Failed => RuntimeDebugPanelStatus.Failed,
            HealthStatus.Unknown => RuntimeDebugPanelStatus.Unsupported,
            _ => RuntimeDebugPanelStatus.Failed
        };
    }

    private static RuntimeDebugPanelStatus MapDiagnosticsStatus(
        IReadOnlyList<FrameworkDiagnosticRecord> recentDiagnostics,
        IReadOnlyList<FrameworkDiagnosticRecord> blockingDiagnostics)
    {
        if (blockingDiagnostics.Count > 0 ||
            recentDiagnostics.Any(record => record.Severity is FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical))
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        if (recentDiagnostics.Any(record => record.Severity == FrameworkDiagnosticSeverity.Warning))
        {
            return RuntimeDebugPanelStatus.Degraded;
        }

        return RuntimeDebugPanelStatus.Visible;
    }

    private static RuntimeDebugPanelStatus MapDiagnosticSeverity(
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        if (blocksBoot || severity is FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical)
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        return severity == FrameworkDiagnosticSeverity.Warning
            ? RuntimeDebugPanelStatus.Degraded
            : RuntimeDebugPanelStatus.Visible;
    }

    private static RuntimeDebugPanelStatus MapConsoleStatus(
        IReadOnlyList<FrameworkDiagnosticRecord> recentDiagnostics)
    {
        if (recentDiagnostics.Any(record => record.BlocksBoot ||
                                            record.Severity is FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical))
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        if (recentDiagnostics.Any(record => record.Severity == FrameworkDiagnosticSeverity.Warning))
        {
            return RuntimeDebugPanelStatus.Degraded;
        }

        return RuntimeDebugPanelStatus.Visible;
    }

    private static string JoinDiagnosticCodes(IReadOnlyList<FrameworkDiagnosticRecord> records)
    {
        return records.Count == 0 ? "none" : string.Join(", ", records.Select(record => record.Code));
    }

    private static string CreateDiagnosticIdentity(FrameworkDiagnosticRecord record)
    {
        return $"{record.Code}|{record.TimestampUtc:O}|{record.BlocksBoot}";
    }

    private static string FormatBoolean(bool value)
    {
        return value ? "true" : "false";
    }

    private static string NormalizeDisplayText(string? value, string fallback)
    {
        return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    }

    private static RuntimeDebugPanelValue SafeTextValue(
        string key,
        string label,
        string? displayValue,
        RuntimeDebugPanelValueKind kind)
    {
        return ContainsSensitiveText(displayValue)
            ? RuntimeDebugPanelValue.Redacted(key, label, DetermineRedactionReason(displayValue))
            : RuntimeDebugPanelValue.Plain(key, label, displayValue, kind);
    }

    private static string SafeActionText(string value, string fallback)
    {
        return SafeDisplayText(value, fallback);
    }

    private static string SafeSummaryText(string value, string fallback)
    {
        return SafeDisplayText(value, fallback);
    }

    private static string SafeDisplayText(string? value, string fallback)
    {
        return ContainsSensitiveText(value) ? fallback : NormalizeDisplayText(value, fallback);
    }

    private static string DetermineRedactionReason(string? value)
    {
        var normalized = NormalizeDisplayText(value, string.Empty).ToLowerInvariant();
        if (normalized.Contains("authorization", StringComparison.Ordinal))
        {
            return "authorization";
        }

        if (normalized.Contains("cookie", StringComparison.Ordinal))
        {
            return "cookie";
        }

        if (normalized.Contains("password", StringComparison.Ordinal))
        {
            return "password";
        }

        if (normalized.Contains("credential", StringComparison.Ordinal))
        {
            return "credential";
        }

        if (normalized.Contains("secret", StringComparison.Ordinal))
        {
            return "secret";
        }

        if (normalized.Contains("token", StringComparison.Ordinal) ||
            normalized.Contains("api_key", StringComparison.Ordinal) ||
            normalized.Contains("apikey", StringComparison.Ordinal))
        {
            return "token";
        }

        if (ContainsLocalPath(normalized))
        {
            return "local_path";
        }

        if (ContainsGeneratedState(normalized))
        {
            return "generated_state";
        }

        if (ContainsRawEndpoint(normalized))
        {
            return "raw_endpoint";
        }

        return "sensitive";
    }

    private static bool ContainsSensitiveText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized == "[redacted]" ||
               ContainsSensitiveKeyword(normalized) ||
               ContainsLocalPath(normalized) ||
               ContainsGeneratedState(normalized) ||
               ContainsRawEndpoint(normalized);
    }

    private static bool ContainsSensitiveKeyword(string normalized)
    {
        return normalized.Contains("authorization", StringComparison.Ordinal) ||
               normalized.Contains("cookie", StringComparison.Ordinal) ||
               normalized.Contains("password", StringComparison.Ordinal) ||
               normalized.Contains("credential", StringComparison.Ordinal) ||
               normalized.Contains("secret", StringComparison.Ordinal) ||
               normalized.Contains("token", StringComparison.Ordinal) ||
               normalized.Contains("api_key", StringComparison.Ordinal) ||
               normalized.Contains("apikey", StringComparison.Ordinal) ||
               normalized.Contains("bearer ", StringComparison.Ordinal);
    }

    private static bool ContainsLocalPath(string normalized)
    {
        return normalized.Contains("/users/", StringComparison.Ordinal) ||
               normalized.Contains("/home/", StringComparison.Ordinal) ||
               normalized.Contains("/private/", StringComparison.Ordinal) ||
               normalized.Contains("/var/", StringComparison.Ordinal) ||
               normalized.Contains("/tmp/", StringComparison.Ordinal) ||
               normalized.Contains("/etc/", StringComparison.Ordinal) ||
               normalized.Contains("/opt/", StringComparison.Ordinal) ||
               normalized.Contains("c:\\", StringComparison.Ordinal) ||
               normalized.Contains("\\users\\", StringComparison.Ordinal);
    }

    private static bool ContainsGeneratedState(string normalized)
    {
        return normalized.Contains(".ccgs-core", StringComparison.Ordinal) ||
               normalized.Contains(".ccgs-upstream", StringComparison.Ordinal) ||
               normalized.Contains(".agents", StringComparison.Ordinal) ||
               normalized.Contains(".claude", StringComparison.Ordinal) ||
               normalized.Contains(".codex", StringComparison.Ordinal);
    }

    private static bool ContainsRawEndpoint(string normalized)
    {
        return normalized.Contains("http://", StringComparison.Ordinal) ||
               normalized.Contains("https://", StringComparison.Ordinal);
    }
}
