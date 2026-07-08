namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines registration metadata used by the service registry and package-boundary validation.
/// </summary>
public sealed record ServiceRegistrationOptions
{
    /// <summary>Gets the default metadata for a non-required Core service.</summary>
    public static ServiceRegistrationOptions Default { get; } = new(FrameworkPackageCategory.Core, requiredForCoreBoot: false);

    /// <summary>Creates service registration metadata.</summary>
    public ServiceRegistrationOptions(
        FrameworkPackageCategory category,
        bool requiredForCoreBoot,
        bool replaceableAdapterSlot = false,
        bool editorOnly = false)
    {
        Category = category;
        RequiredForCoreBoot = requiredForCoreBoot;
        ReplaceableAdapterSlot = replaceableAdapterSlot;
        EditorOnly = editorOnly;
    }

    /// <summary>Gets the package category that owns the service implementation.</summary>
    public FrameworkPackageCategory Category { get; init; }

    /// <summary>Gets whether this service must be ready before Core boot can succeed.</summary>
    public bool RequiredForCoreBoot { get; init; }

    /// <summary>Gets whether this contract is an explicitly replaceable adapter slot.</summary>
    public bool ReplaceableAdapterSlot { get; init; }

    /// <summary>Gets whether this registration is editor-only and must not be required for runtime Core boot.</summary>
    public bool EditorOnly { get; init; }
}
