namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Display-ready plain value for a runtime debug panel row.
/// </summary>
public sealed record RuntimeDebugPanelValue
{
    private const string RedactedDisplayValue = "[redacted]";

    /// <summary>Creates a runtime debug panel value.</summary>
    public RuntimeDebugPanelValue(
        string key,
        string label,
        string? displayValue,
        RuntimeDebugPanelValueKind kind,
        bool isRedacted = false,
        string? redactionReason = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Runtime debug panel value kind must be defined.");
        }

        var shouldRedact = isRedacted || kind == RuntimeDebugPanelValueKind.Redacted;

        Key = RuntimeDebugPanelValidation.NormalizeId(key, nameof(key));
        Label = RuntimeDebugPanelValidation.NormalizeRequiredText(label, nameof(label));
        Kind = shouldRedact ? RuntimeDebugPanelValueKind.Redacted : kind;
        IsRedacted = shouldRedact;
        DisplayValue = shouldRedact
            ? RedactedDisplayValue
            : RuntimeDebugPanelValidation.NormalizeOptionalText(displayValue);
        RedactionReason = shouldRedact
            ? RuntimeDebugPanelValidation.NormalizeRedactionReason(redactionReason)
            : string.Empty;
    }

    /// <summary>Stable value key.</summary>
    public string Key { get; }

    /// <summary>Short UI label.</summary>
    public string Label { get; }

    /// <summary>Display-ready value text.</summary>
    public string DisplayValue { get; }

    /// <summary>Value shape.</summary>
    public RuntimeDebugPanelValueKind Kind { get; }

    /// <summary>Whether the original value was intentionally removed before UI rendering.</summary>
    public bool IsRedacted { get; }

    /// <summary>Reason category for redaction. This must not contain the raw unsafe value.</summary>
    public string RedactionReason { get; }

    /// <summary>Creates a non-redacted display value.</summary>
    public static RuntimeDebugPanelValue Plain(
        string key,
        string label,
        string? displayValue,
        RuntimeDebugPanelValueKind kind = RuntimeDebugPanelValueKind.Text)
    {
        return new RuntimeDebugPanelValue(key, label, displayValue, kind);
    }

    /// <summary>Creates a redacted display value without carrying the unsafe raw value.</summary>
    public static RuntimeDebugPanelValue Redacted(
        string key,
        string label,
        string redactionReason = "sensitive")
    {
        return new RuntimeDebugPanelValue(
            key,
            label,
            RedactedDisplayValue,
            RuntimeDebugPanelValueKind.Redacted,
            isRedacted: true,
            redactionReason);
    }
}
