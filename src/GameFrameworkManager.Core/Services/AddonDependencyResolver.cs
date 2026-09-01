using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public static class AddonDependencyResolver
{
    public static IReadOnlyList<AddonEntry> ResolveInstallOrder(
        AddonManifest manifest,
        IEnumerable<AddonEntry> requested)
    {
        var byId = manifest.Addons.ToDictionary(entry => entry.Id, StringComparer.OrdinalIgnoreCase);
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<AddonEntry>();

        foreach (var addon in requested.OrderBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase))
        {
            Visit(addon);
        }

        return result;

        void Visit(AddonEntry addon)
        {
            if (state.TryGetValue(addon.Id, out var current))
            {
                if (current == 1)
                {
                    throw new InvalidDataException("Addon dependency cycle detected at " + addon.Id + ".");
                }
                return;
            }

            state[addon.Id] = 1;
            foreach (var dependencyId in addon.Dependencies.OrderBy(value => value, StringComparer.OrdinalIgnoreCase))
            {
                if (!byId.TryGetValue(dependencyId, out var dependency))
                {
                    throw new InvalidDataException($"Addon dependency '{dependencyId}' for {addon.Id} was not found.");
                }
                if (!dependency.IsInstallable &&
                    !dependency.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Addon dependency '{dependencyId}' for {addon.Id} is not one-click installable.");
                }
                Visit(dependency);
            }

            state[addon.Id] = 2;
            result.Add(addon);
        }
    }
}
