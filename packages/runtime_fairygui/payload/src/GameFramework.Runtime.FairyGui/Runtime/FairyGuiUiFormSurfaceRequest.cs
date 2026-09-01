using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Plain Project Default request passed from the UIForm adapter to the concrete FairyGUI host.
/// </summary>
public sealed record FairyGuiUiFormSurfaceRequest
{
    /// <summary>Creates a UIForm host open request.</summary>
    public FairyGuiUiFormSurfaceRequest(
        UiHandle handle,
        FairyGuiUiFormDescriptor descriptor,
        object loadedPackageResource,
        string packageResourcePath,
        UiOpenOptions openOptions)
    {
        Handle = handle ?? throw new ArgumentNullException(nameof(handle));
        Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
        LoadedPackageResource = loadedPackageResource ?? throw new ArgumentNullException(nameof(loadedPackageResource));
        PackageResourcePath = ResourceCatalogEntry.RequireLocalProjectPath(packageResourcePath);
        OpenOptions = openOptions ?? throw new ArgumentNullException(nameof(openOptions));

        if (!string.Equals(handle.UiKey, descriptor.UiKey, StringComparison.Ordinal))
        {
            throw new ArgumentException("UIForm host request handle must match the descriptor UI key.", nameof(handle));
        }
    }

    /// <summary>Gets the framework UI handle for this open request.</summary>
    public UiHandle Handle { get; }

    /// <summary>Gets the adapter-local UIForm descriptor.</summary>
    public FairyGuiUiFormDescriptor Descriptor { get; }

    /// <summary>Gets the resource object loaded through GF-RESOURCE.</summary>
    public object LoadedPackageResource { get; }

    /// <summary>Gets the catalog-owned local path used to load the package bytes.</summary>
    public string PackageResourcePath { get; }

    /// <summary>Gets the framework open options.</summary>
    public UiOpenOptions OpenOptions { get; }

    /// <summary>Gets the normalized UI key.</summary>
    public string UiKey => Descriptor.UiKey;

    /// <summary>Gets the GF-RESOURCE package key.</summary>
    public string PackageResourceKey => Descriptor.PackageResourceKey;

    /// <summary>Gets the FairyGUI package name.</summary>
    public string PackageName => Descriptor.PackageName;

    /// <summary>Gets the FairyGUI component name.</summary>
    public string ComponentName => Descriptor.ComponentName;

    /// <summary>Gets the optional generated binding type name.</summary>
    public string? GeneratedBindingTypeName => Descriptor.GeneratedBindingTypeName;
}
