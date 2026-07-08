namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Exposes framework services and early diagnostics to runtime modules.
/// </summary>
public interface IFrameworkContext
{
    /// <summary>Gets the typed service registry for framework-owned services.</summary>
    IServiceRegistry Services { get; }

    /// <summary>Gets the diagnostics facade available during bootstrap.</summary>
    IFrameworkDiagnostics Diagnostics { get; }
}
