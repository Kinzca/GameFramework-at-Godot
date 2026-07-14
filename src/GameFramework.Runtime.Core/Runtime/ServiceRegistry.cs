using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# typed registry for framework service contracts.
/// </summary>
public sealed class ServiceRegistry : IServiceRegistry
{
    private readonly Dictionary<Type, object> _services = [];
    private readonly List<ServiceDescriptor> _descriptors = [];
    private readonly List<Type> _successfulInitializationOrder = [];
    private bool _requiredCoreInitialized;
    private bool _registrationSealed;

    /// <inheritdoc />
    public void Register<TService>(TService service, ServiceRegistrationOptions? options = null) where TService : class
    {
        ArgumentNullException.ThrowIfNull(service);

        var serviceType = typeof(TService);
        var registrationOptions = options ?? ServiceRegistrationOptions.Default;
        var lifecycleService = service as IFrameworkService;

        if (_registrationSealed)
        {
            throw new InvalidOperationException(
                $"Service registration is sealed after Runtime Ready: {serviceType.FullName}.");
        }

        if (_services.ContainsKey(serviceType))
        {
            ReplaceRegisteredService(serviceType, service, lifecycleService, registrationOptions);
            return;
        }

        var descriptor = new ServiceDescriptor(
            serviceType,
            service.GetType(),
            replacedImplementationType: null,
            registrationOptions.Category,
            registrationOptions.RequiredForCoreBoot,
            registrationOptions.ReplaceableAdapterSlot,
            registrationOptions.EditorOnly,
            CopyDependencies(lifecycleService?.RequiredServices, nameof(IFrameworkService.RequiredServices)),
            CopyDependencies(lifecycleService?.OptionalServices, nameof(IFrameworkService.OptionalServices)),
            ServiceLifecycleState.Registered);

        _services.Add(serviceType, service);
        _descriptors.Add(descriptor);
    }

    /// <inheritdoc />
    public TService Get<TService>() where TService : class
    {
        if (TryGet<TService>(out var service))
        {
            return service;
        }

        throw new InvalidOperationException($"Service is not registered: {typeof(TService).FullName}");
    }

