using GameFrameworkAtGodot.Core;

internal static class DiagnosticsRecordTests
{
    public static void StructuredRecordPreservesRequiredFields()
    {
        var timestamp = new DateTimeOffset(2026, 6, 25, 8, 30, 0, TimeSpan.Zero);
        var action = new FrameworkDiagnosticAction(
            "Validate Core",
            "Run the Core validation command.",
            "dotnet build GameFramework-at-Godot.csproj",
            "ccgs-data/project-docs/architecture/adr-0016-diagnostics-and-runtime-debugger-strategy.md");

        var record = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Critical,
            "gf.boot.missing_autoload",
            "GF-BOOT",
            "Missing framework root",
            "GameFrameworkRoot Autoload is missing.",
            [action],
            new Dictionary<string, string>
            {
                ["service"] = "GameFrameworkRoot",
                ["project_path"] = "res://project.godot"
            },
            ["ADR-0001", "ADR-0016"],
            ["TR-systems-index-017"],
            timestamp,
            blocksBoot: true,
            FrameworkDiagnosticAudience.QA);

        TestAssert.Equal(FrameworkDiagnosticSeverity.Critical, record.Severity);
        TestAssert.Equal("gf.boot.missing_autoload", record.Code);
        TestAssert.Equal("GF-BOOT", record.SystemId);
        TestAssert.Equal("Missing framework root", record.Title);
        TestAssert.Equal("GameFrameworkRoot Autoload is missing.", record.Message);
        TestAssert.Equal(1, record.Actions.Count);
        TestAssert.Equal("Validate Core", record.Actions[0].Label);
        TestAssert.Equal("GameFrameworkRoot", record.Context["service"]);
        TestAssert.Equal("ADR-0001", record.RelatedAdrIds[0]);
        TestAssert.Equal("TR-systems-index-017", record.RelatedTraceabilityIds[0]);
        TestAssert.Equal(timestamp, record.TimestampUtc);
        TestAssert.True(record.BlocksBoot, "Critical missing Autoload diagnostic should preserve boot-blocking flag.");
        TestAssert.Equal(FrameworkDiagnosticAudience.QA, record.Audience);
    }

    public static void StructuredRecordCollectionsRemainImmutable()
    {
        var record = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Warning,
            "gf.log.immutable_record",
            "GF-LOG",
            "Immutable record",
            "Diagnostic collections should not be mutable through public surfaces.",
            [
                new FrameworkDiagnosticAction(
                    "Inspect",
                    "Inspect the diagnostic record.",
                    command: null,
                    documentPath: null)
            ],
            new Dictionary<string, string>
            {
                ["service"] = "GF-LOG"
            },
            ["ADR-0016"],
            ["TR-systems-index-017"],
            DateTimeOffset.UnixEpoch,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);

        TestAssert.True(
            record.Context is not Dictionary<string, string>,
            "Diagnostic context must not expose a mutable Dictionary instance.");
        TestAssert.Throws<NotSupportedException>(() =>
            ((IDictionary<string, string>)record.Context)["service"] = "mutated");
        TestAssert.Throws<NotSupportedException>(() =>
            ((IList<FrameworkDiagnosticAction>)record.Actions).Add(
                new FrameworkDiagnosticAction(
                    "Mutate",
                    "Attempt to mutate actions.",
                    command: null,
                    documentPath: null)));
    }

    public static void CompatibilityFacadeMapsInfoWarnAndErrorToStructuredRecords()
    {
        var timestamp = new DateTimeOffset(2026, 6, 25, 9, 0, 0, TimeSpan.Zero);
        var diagnostics = new BufferedFrameworkDiagnostics(8, () => timestamp);

        diagnostics.Info("gf.boot.booted", "booted");
        diagnostics.Warn("gf.services.missing_optional", "optional missing");
        diagnostics.Error("gf.log.record_failed", "record failed");

        var records = diagnostics.Records;
        TestAssert.Equal(3, records.Count);
        AssertRecord(records[0], FrameworkDiagnosticSeverity.Info, "gf.boot.booted", "GF-BOOT", "booted", timestamp);
        AssertRecord(records[1], FrameworkDiagnosticSeverity.Warning, "gf.services.missing_optional", "GF-SERVICES", "optional missing", timestamp);
        AssertRecord(records[2], FrameworkDiagnosticSeverity.Error, "gf.log.record_failed", "GF-LOG", "record failed", timestamp);
        TestAssert.True(!records[2].BlocksBoot, "Compatibility Error calls should not guess boot-blocking status.");
    }

    public static void BootstrapBufferKeepsMostRecentStructuredRecords()
    {
        var diagnostics = new BufferedFrameworkDiagnostics(capacity: 2);

        diagnostics.Emit(CreateRecord("gf.test.first", FrameworkDiagnosticSeverity.Info));
        diagnostics.Emit(CreateRecord("gf.test.second", FrameworkDiagnosticSeverity.Warning));
        diagnostics.Emit(CreateRecord("gf.test.third", FrameworkDiagnosticSeverity.Error));

        var records = diagnostics.Records;
        TestAssert.Equal(2, records.Count);
        TestAssert.True(!records.Any(record => record.Code == "gf.test.first"), "Bootstrap buffer should drop oldest records at capacity.");
        TestAssert.Equal("gf.test.second", records[0].Code);
        TestAssert.Equal("gf.test.third", records[1].Code);
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new BufferedFrameworkDiagnostics(capacity: 0));
        TestAssert.Throws<ArgumentNullException>(() => diagnostics.Emit(null!));
    }

    public static void DiagnosticCodeAndSystemIdUseStableFormats()
    {
        TestAssert.Equal("GF-BOOT", FrameworkDiagnosticRecord.InferSystemId("gf.boot.booted"));
        TestAssert.Equal("GF-SERVICES", FrameworkDiagnosticRecord.InferSystemId("gf.services.missing_required"));
        TestAssert.Equal("GF-LOG", FrameworkDiagnosticRecord.InferSystemId("gf.log.record_failed"));
        TestAssert.Equal("GF-RESOURCE", FrameworkDiagnosticRecord.InferSystemId("gf.resource.load_failed"));

        TestAssert.Throws<ArgumentException>(() => CreateRecord("GF.BOOT.INVALID", FrameworkDiagnosticSeverity.Error));
        TestAssert.Throws<ArgumentException>(() => CreateRecord("gf.boot.invalid-code", FrameworkDiagnosticSeverity.Error));
        TestAssert.Throws<ArgumentException>(() => CreateRecord("gf", FrameworkDiagnosticSeverity.Error));
    }

    public static void DiagnosticContextSanitizesUnsafeValues()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var absoluteUserPath = string.IsNullOrWhiteSpace(home)
            ? "/tmp/project/config.json"
            : Path.Combine(home, "project", "config.json");

        var record = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Warning,
            "gf.log.context_sanitized",
            "GF-LOG",
            "Context sanitized",
            "Unsafe context values were sanitized.",
            actions: null,
            new Dictionary<string, string>
            {
                ["access_token"] = "secret-token",
                ["node_ref"] = "Godot.Node(/root/GameFrameworkRoot)",
                ["resource_ref"] = "Godot.Resource(resource://local/unsafe)",
                ["actual_value"] = "Godot.Node(/root/Other)",
                ["resource_key"] = "resource.sprite.marble.default",
                ["scene_key"] = "scene.main_menu",
                ["ai_state"] = ".ccgs-core/history/prompt.json",
                ["user_path"] = absoluteUserPath,
                [" service "] = " GF-LOG "
            },
            relatedAdrIds: null,
            relatedTraceabilityIds: null,
            DateTimeOffset.UnixEpoch,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);

        TestAssert.Equal("[redacted]", record.Context["access_token"]);
        TestAssert.Equal("[redacted]", record.Context["node_ref"]);
        TestAssert.Equal("[redacted]", record.Context["resource_ref"]);
        TestAssert.Equal("[redacted]", record.Context["actual_value"]);
        TestAssert.Equal("resource.sprite.marble.default", record.Context["resource_key"]);
        TestAssert.Equal("scene.main_menu", record.Context["scene_key"]);
        TestAssert.Equal("[redacted]", record.Context["ai_state"]);
        TestAssert.Equal("GF-LOG", record.Context["service"]);

        var unsafeRecord = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Error,
            "gf.log.unsafe_public_text",
            "GF-LOG",
            "Failure at /opt/app/save.json",
            "Save payload from C:\\work\\save.json must not escape.",
            [
                new FrameworkDiagnosticAction(
                    "Inspect \\\\server\\share\\save.json",
                    "Read local AI content from .codex history.",
                    "type C:\\work\\save.json",
                    "\\\\server\\share\\notes.md")
            ],
            new Dictionary<string, string>
            {
                ["save_payload"] = "player-secret-save-content",
                ["local_ai_content"] = "private prompt history",
                ["absolute_path"] = "/Users/example/private/save.json"
            },
            relatedAdrIds: ["ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-017"],
            DateTimeOffset.UnixEpoch,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
        TestAssert.Equal("[redacted]", unsafeRecord.Title);
        TestAssert.Equal("[redacted]", unsafeRecord.Message);
        TestAssert.Equal("[redacted]", unsafeRecord.Actions[0].Label);
        TestAssert.Equal("[redacted]", unsafeRecord.Actions[0].Description);
        TestAssert.Equal("[redacted]", unsafeRecord.Actions[0].Command);
        TestAssert.Equal("[redacted]", unsafeRecord.Actions[0].DocumentPath);
        TestAssert.True(
            unsafeRecord.Context.Values.All(value => value == "[redacted]"),
            "Sensitive diagnostic context must be redacted at the GF-LOG record boundary.");

        if (!string.IsNullOrWhiteSpace(home))
        {
            TestAssert.True(
                record.Context["user_path"].StartsWith("~/", StringComparison.Ordinal),
                "User-local absolute paths should be shortened to avoid leaking the home directory.");
            TestAssert.True(
                !record.Context["user_path"].Contains(home, StringComparison.Ordinal),
                "Sanitized user path should not contain the absolute home directory.");
        }
    }

    private static FrameworkDiagnosticRecord CreateRecord(
        string code,
        FrameworkDiagnosticSeverity severity)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            FrameworkDiagnosticRecord.InferSystemId(code),
            code,
            code,
            actions: null,
            context: null,
            relatedAdrIds: null,
            relatedTraceabilityIds: null,
            DateTimeOffset.UnixEpoch,
            blocksBoot: severity == FrameworkDiagnosticSeverity.Critical,
            FrameworkDiagnosticAudience.Developer);
    }

    private static void AssertRecord(
        FrameworkDiagnosticRecord record,
        FrameworkDiagnosticSeverity severity,
        string code,
        string systemId,
        string message,
        DateTimeOffset timestamp)
    {
        TestAssert.Equal(severity, record.Severity);
        TestAssert.Equal(code, record.Code);
        TestAssert.Equal(systemId, record.SystemId);
        TestAssert.Equal(code, record.Title);
        TestAssert.Equal(message, record.Message);
        TestAssert.Equal(timestamp, record.TimestampUtc);
        TestAssert.Equal(0, record.Actions.Count);
        TestAssert.Equal(0, record.Context.Count);
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, record.Audience);
    }
}
