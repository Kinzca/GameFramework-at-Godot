namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable plain handle for framework timer operations.
/// </summary>
public readonly record struct TimerHandle
{
    /// <summary>Creates a timer handle from a non-empty id.</summary>
    public TimerHandle(Guid id)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Timer handle id cannot be empty.", nameof(id));
        }

        Id = id;
    }

    /// <summary>Gets the stable handle id.</summary>
    public Guid Id { get; }

    /// <summary>Gets whether this handle contains a usable id.</summary>
    public bool IsValid => Id != Guid.Empty;

    /// <summary>Creates a new unique timer handle.</summary>
    public static TimerHandle New()
    {
        return new TimerHandle(Guid.NewGuid());
    }
}
