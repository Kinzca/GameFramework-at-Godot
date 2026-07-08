namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Read-only runtime debug panel snapshot shared by future tooling and UI adapters.
/// </summary>
public sealed record RuntimeDebugPanelReport
{
    /// <summary>Creates a runtime debug panel report.</summary>
    public RuntimeDebugPanelReport(
        DateTimeOffset capturedAtUtc,
        IReadOnlyList<RuntimeDebugPanelSection>? sections,
        string? source = null)
    {
        CapturedAtUtc = capturedAtUtc.ToUniversalTime();
        Sections = RuntimeDebugPanelValidation.CopyItems(sections, nameof(sections));
        Source = RuntimeDebugPanelValidation.NormalizeOptionalText(source);
    }

    /// <summary>UTC capture timestamp for the snapshot.</summary>
    public DateTimeOffset CapturedAtUtc { get; }

    /// <summary>Debug sections in display order.</summary>
    public IReadOnlyList<RuntimeDebugPanelSection> Sections { get; }

    /// <summary>Optional snapshot producer id.</summary>
    public string Source { get; }
}
