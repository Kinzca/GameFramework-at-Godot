using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class ValidationService
{
    private readonly CoreAutoloadService _coreAutoloadService = new();

    public List<ValidationMessage> ValidateProject(string projectRoot, IEnumerable<AddonEntry> addons, LockFile lockFile)
    {
        var messages = new List<ValidationMessage>();
        var lockService = new LockFileService();
        var addonList = addons.ToList();
        var addonsById = addonList.ToDictionary(addon => addon.Id, StringComparer.OrdinalIgnoreCase);
        var installedIds = new HashSet<string>(lockFile.Installed.Select(entry => entry.Id), StringComparer.OrdinalIgnoreCase);

        foreach (var addon in addonList)
        {
            var target = PathSafety.ResolveInside(projectRoot, addon.TargetPath);
            var installed = lockService.IsInstalled(lockFile, addon.Id);
            var builtin = addon.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase);
            if (installed && !Directory.Exists(target) && !File.Exists(target))
            {
                messages.Add(new ValidationMessage("Error", addon.Id, $"Lock marks addon installed, but target is missing: {addon.TargetPath}"));
            }

            if (addon.EnablePlugin)
            {
                var pluginCfg = Path.Combine(target, "plugin.cfg");
                if (installed && !File.Exists(pluginCfg))
                {
                    messages.Add(new ValidationMessage("Warning", addon.Id, $"Plugin is enabled in manifest, but plugin.cfg was not found under {addon.TargetPath}."));
                }
            }

            if ((installed || builtin) && Directory.Exists(target))
            {
                foreach (var requiredFile in addon.RequiredFiles)
                {
                    if (!File.Exists(PathSafety.ResolveInside(target, requiredFile)))
                    {
                        messages.Add(new ValidationMessage("Error", addon.Id, $"Required file is missing: {requiredFile}"));
                    }
                }
            }

            if (!addon.IsInstallable && !builtin && !installed)
            {
                messages.Add(new ValidationMessage("Info", addon.Id, "Manual install source; use Open Docs or add a direct zip source later."));
            }

            if (installed)
            {
                foreach (var dependencyId in addon.Dependencies)
                {
                    if (!addonsById.TryGetValue(dependencyId, out var dependency))
                    {
                        messages.Add(new ValidationMessage("Error", addon.Id, $"Dependency is missing from the manifest: {dependencyId}"));
                        continue;
                    }

                    var dependencyAvailable = installedIds.Contains(dependencyId) ||
                                              dependency.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase) &&
                                              Directory.Exists(PathSafety.ResolveInside(projectRoot, dependency.TargetPath));
                    if (!dependencyAvailable)
                    {
                        messages.Add(new ValidationMessage("Error", addon.Id, $"Installed package dependency is unavailable: {dependencyId}"));
                    }
                }
            }

            foreach (var requirement in addon.ManualRequirements)
            {
                messages.Add(new ValidationMessage("Info", addon.Id, $"Manual requirement: {requirement}"));
            }
        }

        var projectDefault = addonList.FirstOrDefault(addon => addon.Id.Equals("project_default", StringComparison.OrdinalIgnoreCase));
        if (projectDefault is not null &&
            ProjectGodotSettingsService.TryReadBool(projectRoot, "game_framework/project_default_enabled", out var enabled))
        {
            var installed = installedIds.Contains(projectDefault.Id) &&
                            Directory.Exists(PathSafety.ResolveInside(projectRoot, projectDefault.TargetPath));
            if (enabled && !installed)
            {
                messages.Add(new ValidationMessage("Error", projectDefault.Id,
                    "project_default_enabled is true, but the optional ProjectDefault package is not installed."));
            }
            else if (installed && !enabled)
            {
                messages.Add(new ValidationMessage("Warning", projectDefault.Id,
                    "ProjectDefault is installed but disabled; enable it to run the example flow."));
            }
        }

        messages.AddRange(_coreAutoloadService.ValidateProject(projectRoot));

        if (messages.Count == 0)
        {
            messages.Add(new ValidationMessage("Info", "project", "No validation issues were found."));
        }

        return messages;
    }
}
