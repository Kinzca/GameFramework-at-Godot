namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// In-memory Project Default startup settings handoff between startup Procedures.
/// </summary>
public sealed class DefaultStartupSettingsState : IDefaultStartupSettingsState
{
    private readonly object _sync = new();
    private DefaultStartupSettings? _current;

    /// <inheritdoc />
    public bool HasSettings
    {
        get
        {
            lock (_sync)
            {
                return _current is not null;
            }
        }
    }

    /// <inheritdoc />
    public DefaultStartupSettings? Current
    {
        get
        {
            lock (_sync)
            {
                return _current;
            }
        }
    }

    /// <inheritdoc />
    public void Store(DefaultStartupSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_sync)
        {
            _current = settings;
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_sync)
        {
            _current = null;
        }
    }
}
