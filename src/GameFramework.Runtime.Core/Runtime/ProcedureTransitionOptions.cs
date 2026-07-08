namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Options for a Procedure transition request.
/// </summary>
public sealed record ProcedureTransitionOptions
{
    /// <summary>Gets default transition options.</summary>
    public static ProcedureTransitionOptions Default { get; } = new();

    /// <summary>Creates Procedure transition options.</summary>
    public ProcedureTransitionOptions(
        bool allowSameProcedureRestart = false,
        string? reason = null)
    {
        AllowSameProcedureRestart = allowSameProcedureRestart;
        Reason = reason;
    }

    /// <summary>Gets whether a transition may restart the currently active procedure.</summary>
    public bool AllowSameProcedureRestart { get; init; }

    /// <summary>Gets a plain diagnostic reason for the transition.</summary>
    public string? Reason { get; init; }
}
