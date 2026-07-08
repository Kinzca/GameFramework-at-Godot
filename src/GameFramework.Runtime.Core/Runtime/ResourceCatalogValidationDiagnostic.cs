using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain diagnostic emitted when a resource catalog candidate fails validation.
/// </summary>
public sealed record ResourceCatalogValidationDiagnostic
{
    private static readonly IReadOnlyList<string> DefaultAdrIds = Array.AsReadOnly(["ADR-0007", "ADR-0016"]);
    private static readonly IReadOnlyList<string> DefaultTraceabilityIds = Array.AsReadOnly([
        "TR-systems-index-007",
        "TR-systems-index-017",
        "TR-game-concept-008"
    ]);

    /// <summary>Creates a resource catalog validation diagnostic.</summary>
    public ResourceCatalogValidationDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        FrameworkDiagnosticAudience audience,
        FrameworkDiagnosticAction suggestedAction,
        ResourceCatalogBootImpact bootImpact,
        bool blocksBoot,
        IReadOnlyDictionary<string, string>? context = null,
        IReadOnlyList<string>? relatedAdrIds = null,
        IReadOnlyList<string>? relatedTraceabilityIds = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(suggestedAction);

        Code = code.Trim();
        SystemId = "GF-RESOURCE";
        Message = message.Trim();
        Severity = severity;
        Audience = audience;
        SuggestedAction = suggestedAction;
        BootImpact = bootImpact;
        BlocksBoot = blocksBoot;
        Context = context is null
            ? ReadOnlyDictionary<string, string>.Empty
            : new ReadOnlyDictionary<string, string>(
                context.ToDictionary(
                    pair => pair.Key,
                    pair => SanitizeContextValue(pair.Value),
                    StringComparer.Ordinal));
        RelatedAdrIds = Array.AsReadOnly((relatedAdrIds ?? DefaultAdrIds).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim()).ToArray());
        RelatedTraceabilityIds = Array.AsReadOnly((relatedTraceabilityIds ?? DefaultTraceabilityIds).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value.Trim()).ToArray());
    }

    /// <summary>Stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Owning systems-index id.</summary>
    public string SystemId { get; }

    /// <summary>Human-readable validation failure message.</summary>
    public string Message { get; }

    /// <summary>Severity attached to the validation failure.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Primary audience expected to fix or triage the issue.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Suggested remediation step for this failure.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Whether the issue is Core-blocking, Project Default degraded, or optional degraded.</summary>
    public ResourceCatalogBootImpact BootImpact { get; }

    /// <summary>Whether this diagnostic prevents Core runtime readiness.</summary>
    public bool BlocksBoot { get; }

    /// <summary>Sanitized plain-string context values that are safe for diagnostics.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    /// <summary>Related architecture decision ids.</summary>
    public IReadOnlyList<string> RelatedAdrIds { get; }

    /// <summary>Related traceability requirement ids.</summary>
    public IReadOnlyList<string> RelatedTraceabilityIds { get; }

    private static string SanitizeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return ResourceCatalogValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }
}
