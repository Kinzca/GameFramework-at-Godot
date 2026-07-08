namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the lifecycle contract implemented by framework-managed services.
/// </summary>
public interface IFrameworkService
{
    /// <summary>Gets a stable human-readable service name for diagnostics.</summary>
    string ServiceName { get; }

    /// <summary>Gets service contracts that must be registered before this service can initialize.</summary>
    IReadOnlyList<Type> RequiredServices { get; }

    /// <summary>Gets service contracts that can be used when present but do not block initialization.</summary>
    IReadOnlyList<Type> OptionalServices { get; }

    /// <summary>Initializes the service with the active framework context.</summary>
    Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken);

    /// <summary>Shuts down service-owned resources.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}
