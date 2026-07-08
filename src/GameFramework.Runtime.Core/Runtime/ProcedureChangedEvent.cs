namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain framework event published after a successful Procedure transition.
/// </summary>
public sealed record ProcedureChangedEvent
{
    /// <summary>Creates a Procedure changed event payload.</summary>
    public ProcedureChangedEvent(
        string? fromProcedureId,
        string toProcedureId,
        string? reason,
        string diagnosticCode,
        string message)
    {
        if (!string.IsNullOrWhiteSpace(fromProcedureId))
        {
            FromProcedureId = fromProcedureId;
        }

        ToProcedureId = ProcedureDescriptor.RequireProcedureId(toProcedureId);
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason;
        DiagnosticCode = RequirePlainValue(diagnosticCode, nameof(diagnosticCode));
        Message = RequirePlainValue(message, nameof(message));
    }

    /// <summary>Gets the previously active Procedure id, if any.</summary>
    public string? FromProcedureId { get; }

    /// <summary>Gets the newly active Procedure id.</summary>
    public string ToProcedureId { get; }

    /// <summary>Gets the plain transition reason, if one was supplied.</summary>
    public string? Reason { get; }

    /// <summary>Gets the stable diagnostic code associated with the successful transition.</summary>
    public string DiagnosticCode { get; }

    /// <summary>Gets a plain human-readable transition message.</summary>
    public string Message { get; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value;
    }
}
