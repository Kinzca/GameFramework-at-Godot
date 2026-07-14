using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Minimal registry placeholder used before the lifecycle registry story fills in behavior.
/// </summary>
public sealed class EmptyServiceRegistry : IServiceRegistry
{
    /// <inheritdoc />
    public void Register<TService>(TService service, ServiceRegistrationOptions? options = null) where TService : class
    {
        throw new NotSupportedException("Service registration is implemented by the service registry lifecycle story.");
    }

    /// <inheritdoc />
    public TService Get<TService>() where TService : class
    {
        throw new InvalidOperationException($"Service is not registered: {typeof(TService).FullName}");
    }

    /// <inheritdoc />
    public bool TryGet<TService>([MaybeNullWhen(false)] out TService service) where TService : class
    {
        service = null;
        return false;
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task InitializeRequiredCoreAsync(IFrameworkContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task InitializeRemainingAsync(
        IFrameworkContext context,
        bool continueOnNonRequiredFailure = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _ = continueOnNonRequiredFailure;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(IFrameworkDiagnostics diagnostics, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IReadOnlyList<ServiceDescriptor> Descriptors => [];
}
