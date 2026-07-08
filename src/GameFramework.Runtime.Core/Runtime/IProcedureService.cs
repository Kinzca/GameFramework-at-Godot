namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the Core-owned Procedure/FSM service contract.
/// </summary>
public interface IProcedureService : IFrameworkService
{
    /// <summary>Gets the active procedure id, or an empty value before startup.</summary>
    string CurrentProcedureId { get; }

    /// <summary>Gets the current Procedure service lifecycle state.</summary>
    ProcedureServiceState State { get; }

    /// <summary>Gets descriptor snapshots for registered procedures.</summary>
    IReadOnlyList<ProcedureDescriptor> Procedures { get; }

    /// <summary>Registers a procedure implementation with its descriptor.</summary>
    void RegisterProcedure(ProcedureDescriptor descriptor, IProcedure procedure);

    /// <summary>Configures the startup procedure before the service starts.</summary>
    void ConfigureStartProcedure(string procedureId);

    /// <summary>Starts the Procedure service and enters the configured start procedure.</summary>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>Changes to a procedure using default transition options.</summary>
    Task<ProcedureTransitionResult> ChangeToAsync(string procedureId, CancellationToken cancellationToken);

    /// <summary>Changes to a procedure using explicit transition options.</summary>
    Task<ProcedureTransitionResult> ChangeToAsync(
        string procedureId,
        ProcedureTransitionOptions? options,
        CancellationToken cancellationToken);
}
