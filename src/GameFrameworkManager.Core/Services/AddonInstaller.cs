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
            await _downloadService.DownloadAsync(addon.SourceUrl, downloadPath, cancellationToken);
            VerifyArchiveHash(downloadPath, addon);
            var extracted = _archiveService.ExtractArchive(downloadPath, stagingPath, addon.ArchiveSubdir);
            if (extracted == 0)
            {
                throw new InvalidDataException($"Archive did not contain expected files for {addon.Id}.");
            }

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
            !locked.SourceUrl.Equals(addon.SourceUrl, StringComparison.Ordinal) ||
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
