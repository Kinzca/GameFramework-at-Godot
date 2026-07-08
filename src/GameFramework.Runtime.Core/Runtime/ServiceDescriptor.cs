namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable descriptor snapshot for one registered service contract.
/// </summary>
public sealed record ServiceDescriptor
{
    /// <summary>Creates a service descriptor snapshot.</summary>
    public ServiceDescriptor(
        Type serviceType,
        Type implementationType,
        Type? replacedImplementationType,
        FrameworkPackageCategory category,
        bool requiredForCoreBoot,
        bool replaceableAdapterSlot,
        bool editorOnly,
        IReadOnlyList<Type> requiredServices,
        IReadOnlyList<Type> optionalServices,
        ServiceLifecycleState state)
    {
        ServiceType = serviceType ?? throw new ArgumentNullException(nameof(serviceType));
        ImplementationType = implementationType ?? throw new ArgumentNullException(nameof(implementationType));
        ReplacedImplementationType = replacedImplementationType;
        Category = category;
        RequiredForCoreBoot = requiredForCoreBoot;
        ReplaceableAdapterSlot = replaceableAdapterSlot;
        EditorOnly = editorOnly;
        RequiredServices = requiredServices ?? throw new ArgumentNullException(nameof(requiredServices));
        OptionalServices = optionalServices ?? throw new ArgumentNullException(nameof(optionalServices));
        State = state;
    }

    /// <summary>Gets the service contract type used for lookup.</summary>
    public Type ServiceType { get; init; }

    /// <summary>Gets the concrete implementation type registered for the contract.</summary>
    public Type ImplementationType { get; init; }

    /// <summary>Gets the previous implementation type when this descriptor was produced by approved adapter replacement.</summary>
    public Type? ReplacedImplementationType { get; init; }

    /// <summary>Gets the package category declared for the registration.</summary>
    public FrameworkPackageCategory Category { get; init; }

    /// <summary>Gets whether this service must be ready before Core boot can succeed.</summary>
    public bool RequiredForCoreBoot { get; init; }

    /// <summary>Gets whether this contract is an explicitly replaceable adapter slot.</summary>
    public bool ReplaceableAdapterSlot { get; init; }

    /// <summary>Gets whether this registration is editor-only and therefore unavailable as a Core boot requirement.</summary>
    public bool EditorOnly { get; init; }

    /// <summary>Gets required service contracts declared by the implementation.</summary>
    public IReadOnlyList<Type> RequiredServices { get; init; }

    /// <summary>Gets optional service contracts declared by the implementation.</summary>
    public IReadOnlyList<Type> OptionalServices { get; init; }

    /// <summary>Gets the lifecycle state captured for the service.</summary>
    public ServiceLifecycleState State { get; init; }
}
