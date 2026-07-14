using GameFrameworkAtGodot.Core;

/// <summary>Test-only Project Default extension that records constructor activation.</summary>
[FrameworkStartupExtensionMetadata(FrameworkPackageCategory.ProjectDefault)]
public sealed class ProjectDefaultConstructionProbeExtension : IFrameworkStartupExtension
{
    /// <summary>Creates the probe and records that discovery activated it.</summary>
    public ProjectDefaultConstructionProbeExtension()
    {
        ConstructionCount++;
    }

    /// <summary>Gets the number of constructor activations in the current test process.</summary>
    public static int ConstructionCount { get; private set; }

    /// <summary>Resets the constructor activation counter.</summary>
    public static void Reset() => ConstructionCount = 0;

    /// <inheritdoc />
    public string ExtensionId => "test.project_default.construction_probe";

    /// <inheritdoc />
    public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        return FrameworkExtensionRegistrationResult.Success(
            ExtensionId,
            relatedIds: [],
            "Construction probe extension registered.");
    }
}
