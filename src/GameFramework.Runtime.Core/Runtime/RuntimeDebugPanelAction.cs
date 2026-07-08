namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Read-only action hint attached to a runtime debug panel section or row.
/// </summary>
public sealed record RuntimeDebugPanelAction
{
    /// <summary>Creates runtime debug action metadata.</summary>
    public RuntimeDebugPanelAction(
        string actionId,
        string label,
        string description,
        RuntimeDebugPanelActionKind kind,
        string? target = null,
        bool enabled = true)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Runtime debug panel action kind must be defined.");
        }

        ActionId = RuntimeDebugPanelValidation.NormalizeId(actionId, nameof(actionId));
        Label = RuntimeDebugPanelValidation.NormalizeRequiredText(label, nameof(label));
        Description = RuntimeDebugPanelValidation.NormalizeRequiredText(description, nameof(description));
        Kind = kind;
        Target = RuntimeDebugPanelValidation.NormalizeActionTarget(target, nameof(target));
        Enabled = enabled;
    }

    /// <summary>Stable action id.</summary>
    public string ActionId { get; }

    /// <summary>Short UI label.</summary>
    public string Label { get; }

    /// <summary>Human-readable action description.</summary>
    public string Description { get; }

    /// <summary>Action category.</summary>
    public RuntimeDebugPanelActionKind Kind { get; }

    /// <summary>Optional project-relative document path or target section id.</summary>
    public string Target { get; }

    /// <summary>Whether a later UI adapter may expose the action.</summary>
    public bool Enabled { get; }
}
