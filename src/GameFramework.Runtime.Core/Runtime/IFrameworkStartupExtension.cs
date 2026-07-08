namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Registers non-Core startup procedures through Core contracts before Procedure startup.
/// </summary>
public interface IFrameworkStartupExtension
{
    /// <summary>Gets the stable startup extension id.</summary>
    string ExtensionId { get; }

    /// <summary>Gets the owning package category for diagnostics and boundary checks.</summary>
    FrameworkPackageCategory Category { get; }

    /// <summary>Registers non-Core services needed by startup procedures before service initialization.</summary>
    void RegisterStartupServices(IServiceRegistry services)
    {
        ArgumentNullException.ThrowIfNull(services);
    }

    /// <summary>Registers startup procedures through the Core Procedure contract.</summary>
    FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService);
}
