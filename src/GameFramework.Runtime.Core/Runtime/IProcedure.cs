namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines one Procedure/FSM state implementation owned by the Procedure service.
/// </summary>
public interface IProcedure
{
    /// <summary>Gets the stable procedure id.</summary>
    string ProcedureId { get; }

    /// <summary>Returns whether this procedure can be entered for the transition.</summary>
    Task<bool> CanEnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken);

    /// <summary>Enters this procedure for the transition.</summary>
    Task EnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken);

    /// <summary>Returns whether this procedure can be exited for the transition.</summary>
    Task<bool> CanExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken);

    /// <summary>Exits this procedure for the transition.</summary>
    Task ExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken);

    /// <summary>Runs an explicit Procedure tick without owning Godot process callbacks.</summary>
    Task TickAsync(
        IFrameworkContext context,
        TimeSpan deltaTime,
        CancellationToken cancellationToken);
}
