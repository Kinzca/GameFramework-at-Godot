using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain graph step for one Project Default Procedure and its next Procedure id.
/// </summary>
public sealed record DefaultFlowProcedureStep
{
    /// <summary>Creates a Project Default procedure graph step.</summary>
    public DefaultFlowProcedureStep(string procedureId, string? nextProcedureId)
    {
        ProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);
        NextProcedureId = string.IsNullOrWhiteSpace(nextProcedureId)
            ? null
            : ProcedureDescriptor.RequireProcedureId(nextProcedureId);
    }

    /// <summary>Gets the stable Procedure id for this step.</summary>
    public string ProcedureId { get; }

    /// <summary>Gets the next Procedure id, or null when this is the final step.</summary>
    public string? NextProcedureId { get; }
}
