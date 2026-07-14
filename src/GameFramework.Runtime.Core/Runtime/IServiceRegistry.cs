using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the typed service access boundary used by framework runtime modules.
/// </summary>
public interface IServiceRegistry
{
    /// <summary>Registers a service instance for its contract type.</summary>
    void Register<TService>(TService service, ServiceRegistrationOptions? options = null) where TService : class;

    /// <summary>Returns a required service or throws when the contract is unavailable.</summary>
    TService Get<TService>() where TService : class;

    /// <summary>Attempts to resolve a service contract without throwing.</summary>
    bool TryGet<TService>([MaybeNullWhen(false)] out TService service) where TService : class;

    /// <summary>Validates and initializes registered services in deterministic dependency order.</summary>
    Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Initializes the Required Core dependency closure while leaving uninitialized adapter slots open for extension composition.
    /// Call <see cref="InitializeRemainingAsync"/> after extensions finish registering their services.
    /// </summary>
    Task InitializeRequiredCoreAsync(IFrameworkContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Seals service registration and initializes all services left registered after extension composition.
    /// Call <see cref="InitializeRequiredCoreAsync"/> first.
    /// </summary>
    Task InitializeRemainingAsync(
        IFrameworkContext context,
        bool continueOnNonRequiredFailure = false,
        CancellationToken cancellationToken = default);

    /// <summary>Shuts down services that reached Ready in reverse initialization order.</summary>
    Task ShutdownAsync(IFrameworkDiagnostics diagnostics, CancellationToken cancellationToken = default);

    /// <summary>Gets a stable descriptor snapshot for registered service contracts.</summary>
    IReadOnlyList<ServiceDescriptor> Descriptors { get; }
}
