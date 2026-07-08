namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain finding row prepared for the GameFramework editor validation panel.
/// </summary>
public sealed class CoreValidationPanelFinding
{
    /// <summary>Stable finding id.</summary>
    public string Id { get; init; } = "";

    /// <summary>Owning framework system id.</summary>
    public string SystemId { get; init; } = "";

    /// <summary>Finding severity.</summary>
    public CoreValidationSeverity Severity { get; init; }

    /// <summary>Text label that distinguishes blocking and non-blocking findings.</summary>
    public string BlockingLabel { get; init; } = "";

    /// <summary>Sanitized finding message.</summary>
    public string Message { get; init; } = "";

    /// <summary>Sanitized next action.</summary>
    public string Action { get; init; } = "";
}
