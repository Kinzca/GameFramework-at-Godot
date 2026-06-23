using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class LockFileService
{
    public LockFile Load(string lockPath)
    {
        if (!File.Exists(lockPath))
        {
            return new LockFile();
        }

        var json = File.ReadAllText(lockPath);
        return JsonSerializer.Deserialize<LockFile>(json, JsonOptions.Read) ?? new LockFile();
    }

    public void Save(string lockPath, LockFile lockFile)
    {
        lockFile.Installed = lockFile.Installed
            .OrderBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var json = JsonSerializer.Serialize(lockFile, JsonOptions.Write) + Environment.NewLine;
        File.WriteAllText(lockPath, json);
    }

    public bool IsInstalled(LockFile lockFile, string id)
    {
        return lockFile.Installed.Any(entry => entry.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }

    public void Upsert(LockFile lockFile, AddonEntry addon)
    {
        lockFile.Installed.RemoveAll(entry => entry.Id.Equals(addon.Id, StringComparison.OrdinalIgnoreCase));
        lockFile.Installed.Add(new LockEntry
        {
            Id = addon.Id,
            Name = addon.Name,
            Category = addon.Category,
            Version = addon.Version,
            SourceUrl = addon.SourceUrl,
            TargetPath = addon.TargetPath,
            Enabled = addon.EnablePlugin
        });
    }
}
