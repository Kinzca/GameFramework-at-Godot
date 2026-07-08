namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by a Procedure transition request.
/// </summary>
public sealed record ProcedureTransitionResult
{
    /// <summary>Creates a Procedure transition result.</summary>
    public ProcedureTransitionResult(
        bool succeeded,
        string? fromProcedureId,
        string toProcedureId,
        string diagnosticCode,
        string message)
    {
        Succeeded = succeeded;
        if (!string.IsNullOrWhiteSpace(fromProcedureId))
        {
            FromProcedureId = fromProcedureId;
        }

        ToProcedureId = ProcedureDescriptor.RequireProcedureId(toProcedureId);
        DiagnosticCode = RequirePlainValue(diagnosticCode, nameof(diagnosticCode));
        Message = RequirePlainValue(message, nameof(message));
    }

    /// <summary>Gets whether the transition succeeded.</summary>
    public bool Succeeded { get; init; }

    /// <summary>Gets the procedure id active before the transition, if any.</summary>
    public string? FromProcedureId { get; init; }

    /// <summary>Gets the requested target procedure id.</summary>
    public string ToProcedureId { get; init; }

    /// <summary>Gets the stable diagnostic code describing the transition result.</summary>
    public string DiagnosticCode { get; init; }

    /// <summary>Gets the plain diagnostic message describing the transition result.</summary>
    public string Message { get; init; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value;
    }
}
