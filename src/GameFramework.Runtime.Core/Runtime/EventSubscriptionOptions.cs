namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable metadata used when creating a framework event subscription.
/// </summary>
public sealed record EventSubscriptionOptions
{
    /// <summary>Gets the default subscription options.</summary>
    public static EventSubscriptionOptions Default { get; } = new();

    /// <summary>Creates subscription metadata.</summary>
    public EventSubscriptionOptions(
        int priority = 0,
        string? diagnosticName = null,
        bool allowDuplicate = false)
    {
        Priority = priority;
        DiagnosticName = string.IsNullOrWhiteSpace(diagnosticName) ? null : diagnosticName;
        AllowDuplicate = allowDuplicate;
    }

    /// <summary>Gets the dispatch priority; lower values run first.</summary>
    public int Priority { get; init; }

    /// <summary>Gets an optional stable name used by later diagnostics stories.</summary>
    public string? DiagnosticName { get; init; }

    /// <summary>Gets whether this subscription intentionally allows duplicate owner/handler identity.</summary>
    public bool AllowDuplicate { get; init; }
}
