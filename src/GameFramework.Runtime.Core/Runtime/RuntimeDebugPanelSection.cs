namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Read-only section inside a runtime debug panel report.
/// </summary>
public sealed record RuntimeDebugPanelSection
{
    /// <summary>Creates a runtime debug panel section.</summary>
    public RuntimeDebugPanelSection(
        string sectionId,
        string title,
        RuntimeDebugPanelStatus status,
        IReadOnlyList<RuntimeDebugPanelRow>? rows,
        IReadOnlyList<RuntimeDebugPanelAction>? actions = null,
        string? summary = null,
        DateTimeOffset? updatedAtUtc = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Runtime debug panel section status must be defined.");
        }

        SectionId = RuntimeDebugPanelValidation.NormalizeId(sectionId, nameof(sectionId));
        Title = RuntimeDebugPanelValidation.NormalizeRequiredText(title, nameof(title));
        Status = status;
        Rows = RuntimeDebugPanelValidation.CopyItems(rows, nameof(rows));
        Actions = RuntimeDebugPanelValidation.CopyItems(actions, nameof(actions));
        Summary = RuntimeDebugPanelValidation.NormalizeOptionalText(summary);
        UpdatedAtUtc = RuntimeDebugPanelValidation.NormalizeOptionalTimestamp(updatedAtUtc);
    }

    /// <summary>Stable section id.</summary>
    public string SectionId { get; }

    /// <summary>Human-readable section title.</summary>
    public string Title { get; }

    /// <summary>Section status.</summary>
    public RuntimeDebugPanelStatus Status { get; }

    /// <summary>Display-ready section rows.</summary>
    public IReadOnlyList<RuntimeDebugPanelRow> Rows { get; }

    /// <summary>Metadata-only section action hints.</summary>
    public IReadOnlyList<RuntimeDebugPanelAction> Actions { get; }

    /// <summary>Optional display-ready section summary.</summary>
    public string Summary { get; }

    /// <summary>Optional UTC section update timestamp.</summary>
    public DateTimeOffset? UpdatedAtUtc { get; }
}
