namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Schedules Project Default UI refresh work onto its captured UI thread.</summary>
public interface IDefaultUiThreadDispatcher
{
    /// <summary>Dispatches one asynchronous UI refresh operation.</summary>
    Task DispatchAsync(Func<Task> callback);
}

/// <summary>SynchronizationContext-backed dispatcher captured from the Godot main thread.</summary>
public sealed class SynchronizationContextDefaultUiThreadDispatcher : IDefaultUiThreadDispatcher
{
    private readonly SynchronizationContext _context;

    /// <summary>Creates a dispatcher for an explicit UI synchronization context.</summary>
    public SynchronizationContextDefaultUiThreadDispatcher(SynchronizationContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc />
    public Task DispatchAsync(Func<Task> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        if (ReferenceEquals(SynchronizationContext.Current, _context))
        {
            return callback();
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _context.Post(
            async _ =>
            {
                try
                {
                    await callback();
                    completion.SetResult();
                }
                catch (Exception ex)
                {
                    completion.SetException(ex);
                }
            },
            null);
        return completion.Task;
    }
}

/// <summary>Deterministic inline dispatcher for pure C# tests.</summary>
public sealed class ImmediateDefaultUiThreadDispatcher : IDefaultUiThreadDispatcher
{
    /// <inheritdoc />
    public Task DispatchAsync(Func<Task> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        return callback();
    }
}