    /// <inheritdoc />
    public bool TryGet<TService>([MaybeNullWhen(false)] out TService service) where TService : class
    {
        if (_services.TryGetValue(typeof(TService), out var value))
        {
            service = (TService)value;
            return true;
        }

        service = null;
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<ServiceDescriptor> Descriptors => _descriptors.ToArray();

    /// <inheritdoc />
    public async Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken = default)
    {
        await InitializeRequiredCoreAsync(context, cancellationToken);
        await InitializeRemainingAsync(
                context,
                continueOnNonRequiredFailure: false,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task InitializeRequiredCoreAsync(
        IFrameworkContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureServicesCanInitialize(context.Diagnostics);
        if (_registrationSealed || _requiredCoreInitialized)
        {
            FrameworkDiagnosticsEmitter.Emit(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.services.initialization_restart_blocked",
                "Service registry cannot restart initialization",
                "The service registry uses a single registration and initialization lifetime; create a new registry for a new framework runtime.",
                blocksBoot: true);
            throw new InvalidOperationException(
                "Service registry initialization has already started or completed and cannot be restarted.");
        }

        ValidatePackageBoundaries(context.Diagnostics);

        var orderedDescriptors = ValidateAndOrder(context.Diagnostics);
        _successfulInitializationOrder.Clear();
        var requiredCoreClosure = BuildRequiredCoreDependencyClosure();

        try
        {
            await InitializeDescriptorsAsync(
                    orderedDescriptors.Where(descriptor => requiredCoreClosure.Contains(descriptor.ServiceType)),
                    context,
                    failOnInitializationError: true,
                    cancellationToken);
            _requiredCoreInitialized = true;
        }
        catch
        {
            _registrationSealed = true;
            throw;
        }
    }

    /// <inheritdoc />
    public async Task InitializeRemainingAsync(
        IFrameworkContext context,
        bool continueOnNonRequiredFailure = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_requiredCoreInitialized)
        {
            throw new InvalidOperationException(
                "Required Core services must initialize before remaining services.");
        }

        if (_registrationSealed)
        {
            throw new InvalidOperationException("Remaining services have already initialized.");
        }

        ValidatePackageBoundaries(context.Diagnostics);
        var orderedDescriptors = ValidateAndOrder(context.Diagnostics);
        ReportMissingOptionalDependencies(orderedDescriptors, context.Diagnostics);
        _registrationSealed = true;

        await InitializeDescriptorsAsync(
                orderedDescriptors.Where(descriptor => descriptor.State == ServiceLifecycleState.Registered),
                context,
                failOnInitializationError: !continueOnNonRequiredFailure,
                cancellationToken);
    }

    private async Task InitializeDescriptorsAsync(
        IEnumerable<ServiceDescriptor> descriptors,
        IFrameworkContext context,
        bool failOnInitializationError,
        CancellationToken cancellationToken)
    {
        foreach (var descriptor in descriptors)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                await ShutdownReadyServicesAsync(
                        context.Diagnostics,
                        CancellationToken.None,
                        isRollback: true);
                cancellationToken.ThrowIfCancellationRequested();
            }

            var failedDependency = descriptor.RequiredServices
                .Select(GetDescriptor)
                .FirstOrDefault(required => required.State == ServiceLifecycleState.Failed);
            if (failedDependency is not null)
            {
                SetState(descriptor.ServiceType, ServiceLifecycleState.Failed);
                ReportDependencyInitializationFailure(context.Diagnostics, descriptor, failedDependency);
                if (failOnInitializationError || descriptor.RequiredForCoreBoot)
                {
                    await ShutdownReadyServicesAsync(
                            context.Diagnostics,
                            CancellationToken.None,
                            isRollback: true);
                    throw new InvalidOperationException(
                        $"Service {FormatType(descriptor.ServiceType)} depends on failed service {FormatType(failedDependency.ServiceType)}.");
                }

                continue;
            }

            SetState(descriptor.ServiceType, ServiceLifecycleState.Initializing);

            if (_services[descriptor.ServiceType] is IFrameworkService lifecycleService)
            {
                try
                {
                    await lifecycleService.InitializeAsync(context, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    SetState(descriptor.ServiceType, ServiceLifecycleState.Failed);
                    await ShutdownReadyServicesAsync(
                            context.Diagnostics,
                            CancellationToken.None,
                            isRollback: true);
                    throw;
                }
                catch (Exception ex)
                {
                    SetState(descriptor.ServiceType, ServiceLifecycleState.Failed);
                    ReportInitializationFailure(context.Diagnostics, descriptor, ex);
                    if (failOnInitializationError || descriptor.RequiredForCoreBoot)
                    {
                        await ShutdownReadyServicesAsync(
                                context.Diagnostics,
                                CancellationToken.None,
                                isRollback: true);
                        throw;
                    }

                    continue;
                }
            }

            SetState(descriptor.ServiceType, ServiceLifecycleState.Ready);
            _successfulInitializationOrder.Add(descriptor.ServiceType);
        }
    }

