namespace GameFrameworkAtGodot.Core;

internal static class FrameworkDiagnosticsEmitter
{
    public static void Emit(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        bool blocksBoot,
        IReadOnlyDictionary<string, string>? context = null,
        IReadOnlyList<FrameworkDiagnosticAction>? actions = null,
        IReadOnlyList<string>? relatedAdrIds = null,
        IReadOnlyList<string>? relatedTraceabilityIds = null,
        FrameworkDiagnosticAudience audience = FrameworkDiagnosticAudience.Developer)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        var record = new FrameworkDiagnosticRecord(
            severity,
            code,
            FrameworkDiagnosticRecord.InferSystemId(code),
            title,
            message,
            actions ?? DefaultActions(code),
            context,
            relatedAdrIds ?? DefaultAdrIds(code),
            relatedTraceabilityIds ?? DefaultTraceabilityIds(code),
            DateTimeOffset.UtcNow,
            blocksBoot,
            audience);

        switch (diagnostics)
        {
            case IDiagnosticsService service:
                service.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                EmitCompatibility(diagnostics, severity, code, message);
                break;
        }
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> DefaultActions(string code)
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect diagnostics",
                $"Inspect recent diagnostics for {code} and verify the owning Core service registration, dependency graph, and lifecycle state.",
                command: null,
                documentPath: "ccgs-data/project-docs/architecture/adr-0016-diagnostics-and-runtime-debugger-strategy.md")
        ];
    }

    private static IReadOnlyList<string> DefaultAdrIds(string code)
    {
        return FrameworkDiagnosticRecord.InferSystemId(code) switch
        {
            "GF-BOOT" => ["ADR-0001", "ADR-0016"],
            "GF-SERVICES" => ["ADR-0003", "ADR-0016"],
            "GF-LOG" => ["ADR-0016"],
            _ => ["ADR-0016"]
        };
    }

    private static IReadOnlyList<string> DefaultTraceabilityIds(string code)
    {
        return FrameworkDiagnosticRecord.InferSystemId(code) switch
        {
            "GF-BOOT" => ["TR-systems-index-002", "TR-systems-index-017", "TR-game-concept-008"],
            "GF-SERVICES" => ["TR-systems-index-003", "TR-systems-index-017", "TR-game-concept-008"],
            _ => ["TR-systems-index-017", "TR-game-concept-008"]
        };
    }

    private static void EmitCompatibility(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string message)
    {
        switch (severity)
        {
            case FrameworkDiagnosticSeverity.Trace:
            case FrameworkDiagnosticSeverity.Info:
                diagnostics.Info(code, message);
                break;
            case FrameworkDiagnosticSeverity.Warning:
                diagnostics.Warn(code, message);
                break;
            case FrameworkDiagnosticSeverity.Error:
            case FrameworkDiagnosticSeverity.Critical:
                diagnostics.Error(code, message);
                break;
            default:
                throw new InvalidOperationException($"Unsupported diagnostic severity: {severity}");
        }
    }
}
