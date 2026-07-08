namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Read-only row inside a runtime debug panel section.
/// </summary>
public sealed record RuntimeDebugPanelRow
{
    /// <summary>Creates a runtime debug panel row.</summary>
    public RuntimeDebugPanelRow(
        string rowId,
        string label,
        RuntimeDebugPanelStatus status,
        IReadOnlyList<RuntimeDebugPanelValue>? values,
        IReadOnlyList<RuntimeDebugPanelAction>? actions = null,
        DateTimeOffset? updatedAtUtc = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Runtime debug panel row status must be defined.");
        }

        RowId = RuntimeDebugPanelValidation.NormalizeId(rowId, nameof(rowId));
        Label = RuntimeDebugPanelValidation.NormalizeRequiredText(label, nameof(label));
        Status = status;
        Values = RuntimeDebugPanelValidation.CopyItems(values, nameof(values));
        Actions = RuntimeDebugPanelValidation.CopyItems(actions, nameof(actions));
        UpdatedAtUtc = RuntimeDebugPanelValidation.NormalizeOptionalTimestamp(updatedAtUtc);
    }

    /// <summary>Stable row id.</summary>
    public string RowId { get; }

    /// <summary>Short UI label.</summary>
    public string Label { get; }

    /// <summary>Row status.</summary>
    public RuntimeDebugPanelStatus Status { get; }

    /// <summary>Display-ready row values.</summary>
    public IReadOnlyList<RuntimeDebugPanelValue> Values { get; }

    /// <summary>Metadata-only row action hints.</summary>
    public IReadOnlyList<RuntimeDebugPanelAction> Actions { get; }

    /// <summary>Optional UTC row update timestamp.</summary>
    public DateTimeOffset? UpdatedAtUtc { get; }
}
