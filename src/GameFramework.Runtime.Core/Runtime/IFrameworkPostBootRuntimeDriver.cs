namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Optional runtime driver invoked by <see cref="GameFrameworkRoot"/> after Core boot has completed.
/// </summary>
public interface IFrameworkPostBootRuntimeDriver
{
    /// <summary>Gets the stable driver id for diagnostics.</summary>
    string DriverId { get; }

    /// <summary>Gets the owning package category for diagnostics and boundary checks.</summary>
    FrameworkPackageCategory Category { get; }

    /// <summary>Runs package-owned runtime startup after Core services have reached Booted.</summary>
    Task RunAfterBootAsync(IFrameworkContext context, CancellationToken cancellationToken);
}
