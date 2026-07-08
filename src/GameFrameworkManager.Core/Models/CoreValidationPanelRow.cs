namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic summary row prepared for the GameFramework editor validation panel.
/// </summary>
public sealed class CoreValidationPanelRow
{
    /// <summary>Summary row label.</summary>
    public string Label { get; init; } = "";

    /// <summary>Summary row value.</summary>
    public string Value { get; init; } = "";
}
