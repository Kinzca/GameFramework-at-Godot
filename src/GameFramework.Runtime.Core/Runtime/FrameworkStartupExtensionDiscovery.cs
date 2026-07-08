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
        return Discover(AppDomain.CurrentDomain.GetAssemblies());
    }

    /// <summary>Discovers startup extensions from explicit assemblies for tests and tooling.</summary>
    public static IReadOnlyList<IFrameworkStartupExtension> Discover(IEnumerable<Assembly> assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        return assemblies
            .Where(assembly => !assembly.IsDynamic)
            .SelectMany(LoadTypes)
            .Where(IsDiscoverableStartupExtension)
            .OrderBy(type => type.FullName, StringComparer.Ordinal)
            .Select(CreateStartupExtension)
            .ToArray();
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
