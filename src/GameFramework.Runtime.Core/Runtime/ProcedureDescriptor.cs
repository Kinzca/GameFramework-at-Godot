namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable descriptor snapshot for one registered Procedure.
/// </summary>
public sealed record ProcedureDescriptor
{
    /// <summary>Creates a Procedure descriptor.</summary>
    public ProcedureDescriptor(
        string procedureId,
        FrameworkPackageCategory category,
        bool requiredForCoreBoot,
        IReadOnlyList<Type> requiredServices,
        IReadOnlyList<Type> optionalServices)
        : this(
            procedureId,
            typeof(IProcedure),
            category,
            requiredForCoreBoot,
            requiredServices,
            optionalServices)
    {
    }

    /// <summary>Creates a Procedure descriptor with explicit implementation metadata.</summary>
    public ProcedureDescriptor(
        string procedureId,
        Type implementationType,
        FrameworkPackageCategory category,
        bool requiredForCoreBoot,
        IReadOnlyList<Type> requiredServices,
        IReadOnlyList<Type> optionalServices)
    {
        ProcedureId = RequireProcedureId(procedureId);
        ImplementationType = implementationType ?? throw new ArgumentNullException(nameof(implementationType));
        if (!typeof(IProcedure).IsAssignableFrom(ImplementationType))
        {
            throw new ArgumentException(
                "Procedure implementation type must implement IProcedure.",
                nameof(implementationType));
        }

        Category = category;
        RequiredForCoreBoot = requiredForCoreBoot;
        RequiredServices = CopyServiceTypes(requiredServices, nameof(requiredServices));
        OptionalServices = CopyServiceTypes(optionalServices, nameof(optionalServices));
    }

    /// <summary>Gets the stable procedure id.</summary>
    public string ProcedureId { get; }

    /// <summary>Gets the concrete Procedure implementation type captured for diagnostics.</summary>
    public Type ImplementationType { get; }

    /// <summary>Gets the package category that owns the Procedure implementation.</summary>
    public FrameworkPackageCategory Category { get; }

    /// <summary>Gets whether this Procedure is required before Core boot can succeed.</summary>
    public bool RequiredForCoreBoot { get; }

    /// <summary>Gets service contracts that must be registered before this Procedure can run.</summary>
    public IReadOnlyList<Type> RequiredServices { get; }

    /// <summary>Gets service contracts that can be used when present but do not block the Procedure.</summary>
    public IReadOnlyList<Type> OptionalServices { get; }

    internal static string RequireProcedureId(string procedureId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(procedureId);
        return procedureId;
    }

    private static IReadOnlyList<Type> CopyServiceTypes(IReadOnlyList<Type> serviceTypes, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(serviceTypes, parameterName);

        var copy = serviceTypes.ToArray();
        if (copy.Any(serviceType => serviceType is null))
        {
            throw new ArgumentException("Procedure service declarations must not contain null entries.", parameterName);
        }

        return Array.AsReadOnly(copy);
    }
}