    private HashSet<Type> BuildRequiredCoreDependencyClosure()
    {
        var descriptorsByType = _descriptors.ToDictionary(descriptor => descriptor.ServiceType);
        var closure = new HashSet<Type>();
        var pending = new Stack<Type>(_descriptors
            .Where(descriptor => descriptor.RequiredForCoreBoot)
            .Select(descriptor => descriptor.ServiceType));

        while (pending.Count > 0)
        {
            var serviceType = pending.Pop();
            if (!closure.Add(serviceType) || !descriptorsByType.TryGetValue(serviceType, out var descriptor))
            {
                continue;
            }

            foreach (var dependency in descriptor.RequiredServices)
            {
                pending.Push(dependency);
            }
        }

        return closure;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(IFrameworkDiagnostics diagnostics, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        cancellationToken.ThrowIfCancellationRequested();
        return ShutdownReadyServicesAsync(diagnostics, cancellationToken, isRollback: false);
    }

    private static IReadOnlyList<Type> CopyDependencies(IReadOnlyList<Type>? dependencies, string sourceName)
    {
        if (dependencies is null || dependencies.Count == 0)
        {
            return [];
        }

        var copy = dependencies.ToArray();
        if (copy.Any(type => type is null))
        {
            throw new ArgumentException("Service dependency declarations cannot contain null entries.", sourceName);
        }

        return Array.AsReadOnly(copy);
    }

    private void EnsureServicesCanInitialize(IFrameworkDiagnostics diagnostics)
    {
        var invalidDescriptor = _descriptors.FirstOrDefault(descriptor =>
            descriptor.State is not ServiceLifecycleState.Registered and not ServiceLifecycleState.ShutDown);

        if (invalidDescriptor is null)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            FrameworkDiagnosticSeverity.Error,
            "gf.services.invalid_initialization_state",
            "Service cannot initialize from current lifecycle state",
            $"Service {FormatType(invalidDescriptor.ServiceType)} cannot initialize from state {invalidDescriptor.State}.",
            blocksBoot: true,
            context: new Dictionary<string, string>
            {
                ["service_type"] = FormatType(invalidDescriptor.ServiceType),
                ["implementation_type"] = FormatType(invalidDescriptor.ImplementationType),
                ["state"] = invalidDescriptor.State.ToString()
            });

        throw new InvalidOperationException(
            $"Service {FormatType(invalidDescriptor.ServiceType)} cannot initialize from state {invalidDescriptor.State}.");
    }

    private void ValidatePackageBoundaries(IFrameworkDiagnostics diagnostics)
    {
        var invalidDescriptors = _descriptors
            .Where(descriptor => descriptor.RequiredForCoreBoot &&
                (descriptor.Category != FrameworkPackageCategory.Core || descriptor.EditorOnly))
            .ToArray();
        var invalidDependencyEdges = FindInvalidCoreBootDependencies();

        if (invalidDescriptors.Length == 0 && invalidDependencyEdges.Count == 0)
        {
            return;
        }

        foreach (var descriptor in invalidDescriptors)
        {
            FrameworkDiagnosticsEmitter.Emit(
                diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.services.invalid_core_requirement",
                "Service cannot be a Core boot requirement",
                $"Service {FormatServiceIdentity(descriptor)} cannot use RequiredForCoreBoot with category={descriptor.Category}, editorOnly={descriptor.EditorOnly}.",
                blocksBoot: true,
                context: new Dictionary<string, string>
                {
                    ["service_type"] = FormatType(descriptor.ServiceType),
                    ["implementation_type"] = FormatType(descriptor.ImplementationType),
                    ["category"] = descriptor.Category.ToString(),
                    ["editor_only"] = descriptor.EditorOnly.ToString(),
                    ["required_for_core_boot"] = descriptor.RequiredForCoreBoot.ToString()
                });
        }

        foreach (var (root, dependency) in invalidDependencyEdges)
        {
            FrameworkDiagnosticsEmitter.Emit(
                diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.services.invalid_core_dependency",
                "Required Core service depends on an invalid service boundary",
                $"Required Core boot service {FormatServiceIdentity(root)} cannot depend on {FormatServiceIdentity(dependency)} with category={dependency.Category}, editorOnly={dependency.EditorOnly}.",
                blocksBoot: true,
                context: new Dictionary<string, string>
                {
                    ["service_type"] = FormatType(root.ServiceType),
                    ["implementation_type"] = FormatType(root.ImplementationType),
                    ["dependency_type"] = FormatType(dependency.ServiceType),
                    ["dependency_implementation_type"] = FormatType(dependency.ImplementationType),
                    ["dependency_category"] = dependency.Category.ToString(),
                    ["dependency_editor_only"] = dependency.EditorOnly.ToString()
                });
        }

        throw new InvalidOperationException(
            "Core boot package boundary validation failed: " +
            string.Join(", ", invalidDescriptors.Select(FormatServiceIdentity).Concat(
                invalidDependencyEdges.Select(edge => $"{FormatServiceIdentity(edge.Root)} -> {FormatServiceIdentity(edge.Dependency)}"))));
    }

