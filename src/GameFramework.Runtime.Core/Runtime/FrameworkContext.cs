namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable bootstrap context that groups the service registry and diagnostics facade.
/// </summary>
public sealed class FrameworkContext : IFrameworkContext
{
    /// <summary>Creates a framework context from its required contracts.</summary>
    public FrameworkContext(IServiceRegistry services, IFrameworkDiagnostics diagnostics)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
        Diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
    }

    /// <inheritdoc />
    public IServiceRegistry Services { get; }

    /// <inheritdoc />
    public IFrameworkDiagnostics Diagnostics { get; }
}
