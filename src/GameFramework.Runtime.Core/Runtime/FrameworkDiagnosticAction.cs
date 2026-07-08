namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Suggested remediation or verification step attached to a diagnostic record.
/// </summary>
public sealed record FrameworkDiagnosticAction
{
    /// <summary>Creates a diagnostic action.</summary>
    public FrameworkDiagnosticAction(
        string label,
        string description,
        string? command = null,
        string? documentPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        Label = label;
        Description = description;
        Command = string.IsNullOrWhiteSpace(command) ? null : command;
        DocumentPath = string.IsNullOrWhiteSpace(documentPath) ? null : documentPath;
    }

    /// <summary>Short action label for UI, logs, or test output.</summary>
    public string Label { get; }

    /// <summary>Human-readable explanation of the remediation step.</summary>
    public string Description { get; }

    /// <summary>Optional command that can verify or repair the issue.</summary>
    public string? Command { get; }

    /// <summary>Optional project-relative document path with more context.</summary>
    public string? DocumentPath { get; }
}
