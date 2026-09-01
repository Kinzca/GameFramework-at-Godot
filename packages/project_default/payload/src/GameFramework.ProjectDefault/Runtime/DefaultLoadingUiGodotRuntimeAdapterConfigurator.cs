using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default Godot adapter configurator for the native Loading UI surface.
/// </summary>
public sealed class DefaultLoadingUiGodotRuntimeAdapterConfigurator :
    IFrameworkStartupExtension,
    IFrameworkGodotRuntimeAdapterConfigurator
{
    private DefaultLoadingUiGodotRuntimeAdapterConfigurator()
    {
    }

    /// <summary>Creates the native Loading UI configurator for explicit fallback tests or tools.</summary>
    public static DefaultLoadingUiGodotRuntimeAdapterConfigurator CreateForNativeLoadingUi()
    {
        return new DefaultLoadingUiGodotRuntimeAdapterConfigurator();
    }

    /// <inheritdoc />
    public string ExtensionId => "gf-default-loading-ui-godot-adapter";

    /// <inheritdoc />
    public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        return FrameworkExtensionRegistrationResult.Success(
            ExtensionId,
            relatedIds: [GodotLoadingUiAdapter.DefaultLoadingUiKey],
            "Project Default Loading UI Godot adapter configurator registered.");
    }

    /// <inheritdoc />
    public void ConfigureGodotRuntimeAdapters(Node rootNode, FrameworkRootRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(rootNode);
        ArgumentNullException.ThrowIfNull(runtime);

        runtime.ConfigureRuntimeAdapters(
            uiService: new GodotLoadingUiAdapter(new GodotLoadingUiControlHost(rootNode)));
    }
}
