using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain diagnostic emitted when settings keys or values fail validation.
/// </summary>
public sealed record SettingsValidationDiagnostic
{
    /// <summary>Creates a settings validation diagnostic.</summary>
    public SettingsValidationDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        FrameworkDiagnosticAudience audience,
        FrameworkDiagnosticAction suggestedAction,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(suggestedAction);

        Code = code.Trim();
        SystemId = "GF-SETTINGS";
        Message = message.Trim();
        Severity = severity;
        Audience = audience;
        SuggestedAction = suggestedAction;
        Context = context is null
            ? ReadOnlyDictionary<string, string>.Empty
            : new ReadOnlyDictionary<string, string>(
                context.ToDictionary(
                    pair => pair.Key,
                    pair => SanitizeContextValue(pair.Value),
                    StringComparer.Ordinal));
    }

    /// <summary>Stable lowercase dotted diagnostic code used by tests, logs, and tools.</summary>
    public string Code { get; }

    /// <summary>Owning systems-index id for diagnostics routing.</summary>
    public string SystemId { get; }

    /// <summary>Human-readable validation failure message.</summary>
    public string Message { get; }

    /// <summary>Severity attached to the validation failure.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Primary audience expected to fix or triage the issue.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Suggested remediation step for this failure.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Sanitized plain-string context values that are safe for diagnostics.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    private static string SanitizeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return SettingsValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }
}