    private IReadOnlyList<(ServiceDescriptor Root, ServiceDescriptor Dependency)> FindInvalidCoreBootDependencies()
    {
        var descriptorsByType = _descriptors.ToDictionary(descriptor => descriptor.ServiceType);
        var invalidEdges = new List<(ServiceDescriptor Root, ServiceDescriptor Dependency)>();

        foreach (var root in _descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            var visited = new HashSet<Type>();
            var pending = new Queue<Type>(root.RequiredServices.Distinct());

            while (pending.Count > 0)
            {
                var dependencyType = pending.Dequeue();
                if (!visited.Add(dependencyType) || !descriptorsByType.TryGetValue(dependencyType, out var dependency))
                {
                    continue;
                }

                if (dependency.Category != FrameworkPackageCategory.Core || dependency.EditorOnly)
                {
                    invalidEdges.Add((root, dependency));
                    continue;
                }

                foreach (var childDependency in dependency.RequiredServices.Distinct())
                {
                    pending.Enqueue(childDependency);
                }
            }
        }

        return invalidEdges;
    }

    private IReadOnlyList<ServiceDescriptor> ValidateAndOrder(IFrameworkDiagnostics diagnostics)
    {
        var registeredTypes = _services.Keys.ToHashSet();
        var missingDependencies = _descriptors
            .SelectMany(descriptor => descriptor.RequiredServices
                .Distinct()
                .Where(dependency => !registeredTypes.Contains(dependency))
                .Select(dependency => (Service: descriptor.ServiceType, Dependency: dependency)))
            .ToArray();

        if (missingDependencies.Length > 0)
        {
            foreach (var missing in missingDependencies)
            {
                FrameworkDiagnosticsEmitter.Emit(
                    diagnostics,
                    FrameworkDiagnosticSeverity.Error,
                    "gf.services.missing_required",
                    "Required service dependency is missing",
                    $"Service {FormatType(missing.Service)} requires missing service {FormatType(missing.Dependency)}.",
                    blocksBoot: true,
                    context: new Dictionary<string, string>
                    {
                        ["service_type"] = FormatType(missing.Service),
                        ["dependency_type"] = FormatType(missing.Dependency)
                    },
                    actions:
                    [
                        new FrameworkDiagnosticAction(
                            "Register required dependency",
                            "Register the missing service before Core validation or remove the hard dependency from the service contract.",
                            command: null,
                            documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
                    ]);
            }

            throw new InvalidOperationException(
                "Required service dependencies are missing: " +
                string.Join(", ", missingDependencies.Select(missing => $"{FormatType(missing.Service)} -> {FormatType(missing.Dependency)}")));
        }

        var descriptorsByType = _descriptors.ToDictionary(descriptor => descriptor.ServiceType);
        var inDegree = _descriptors.ToDictionary(descriptor => descriptor.ServiceType, _ => 0);
        var dependents = _descriptors.ToDictionary(descriptor => descriptor.ServiceType, _ => new List<Type>());

        foreach (var descriptor in _descriptors)
        {
            var orderingDependencies = descriptor.RequiredServices
                .Concat(descriptor.OptionalServices.Where(registeredTypes.Contains))
                .Distinct();
            foreach (var dependency in orderingDependencies)
            {
                if (!descriptorsByType.ContainsKey(dependency))
                {
                    continue;
                }

                inDegree[descriptor.ServiceType]++;
                dependents[dependency].Add(descriptor.ServiceType);
            }
        }

        var order = new List<ServiceDescriptor>(_descriptors.Count);
        var queue = _descriptors
            .Where(descriptor => inDegree[descriptor.ServiceType] == 0)
            .Select(descriptor => descriptor.ServiceType)
            .ToList();

        while (queue.Count > 0)
        {
            var serviceType = queue[0];
            queue.RemoveAt(0);
            order.Add(descriptorsByType[serviceType]);

            foreach (var dependentType in dependents[serviceType])
            {
                inDegree[dependentType]--;
                if (inDegree[dependentType] == 0)
                {
                    queue.Add(dependentType);
                }
            }
        }

        if (order.Count != _descriptors.Count)
        {
            var cycleTypes = _descriptors
                .Where(descriptor => inDegree[descriptor.ServiceType] > 0)
                .Select(descriptor => descriptor.ServiceType)
                .ToArray();

            FrameworkDiagnosticsEmitter.Emit(
                diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.services.dependency_cycle",
                "Service dependency cycle detected",
                "Service dependency cycle detected: " + string.Join(" -> ", cycleTypes.Select(FormatType)) + ".",
                blocksBoot: true,
                context: new Dictionary<string, string>
                {
                    ["cycle"] = string.Join(" -> ", cycleTypes.Select(FormatType))
                },
                actions:
                [
                    new FrameworkDiagnosticAction(
                        "Break dependency cycle",
                        "Move one dependency behind an event, optional service, or later extension boundary so Core can compute deterministic initialization order.",
                        command: null,
                        documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
                ]);

            throw new InvalidOperationException(
                "Service dependency cycle detected: " + string.Join(" -> ", cycleTypes.Select(FormatType)));
        }

        return order;
    }

    private void ReportMissingOptionalDependencies(
        IReadOnlyList<ServiceDescriptor> orderedDescriptors,
        IFrameworkDiagnostics diagnostics)
    {
        var registeredTypes = _services.Keys.ToHashSet();
        foreach (var descriptor in orderedDescriptors)
        {
            foreach (var dependency in descriptor.OptionalServices.Distinct().Where(dependency => !registeredTypes.Contains(dependency)))
            {
                FrameworkDiagnosticsEmitter.Emit(
                    diagnostics,
                    FrameworkDiagnosticSeverity.Warning,
                    "gf.services.missing_optional",
                    "Optional service dependency is missing",
                    $"Service {FormatType(descriptor.ServiceType)} declared optional service {FormatType(dependency)}, but it is not registered.",
                    blocksBoot: false,
                    context: new Dictionary<string, string>
                    {
                        ["service_type"] = FormatType(descriptor.ServiceType),
                        ["implementation_type"] = FormatType(descriptor.ImplementationType),
                        ["dependency_type"] = FormatType(dependency)
                    },
                    actions:
                    [
                        new FrameworkDiagnosticAction(
                            "Install or ignore optional service",
                            "Install the optional adapter when the feature is needed, or keep the Core-only fallback when the feature is intentionally absent.",
                            command: null,
                            documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
                    ]);
            }
        }
    }

    private async Task ShutdownReadyServicesAsync(
        IFrameworkDiagnostics diagnostics,
        CancellationToken cancellationToken,
        bool isRollback)
    {
        var shutdownOrder = _successfulInitializationOrder
            .AsEnumerable()
            .Reverse()
            .ToArray();

        foreach (var serviceType in shutdownOrder)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var descriptor = GetDescriptor(serviceType);
            if (descriptor.State != ServiceLifecycleState.Ready)
            {
                _successfulInitializationOrder.Remove(serviceType);
                continue;
            }

            SetState(serviceType, ServiceLifecycleState.ShuttingDown);

            try
            {
                if (_services[serviceType] is IFrameworkService lifecycleService)
                {
                    await lifecycleService.ShutdownAsync(cancellationToken);
                }

                SetState(serviceType, ServiceLifecycleState.ShutDown);
                _successfulInitializationOrder.Remove(serviceType);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                SetState(serviceType, ServiceLifecycleState.Ready);
                throw;
            }
            catch (Exception ex)
            {
                SetState(serviceType, ServiceLifecycleState.Failed);
                ReportShutdownFailure(diagnostics, descriptor, ex, isRollback);
                _successfulInitializationOrder.Remove(serviceType);
            }
        }
    }

    private void ReportInitializationFailure(
        IFrameworkDiagnostics diagnostics,
        ServiceDescriptor descriptor,
        Exception ex)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            FrameworkDiagnosticSeverity.Error,
            "gf.services.initialization_failed",
            "Service initialization failed",
            $"Service initialization failed for {FormatServiceIdentity(descriptor)}; requiredForCoreBoot={descriptor.RequiredForCoreBoot}: {ex.GetType().Name}: {ex.Message}",
            blocksBoot: descriptor.RequiredForCoreBoot,
            context: new Dictionary<string, string>
            {
                ["service_type"] = FormatType(descriptor.ServiceType),
                ["implementation_type"] = FormatType(descriptor.ImplementationType),
                ["service_name"] = ServiceNameOf(descriptor),
                ["required_for_core_boot"] = descriptor.RequiredForCoreBoot.ToString(),
                ["required_services"] = string.Join(",", descriptor.RequiredServices.Select(FormatType)),
                ["optional_services"] = string.Join(",", descriptor.OptionalServices.Select(FormatType)),
                ["exception_type"] = ex.GetType().Name,
                ["exception_message"] = ex.Message
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Fix service initialization",
                    "Inspect the service constructor and InitializeAsync path, then rerun the targeted Core tests.",
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
            ]);
    }

