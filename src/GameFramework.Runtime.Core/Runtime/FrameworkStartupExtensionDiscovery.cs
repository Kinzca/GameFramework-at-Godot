using System.Reflection;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Discovers startup extensions that are compiled into the current Godot runtime assembly set.
/// </summary>
public static class FrameworkStartupExtensionDiscovery
{
    /// <summary>Discovers startup extensions from the current application domain.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> Discover()
    {
        return Discover(AppDomain.CurrentDomain.GetAssemblies(), typePredicate: null);
    }

    /// <summary>Discovers startup extensions accepted by a pre-construction type predicate.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> Discover(Func<Type, bool> typePredicate)
    {
        ArgumentNullException.ThrowIfNull(typePredicate);
        return Discover(AppDomain.CurrentDomain.GetAssemblies(), typePredicate);
    }

    /// <summary>Discovers startup extensions from explicit assemblies for tests and tooling.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> Discover(IEnumerable<Assembly> assemblies)
    {
        return Discover(assemblies, typePredicate: null);
    }

    /// <summary>Discovers startup extensions from explicit assemblies after applying a pre-construction filter.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> Discover(
        IEnumerable<Assembly> assemblies,
        Func<Type, bool>? typePredicate)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        return assemblies
            .Where(assembly => !assembly.IsDynamic)
            .SelectMany(LoadTypes)
            .Where(IsDiscoverableStartupExtension)
            .Where(type => typePredicate?.Invoke(type) ?? true)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .Select(CreateStartupExtension)
            .ToArray();
    }

    /// <summary>Reads declared package ownership without activating the extension type.</summary>
    public static bool TryGetDeclaredCategory(Type extensionType, out FrameworkPackageCategory category)
    {
        ArgumentNullException.ThrowIfNull(extensionType);
        var metadata = extensionType.GetCustomAttribute<FrameworkStartupExtensionMetadataAttribute>(inherit: false);
        category = metadata?.Category ?? default;
        return metadata is not null;
    }

    private static IEnumerable<Type> LoadTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }

    private static bool IsDiscoverableStartupExtension(Type type)
    {
        return typeof(IFrameworkStartupExtension).IsAssignableFrom(type) &&
               type is { IsAbstract: false, IsInterface: false, IsPublic: true } &&
               type.GetConstructor(Type.EmptyTypes) is not null;
    }

    private static IFrameworkStartupExtension CreateStartupExtension(Type type)
    {
        return (IFrameworkStartupExtension)Activator.CreateInstance(type)!;
    }
}
