using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class AddonInstaller
{
    private readonly IDownloadService _downloadService;
    private readonly ArchiveService _archiveService;
    private readonly LockFileService _lockFileService;

    public AddonInstaller(
        IDownloadService downloadService,
        ArchiveService archiveService,
        LockFileService lockFileService)
    {
        _downloadService = downloadService;
        _archiveService = archiveService;
        _lockFileService = lockFileService;
    }

    public async Task<InstallResult> InstallAsync(
        string projectRoot,
        AddonEntry addon,
        LockFile lockFile,
        string lockPath,
        CancellationToken cancellationToken = default)
    {
        if (!addon.IsInstallable)
        {
            return new InstallResult(
                addon.Id,
                Installed: false,
                Skipped: true,
                Message: "Manual or unsupported source; no files were changed.",
                TargetPath: addon.TargetPath);
        }

        var cacheRoot = Path.Combine(projectRoot, ".godot", "gfg_cache");
        var downloadPath = Path.Combine(
            cacheRoot,
            "downloads",
            $"{PathSafety.SafeFileName(addon.Id)}-{PathSafety.SafeFileName(addon.Version)}.zip");
        var stagingPath = Path.Combine(cacheRoot, "staging", PathSafety.SafeFileName(addon.Id));
        var transactionPath = Path.Combine(
            cacheRoot,
            "transactions",
            $"{PathSafety.SafeFileName(addon.Id)}-{Guid.NewGuid():N}");
        var preparedTargetPath = Path.Combine(transactionPath, "target");
        var targetPath = PathSafety.ResolveInside(projectRoot, addon.TargetPath);

        if (Directory.Exists(stagingPath))
        {
            Directory.Delete(stagingPath, recursive: true);
        }

        await _downloadService.DownloadAsync(addon.SourceUrl, downloadPath, cancellationToken);
        var extracted = _archiveService.ExtractZip(downloadPath, stagingPath, addon.ArchiveSubdir);
        if (extracted == 0)
        {
            throw new InvalidDataException($"Archive did not contain expected files for {addon.Id}.");
        }

        try
        {
            CopyDirectory(stagingPath, preparedTargetPath);
            ValidatePreparedPayload(addon, preparedTargetPath);
            var replacement = ReplaceTarget(preparedTargetPath, targetPath);
            try
            {
                _lockFileService.Upsert(lockFile, addon);
                _lockFileService.Save(lockPath, lockFile);
                CommitReplacement(replacement);
            }
            catch
            {
                RollbackReplacement(replacement);
                throw;
            }
        }
        finally
        {
            if (Directory.Exists(transactionPath))
            {
                Directory.Delete(transactionPath, recursive: true);
            }
        }

        return new InstallResult(
            addon.Id,
            Installed: true,
            Skipped: false,
            Message: $"Installed {addon.Name} to {addon.TargetPath}.",
            TargetPath: addon.TargetPath);
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);

        foreach (var sourceFile in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, sourceFile);
            var destinationFile = Path.Combine(destinationDirectory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            File.Copy(sourceFile, destinationFile, overwrite: true);
        }
    }

    private static void ValidatePreparedPayload(AddonEntry addon, string preparedTargetPath)
    {
        if (addon.EnablePlugin && !File.Exists(Path.Combine(preparedTargetPath, "plugin.cfg")))
        {
            throw new InvalidDataException($"Expected plugin.cfg for enabled plugin {addon.Id}.");
        }
    }

    private static TargetReplacement ReplaceTarget(string preparedTargetPath, string targetPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        var backupPath = $"{targetPath}.gfg_backup_{Guid.NewGuid():N}";
        var targetMoved = false;

        try
        {
            if (Directory.Exists(targetPath))
            {
                Directory.Move(targetPath, backupPath);
                targetMoved = true;
            }
            else if (File.Exists(targetPath))
            {
                File.Move(targetPath, backupPath);
                targetMoved = true;
            }

            Directory.Move(preparedTargetPath, targetPath);
            return new TargetReplacement(targetPath, backupPath, targetMoved);
        }
        catch
        {
            if (targetMoved)
            {
                if (Directory.Exists(backupPath))
                {
                    Directory.Move(backupPath, targetPath);
                }
                else if (File.Exists(backupPath))
                {
                    File.Move(backupPath, targetPath);
                }
            }

            throw;
        }
    }

    private static void CommitReplacement(TargetReplacement replacement)
    {
        if (Directory.Exists(replacement.BackupPath))
        {
            Directory.Delete(replacement.BackupPath, recursive: true);
        }
        else if (File.Exists(replacement.BackupPath))
        {
            File.Delete(replacement.BackupPath);
        }
    }

    private static void RollbackReplacement(TargetReplacement replacement)
    {
        if (Directory.Exists(replacement.TargetPath))
        {
            Directory.Delete(replacement.TargetPath, recursive: true);
        }
        else if (File.Exists(replacement.TargetPath))
        {
            File.Delete(replacement.TargetPath);
        }

        if (!replacement.HadBackup)
        {
            return;
        }

        if (Directory.Exists(replacement.BackupPath))
        {
            Directory.Move(replacement.BackupPath, replacement.TargetPath);
        }
        else if (File.Exists(replacement.BackupPath))
        {
            File.Move(replacement.BackupPath, replacement.TargetPath);
        }
    }

    private sealed record TargetReplacement(string TargetPath, string BackupPath, bool HadBackup);
}
