using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain diagnostic emitted when a scene key or local scene catalog entry fails validation.
/// </summary>
public sealed record SceneKeyValidationDiagnostic
{
    /// <summary>Creates a scene-key validation diagnostic.</summary>
    public SceneKeyValidationDiagnostic(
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

    /// <summary>Stable diagnostic code used by tests, logs, and tooling.</summary>
    public string Code { get; }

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
        return SceneKeyValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }
}
