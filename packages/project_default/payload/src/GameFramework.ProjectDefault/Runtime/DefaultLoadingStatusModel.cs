using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain Project Default loading/status UI data that can be rendered by a Godot Control adapter later.
/// </summary>
public sealed record DefaultLoadingStatusModel
{
    /// <summary>Creates a plain loading/status presentation model.</summary>
    public DefaultLoadingStatusModel(
        DefaultLoadingStatusPhase phase,
        string titleKey,
        string messageKey,
        string title,
        string message,
        IReadOnlyList<string> detailLines,
        IReadOnlyList<string> actionLines,
        string? diagnosticCode,
        FrameworkDiagnosticSeverity severity,
        bool blocksStartup,
        int maxLineLength,
        int? progressPercent = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titleKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLineLength);
        if (progressPercent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(progressPercent), "Loading progress must be in the range 0..100.");
        }

        Phase = phase;
        TitleKey = titleKey.Trim();
        MessageKey = messageKey.Trim();
        Title = title.Trim();
        Message = message.Trim();
        DetailLines = CopyLines(detailLines, nameof(detailLines));
        ActionLines = CopyLines(actionLines, nameof(actionLines));
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
        Severity = severity;
        BlocksStartup = blocksStartup;
        MaxLineLength = maxLineLength;
        ProgressPercent = progressPercent;
    }

    /// <summary>Gets the startup/status phase represented by this model.</summary>
    public DefaultLoadingStatusPhase Phase { get; }

    /// <summary>Gets the stable title localization key.</summary>
    public string TitleKey { get; }

    /// <summary>Gets the stable message localization key.</summary>
    public string MessageKey { get; }

    /// <summary>Gets the fallback title used before full localization is implemented.</summary>
    public string Title { get; }

    /// <summary>Gets the fallback message used before full localization is implemented.</summary>
    public string Message { get; }

    /// <summary>Gets wrapped, sanitized diagnostic/status detail lines for the UI adapter.</summary>
    public IReadOnlyList<string> DetailLines { get; }

    /// <summary>Gets wrapped, sanitized remediation lines for the UI adapter.</summary>
    public IReadOnlyList<string> ActionLines { get; }

    /// <summary>Gets the stable diagnostic code shown in error/degraded states, when available.</summary>
    public string? DiagnosticCode { get; }

    /// <summary>Gets the highest diagnostic severity represented by this status model.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets whether the displayed status blocks the default startup proof path.</summary>
    public bool BlocksStartup { get; }

    /// <summary>Gets the maximum source-verified line length for wrapped text.</summary>
    public int MaxLineLength { get; }

    /// <summary>
    /// Gets the explicit startup-stage progress percentage, or null when a presentation-only phase mapping should be used.
    /// </summary>
    public int? ProgressPercent { get; }

    private static IReadOnlyList<string> CopyLines(IReadOnlyList<string>? lines, string argumentName)
    {
        if (lines is null || lines.Count == 0)
        {
            return Array.Empty<string>();
        }

        var copy = lines
            .Select(line => line?.Trim() ?? string.Empty)
            .Where(line => line.Length > 0)
            .ToArray();
        if (copy.Length == 0)
        {
            return Array.Empty<string>();
        }

        if (copy.Any(line => line.Length == 0))
        {
            throw new ArgumentException("Loading status text lines cannot contain blank entries.", argumentName);
        }

        return Array.AsReadOnly(copy);
    }
}
