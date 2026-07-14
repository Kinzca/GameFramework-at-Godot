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

    /// <summary>
    /// Registers non-Core services during the extension-composition window after the Required Core dependency closure is Ready
    /// and before remaining services and startup procedures initialize.
    /// </summary>
    void RegisterStartupServices(IServiceRegistry services)
    {
        ArgumentNullException.ThrowIfNull(services);
    }

    /// <summary>Registers startup procedures through the Core Procedure contract.</summary>
    FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService);
}
