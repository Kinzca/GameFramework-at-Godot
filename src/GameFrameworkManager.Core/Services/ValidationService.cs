using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class ValidationService
{
    private readonly CoreAutoloadService _coreAutoloadService = new();

    public List<ValidationMessage> ValidateProject(string projectRoot, IEnumerable<AddonEntry> addons, LockFile lockFile)
    {
        var messages = new List<ValidationMessage>();
        var lockService = new LockFileService();

        foreach (var addon in addons)
        {
            var target = PathSafety.ResolveInside(projectRoot, addon.TargetPath);
            var installed = lockService.IsInstalled(lockFile, addon.Id);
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

            if (!addon.IsInstallable && !installed)
            {
                messages.Add(new ValidationMessage("Info", addon.Id, "Manual install source; use Open Docs or add a direct zip source later."));
            }

            foreach (var requirement in addon.ManualRequirements)
            {
                messages.Add(new ValidationMessage("Info", addon.Id, $"Manual requirement: {requirement}"));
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
