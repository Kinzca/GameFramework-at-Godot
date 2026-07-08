namespace GameFrameworkAtGodot.Core;

internal static class SceneRequestDiagnostics
{
    public static void Emit(
        IFrameworkDiagnostics diagnostics,
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        SceneRequest request,
        IReadOnlyDictionary<string, string>? additionalContext = null,
        IReadOnlyList<FrameworkDiagnosticAction>? actions = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(request);

        var context = CreateContext(request, additionalContext);

        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context: context,
            actions: actions ??
            [
                new FrameworkDiagnosticAction(
                    "Inspect scene request boundary",
                    "Verify the requested scene key, local scene catalog registration, and Procedure call site; keep actual Godot scene changes behind the scene service.",
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0007-resource-and-scene-loading-strategy.md")
            ],
            relatedAdrIds: ["ADR-0004", "ADR-0007", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-007", "TR-systems-index-008", "TR-game-concept-008"]);
    }

    private static Dictionary<string, string> CreateContext(
        SceneRequest request,
        IReadOnlyDictionary<string, string>? additionalContext)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(request.SceneKey))
        {
            context["scene_key"] = SafeContextValue(request.SceneKey);
        }

        if (!string.IsNullOrWhiteSpace(request.RequesterProcedureId))
        {
            context["requester_procedure_id"] = request.RequesterProcedureId;
        }

        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            context["reason"] = request.Reason;
        }

        if (additionalContext is not null)
        {
            foreach (var pair in additionalContext)
            {
                if (!string.IsNullOrWhiteSpace(pair.Key))
                {
                    context[pair.Key] = SafeContextValue(pair.Value);
                }
            }
        }

        return context;
    }

    private static string SafeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return SceneKeyValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }
}
