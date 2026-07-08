namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Built-in safe idle Procedure used when no Project Default startup Procedure is registered.
/// </summary>
public sealed class FrameworkIdleProcedure : IProcedure
{
    /// <inheritdoc />
    public string ProcedureId => FrameworkProcedureIds.Idle;

    /// <inheritdoc />
    public Task<bool> CanEnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ValidateCallbackInputs(context, transition, cancellationToken);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task EnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ValidateCallbackInputs(context, transition, cancellationToken);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<bool> CanExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ValidateCallbackInputs(context, transition, cancellationToken);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task ExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ValidateCallbackInputs(context, transition, cancellationToken);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task TickAsync(
        IFrameworkContext context,
        TimeSpan deltaTime,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static void ValidateCallbackInputs(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transition);
        cancellationToken.ThrowIfCancellationRequested();
    }
}