    private void ReportShutdownFailure(
        IFrameworkDiagnostics diagnostics,
        ServiceDescriptor descriptor,
        Exception ex,
        bool isRollback)
    {
        var code = isRollback
            ? "gf.services.rollback_shutdown_failed"
            : "gf.services.shutdown_failed";
        var phase = isRollback ? "rollback shutdown" : "shutdown";

        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            FrameworkDiagnosticSeverity.Error,
            code,
            isRollback ? "Rollback service shutdown failed" : "Service shutdown failed",
            $"Service {phase} failed for {FormatServiceIdentity(descriptor)}: {ex.GetType().Name}: {ex.Message}",
            blocksBoot: isRollback,
            context: new Dictionary<string, string>
            {
                ["service_type"] = FormatType(descriptor.ServiceType),
                ["implementation_type"] = FormatType(descriptor.ImplementationType),
                ["service_name"] = ServiceNameOf(descriptor),
                ["phase"] = phase,
                ["exception_type"] = ex.GetType().Name,
                ["exception_message"] = ex.Message
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    isRollback ? "Fix rollback cleanup" : "Fix shutdown cleanup",
                    "Make service shutdown idempotent and ensure cleanup failures do not hide earlier lifecycle diagnostics.",
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
            ]);
    }

    private ServiceDescriptor GetDescriptor(Type serviceType)
    {
        return _descriptors.FirstOrDefault(descriptor => descriptor.ServiceType == serviceType)
            ?? throw new InvalidOperationException($"Service descriptor is missing: {serviceType.FullName}");
    }

    private void ReplaceRegisteredService(
        Type serviceType,
        object service,
        IFrameworkService? lifecycleService,
        ServiceRegistrationOptions registrationOptions)
    {
        var descriptorIndex = _descriptors.FindIndex(descriptor => descriptor.ServiceType == serviceType);
        if (descriptorIndex < 0)
        {
            throw new InvalidOperationException($"Service descriptor is missing: {serviceType.FullName}");
        }

        var existingDescriptor = _descriptors[descriptorIndex];
        EnsureReplacementAllowed(existingDescriptor, service.GetType(), registrationOptions);

        _services[serviceType] = service;
        _descriptors[descriptorIndex] = new ServiceDescriptor(
            serviceType,
            service.GetType(),
            existingDescriptor.ImplementationType,
            registrationOptions.Category,
            registrationOptions.RequiredForCoreBoot,
            registrationOptions.ReplaceableAdapterSlot,
            registrationOptions.EditorOnly,
            CopyDependencies(lifecycleService?.RequiredServices, nameof(IFrameworkService.RequiredServices)),
            CopyDependencies(lifecycleService?.OptionalServices, nameof(IFrameworkService.OptionalServices)),
            ServiceLifecycleState.Registered);
    }

    private void EnsureReplacementAllowed(
        ServiceDescriptor existingDescriptor,
        Type replacementImplementationType,
        ServiceRegistrationOptions registrationOptions)
    {
        if (_registrationSealed || existingDescriptor.State != ServiceLifecycleState.Registered)
        {
            throw new InvalidOperationException(
                $"Service replacement is blocked after initialization has begun: {FormatType(existingDescriptor.ServiceType)}.");
        }

        if (!existingDescriptor.ReplaceableAdapterSlot || !registrationOptions.ReplaceableAdapterSlot)
        {
            throw new InvalidOperationException(
                $"Service is already registered and is not approved for adapter replacement: {FormatType(existingDescriptor.ServiceType)}.");
        }

        if (existingDescriptor.RequiredForCoreBoot || registrationOptions.RequiredForCoreBoot)
        {
            throw new InvalidOperationException(
                $"Required Core boot services cannot be replaced: {FormatType(existingDescriptor.ServiceType)}.");
        }

        if (existingDescriptor.EditorOnly != registrationOptions.EditorOnly)
        {
            throw new InvalidOperationException(
                $"Service replacement cannot cross editor/runtime ownership for {FormatType(existingDescriptor.ServiceType)}: " +
                $"{FormatType(existingDescriptor.ImplementationType)} -> {FormatType(replacementImplementationType)}.");
        }
    }

    private static void ReportDependencyInitializationFailure(
        IFrameworkDiagnostics diagnostics,
        ServiceDescriptor descriptor,
        ServiceDescriptor failedDependency)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            FrameworkDiagnosticSeverity.Error,
            "gf.services.dependency_initialization_failed",
            "Service dependency failed initialization",
            $"Service {FormatType(descriptor.ServiceType)} could not initialize because required service {FormatType(failedDependency.ServiceType)} is Failed.",
            blocksBoot: descriptor.RequiredForCoreBoot,
            context: new Dictionary<string, string>
            {
                ["service_type"] = FormatType(descriptor.ServiceType),
                ["dependency_type"] = FormatType(failedDependency.ServiceType)
            });
    }

    private void SetState(Type serviceType, ServiceLifecycleState state)
    {
        var index = _descriptors.FindIndex(descriptor => descriptor.ServiceType == serviceType);
        if (index < 0)
        {
            throw new InvalidOperationException($"Service descriptor is missing: {serviceType.FullName}");
        }

        _descriptors[index] = _descriptors[index] with { State = state };
    }

    private string FormatServiceIdentity(ServiceDescriptor descriptor)
    {
        var serviceName = ServiceNameOf(descriptor);

        return $"{serviceName} ({FormatType(descriptor.ServiceType)} -> {FormatType(descriptor.ImplementationType)})";
    }

    private string ServiceNameOf(ServiceDescriptor descriptor)
    {
        return _services.TryGetValue(descriptor.ServiceType, out var service) &&
            service is IFrameworkService lifecycleService
                ? lifecycleService.ServiceName
                : descriptor.ImplementationType.Name;
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }
}
