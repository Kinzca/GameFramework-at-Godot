using GameFrameworkManager.Core.Models;
using System.Security.Cryptography;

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
        if (addon.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase))
        {
            var builtinTarget = PathSafety.ResolveInside(projectRoot, addon.TargetPath);
            if (!Directory.Exists(builtinTarget))
            {
                throw new DirectoryNotFoundException($"Built-in dependency {addon.Id} is missing: {addon.TargetPath}");
            }
            ValidatePreparedPayload(addon, builtinTarget);
            return new InstallResult(addon.Id, false, true,
                $"Built-in dependency {addon.Name} is available.", addon.TargetPath);
        }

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
            $"{PathSafety.SafeFileName(addon.Id)}-{PathSafety.SafeFileName(addon.Version)}{ResolveArchiveExtension(addon.SourceUrl)}");
        var stagingPath = Path.Combine(cacheRoot, "staging", PathSafety.SafeFileName(addon.Id));
        var transactionPath = Path.Combine(
            cacheRoot,
            "transactions",
            $"{PathSafety.SafeFileName(addon.Id)}-{Guid.NewGuid():N}");
        var preparedTargetPath = Path.Combine(transactionPath, "target");
        var targetPath = PathSafety.ResolveInside(projectRoot, addon.TargetPath);
        var projectSettingsSnapshot = addon.ProjectSettings.Count == 0
            ? null
            : ProjectGodotSettingsService.Capture(projectRoot);
        var lockFileSnapshot = File.Exists(lockPath) ? File.ReadAllText(lockPath) : null;

        if (IsCurrentInstall(addon, lockFile, targetPath))
        {
            return new InstallResult(
                addon.Id,
                Installed: false,
                Skipped: true,
                Message: $"{addon.Name} {addon.Version} is already installed.",
                TargetPath: addon.TargetPath);
        }

        if (Directory.Exists(stagingPath))
        {
            Directory.Delete(stagingPath, recursive: true);
        }

        try
        {
            if (addon.SourceKind.Equals("local_directory", StringComparison.OrdinalIgnoreCase))
            {
                var sourcePath = PathSafety.ResolveInside(projectRoot, addon.SourcePath);
                if (!Directory.Exists(sourcePath))
                {
                    throw new DirectoryNotFoundException($"Local package source was not found for {addon.Id}: {addon.SourcePath}");
                }

                CopyDirectory(sourcePath, stagingPath);
            }
            else
            {
                await _downloadService.DownloadAsync(addon.SourceUrl, downloadPath, cancellationToken);
                VerifyArchiveHash(downloadPath, addon);
                var extracted = _archiveService.ExtractArchive(downloadPath, stagingPath, addon.ArchiveSubdir);
                if (extracted == 0)
                {
                    throw new InvalidDataException($"Archive did not contain expected files for {addon.Id}.");
                }
            }

            CopyDirectory(stagingPath, preparedTargetPath);
            ValidatePreparedPayload(addon, preparedTargetPath);
            var replacement = ReplaceTarget(preparedTargetPath, targetPath);
            var lockSnapshot = CloneLockEntries(lockFile.Installed);
            try
            {
                _lockFileService.Upsert(lockFile, addon, CaptureOwnedFiles(targetPath));
                _lockFileService.Save(lockPath, lockFile);
                ProjectGodotSettingsService.Apply(projectRoot, addon.ProjectSettings);
                CommitReplacement(replacement);
            }
            catch
            {
                RollbackReplacement(replacement);
                RestoreLockSnapshot(lockFile, lockSnapshot, lockPath, lockFileSnapshot);
                if (projectSettingsSnapshot is not null)
                {
                    ProjectGodotSettingsService.Restore(projectRoot, projectSettingsSnapshot);
                }
                throw;
            }
        }
        finally
        {
            if (Directory.Exists(transactionPath))
            {
                Directory.Delete(transactionPath, recursive: true);
            }

            if (Directory.Exists(stagingPath))
            {
                Directory.Delete(stagingPath, recursive: true);
            }
        }

        return new InstallResult(
            addon.Id,
            Installed: true,
            Skipped: false,
            Message: $"Installed {addon.Name} to {addon.TargetPath}.",
            TargetPath: addon.TargetPath);
    }

    public UninstallResult Uninstall(
        string projectRoot,
        AddonEntry addon,
        LockFile lockFile,
        string lockPath)
    {
        var locked = lockFile.Installed.FirstOrDefault(entry =>
            entry.Id.Equals(addon.Id, StringComparison.OrdinalIgnoreCase));
        if (locked is null)
        {
            return new UninstallResult(addon.Id, false, true, 0, 0,
                $"{addon.Name} is not installed.", addon.TargetPath);
        }

        var dependent = lockFile.Installed.FirstOrDefault(entry =>
            entry.Dependencies.Contains(addon.Id, StringComparer.OrdinalIgnoreCase));
        if (dependent is not null)
        {
            throw new InvalidOperationException($"Cannot uninstall {addon.Id}; installed package {dependent.Id} depends on it.");
        }

        if (locked.OwnedFiles.Count == 0)
        {
            throw new InvalidOperationException($"Cannot safely uninstall legacy lock entry {addon.Id}; reinstall it to record file ownership first.");
        }

        var targetPath = PathSafety.ResolveInside(projectRoot, locked.TargetPath);
        var transactionPath = Path.Combine(
            projectRoot,
            ".godot",
            "gfg_cache",
            "transactions",
            $"uninstall-{PathSafety.SafeFileName(addon.Id)}-{Guid.NewGuid():N}");
        var removedFilesPath = Path.Combine(transactionPath, "removed");
        var projectSettingsSnapshot = addon.UninstallProjectSettings.Count == 0
            ? null
            : ProjectGodotSettingsService.Capture(projectRoot);
        var lockFileSnapshot = File.Exists(lockPath) ? File.ReadAllText(lockPath) : null;
        var lockSnapshot = CloneLockEntries(lockFile.Installed);
        var preservationPath = ResolvePreservationPath(projectRoot, addon.Id);
        var removed = 0;
        var preserved = 0;
        try
        {
            foreach (var owned in locked.OwnedFiles.OrderByDescending(entry => entry.Path.Length))
            {
                var filePath = PathSafety.ResolveInside(targetPath, owned.Path);
                if (!File.Exists(filePath))
                {
                    continue;
                }

                if (!ComputeSha256(filePath).Equals(owned.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var backupFile = PathSafety.ResolveInside(removedFilesPath, owned.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!);
                File.Move(filePath, backupFile);
                removed++;
            }

            preserved = MoveRemainingFilesToPreservation(targetPath, preservationPath);

            _lockFileService.Remove(lockFile, addon.Id);
            _lockFileService.Save(lockPath, lockFile);
            ProjectGodotSettingsService.Apply(projectRoot, addon.UninstallProjectSettings);
            PruneEmptyDirectories(targetPath);
        }
        catch
        {
            RestoreMovedFiles(preservationPath, targetPath);
            RestoreMovedFiles(removedFilesPath, targetPath);
            RestoreLockSnapshot(lockFile, lockSnapshot, lockPath, lockFileSnapshot);
            if (projectSettingsSnapshot is not null)
            {
                ProjectGodotSettingsService.Restore(projectRoot, projectSettingsSnapshot);
            }
            throw;
        }

        TryDeleteTransaction(transactionPath);

        return new UninstallResult(addon.Id, true, false, removed, preserved,
            preserved == 0
                ? $"Uninstalled {addon.Name}; removed {removed} owned files."
                : $"Uninstalled {addon.Name}; removed {removed} owned files and preserved {preserved} modified or user files at {Path.GetRelativePath(projectRoot, preservationPath).Replace('\\', '/')}.",
            addon.TargetPath,
            preserved == 0 ? "" : Path.GetRelativePath(projectRoot, preservationPath).Replace('\\', '/'));
    }

    /// <summary>从下载地址保留受支持的归档扩展名，供格式识别器使用。</summary>
    private static string ResolveArchiveExtension(string sourceUrl)
    {
        if (Uri.TryCreate(sourceUrl, UriKind.Absolute, out var uri))
        {
            var extension = Path.GetExtension(uri.AbsolutePath);
            if (extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".7z", StringComparison.OrdinalIgnoreCase))
            {
                return extension.ToLowerInvariant();
            }
        }

        return ".archive";
    }

    /// <summary>在解压前校验清单提供的 SHA-256，失败时不触碰现有安装目录。</summary>
    private static void VerifyArchiveHash(string archivePath, AddonEntry addon)
    {
        if (string.IsNullOrWhiteSpace(addon.Sha256))
        {
            return;
        }

        using var stream = File.OpenRead(archivePath);
        var actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        if (!actual.Equals(addon.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Archive SHA-256 mismatch for {addon.Id}.");
        }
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

        foreach (var requiredFile in addon.RequiredFiles)
        {
            var requiredPath = PathSafety.ResolveInside(preparedTargetPath, requiredFile);
            if (!File.Exists(requiredPath))
            {
                throw new InvalidDataException($"Expected required file '{requiredFile}' for {addon.Id}.");
            }
        }
    }

    /// <summary>仅在 Lock、来源、目标和必需文件全部一致时跳过重复安装。</summary>
    private static bool IsCurrentInstall(AddonEntry addon, LockFile lockFile, string targetPath)
    {
        var locked = lockFile.Installed.FirstOrDefault(entry =>
            entry.Id.Equals(addon.Id, StringComparison.OrdinalIgnoreCase));
        if (locked is null ||
            !locked.Version.Equals(addon.Version, StringComparison.Ordinal) ||
            !ResolveLockedSourceIdentity(locked).Equals(addon.SourceIdentity, StringComparison.Ordinal) ||
            !locked.TargetPath.Equals(addon.TargetPath, StringComparison.Ordinal) ||
            !Directory.Exists(targetPath))
        {
            return false;
        }

        try
        {
            ValidatePreparedPayload(addon, targetPath);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static string ResolveLockedSourceIdentity(LockEntry entry)
    {
        return entry.SourceKind.Equals("local_directory", StringComparison.OrdinalIgnoreCase)
            ? "local:" + entry.SourcePath.Replace('\\', '/')
            : entry.SourceUrl;
    }

    private static IReadOnlyList<OwnedFileEntry> CaptureOwnedFiles(string targetPath)
    {
        return Directory.EnumerateFiles(targetPath, "*", SearchOption.AllDirectories)
            .Select(path => new OwnedFileEntry
            {
                Path = Path.GetRelativePath(targetPath, path).Replace('\\', '/'),
                Sha256 = ComputeSha256(path)
            })
            .OrderBy(entry => entry.Path, StringComparer.Ordinal)
            .ToArray();
    }

    private static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static void PruneEmptyDirectories(string targetPath)
    {
        if (!Directory.Exists(targetPath))
        {
            return;
        }

        foreach (var directory in Directory.EnumerateDirectories(targetPath, "*", SearchOption.AllDirectories)
                     .OrderByDescending(path => path.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }

        if (!Directory.EnumerateFileSystemEntries(targetPath).Any())
        {
            Directory.Delete(targetPath);
        }
    }

    private static List<LockEntry> CloneLockEntries(IEnumerable<LockEntry> entries)
    {
        return entries.Select(entry => new LockEntry
        {
            Id = entry.Id,
            Name = entry.Name,
            Category = entry.Category,
            Version = entry.Version,
            SourceUrl = entry.SourceUrl,
            SourceKind = entry.SourceKind,
            SourcePath = entry.SourcePath,
            TargetPath = entry.TargetPath,
            Enabled = entry.Enabled,
            Dependencies = entry.Dependencies.ToList(),
            OwnedFiles = entry.OwnedFiles.Select(file => new OwnedFileEntry
            {
                Path = file.Path,
                Sha256 = file.Sha256
            }).ToList()
        }).ToList();
    }

    private static void RestoreLockSnapshot(
        LockFile lockFile,
        List<LockEntry> snapshot,
        string lockPath,
        string? lockFileSnapshot)
    {
        lockFile.Installed = snapshot;
        if (lockFileSnapshot is null)
        {
            if (File.Exists(lockPath))
            {
                File.Delete(lockPath);
            }
            return;
        }

        var tempPath = lockPath + ".gfg_restore_tmp";
        File.WriteAllText(tempPath, lockFileSnapshot);
        File.Move(tempPath, lockPath, overwrite: true);
    }

    private static void RestoreMovedFiles(string removedFilesPath, string targetPath)
    {
        if (!Directory.Exists(removedFilesPath))
        {
            return;
        }

        foreach (var backupFile in Directory.EnumerateFiles(removedFilesPath, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(removedFilesPath, backupFile);
            var restoredFile = PathSafety.ResolveInside(targetPath, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(restoredFile)!);
            File.Move(backupFile, restoredFile, overwrite: true);
        }
    }

    private static string ResolvePreservationPath(string projectRoot, string addonId)
    {
        var root = Path.Combine(projectRoot, ".godot", "gfg_preserved");
        var name = PathSafety.SafeFileName(addonId);
        var candidate = Path.Combine(root, name);
        for (var suffix = 2; Directory.Exists(candidate) || File.Exists(candidate); suffix++)
        {
            candidate = Path.Combine(root, name + "-" + suffix);
        }

        return candidate;
    }

    private static int MoveRemainingFilesToPreservation(string targetPath, string preservationPath)
    {
        if (!Directory.Exists(targetPath))
        {
            return 0;
        }

        var files = Directory.EnumerateFiles(targetPath, "*", SearchOption.AllDirectories).ToArray();
        foreach (var file in files)
        {
            var relativePath = Path.GetRelativePath(targetPath, file);
            var preservedFile = PathSafety.ResolveInside(preservationPath, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(preservedFile)!);
            File.Move(file, preservedFile);
        }

        return files.Length;
    }

    private static void TryDeleteTransaction(string transactionPath)
    {
        try
        {
            if (Directory.Exists(transactionPath))
            {
                Directory.Delete(transactionPath, recursive: true);
            }
        }
        catch (IOException)
        {
            // A valid uninstall must not be reported as failed only because cache cleanup was delayed.
        }
        catch (UnauthorizedAccessException)
        {
            // Antivirus or the editor can briefly hold cache files on Windows.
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

            MovePreparedTargetWithRetry(preparedTargetPath, targetPath);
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

    /// <summary>短暂重试 Windows 对新解压文件的占用，避免杀毒扫描造成瞬时替换失败。</summary>
    private static void MovePreparedTargetWithRetry(string preparedTargetPath, string targetPath)
    {
        const int MaxAttempts = 5;
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                Directory.Move(preparedTargetPath, targetPath);
                return;
            }
            catch (UnauthorizedAccessException) when (attempt < MaxAttempts && !Directory.Exists(targetPath))
            {
                Thread.Sleep(attempt * 100);
            }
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
