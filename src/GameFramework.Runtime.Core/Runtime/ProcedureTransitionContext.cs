namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain context passed to Procedure lifecycle callbacks during a transition.
/// </summary>
public sealed record ProcedureTransitionContext
{
    /// <summary>Creates Procedure transition context.</summary>
    public ProcedureTransitionContext(
        string? fromProcedureId,
        string toProcedureId,
        string? reason = null)
    {
        if (!string.IsNullOrWhiteSpace(fromProcedureId))
        {
            FromProcedureId = fromProcedureId;
        }

        ToProcedureId = ProcedureDescriptor.RequireProcedureId(toProcedureId);
        Reason = reason;
    }

    /// <summary>Gets the previously active procedure id, if any.</summary>
    public string? FromProcedureId { get; init; }

    /// <summary>Gets the target procedure id.</summary>
    public string ToProcedureId { get; init; }

    /// <summary>Gets the plain diagnostic reason for the transition, if any.</summary>
    public string? Reason { get; init; }
}
