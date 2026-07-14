namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Declares startup-extension package ownership without constructing the extension.
/// Core-only discovery uses this metadata to reject outward packages before activation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class FrameworkStartupExtensionMetadataAttribute : Attribute
{
    /// <summary>Creates startup-extension metadata for the owning package category.</summary>
    public FrameworkStartupExtensionMetadataAttribute(FrameworkPackageCategory category)
    {
        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category));
        }

        Category = category;
    }

    /// <summary>Gets the package category declared before extension construction.</summary>
    public FrameworkPackageCategory Category { get; }
}
