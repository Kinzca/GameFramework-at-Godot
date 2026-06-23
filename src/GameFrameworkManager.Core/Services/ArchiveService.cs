using System.IO.Compression;

namespace GameFrameworkManager.Core.Services;

public sealed class ArchiveService
{
    public int ExtractZip(string archivePath, string destinationPath, string archiveSubdir = "")
    {
        Directory.CreateDirectory(destinationPath);
        var destinationRoot = Path.GetFullPath(destinationPath);
        var extractedFiles = 0;
        var normalizedSubdir = NormalizeZipPath(archiveSubdir).Trim('/');

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                continue;
            }

            var relativePath = ResolveEntryRelativePath(entry.FullName, normalizedSubdir);
            if (relativePath is null)
            {
                continue;
            }

            var fullPath = PathSafety.ResolveInside(destinationRoot, relativePath);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            entry.ExtractToFile(fullPath, overwrite: true);
            extractedFiles++;
        }

        return extractedFiles;
    }

    private static string? ResolveEntryRelativePath(string entryName, string archiveSubdir)
    {
        var normalized = NormalizeZipPath(entryName);

        if (normalized.Split('/').Any(segment => segment == ".."))
        {
            throw new InvalidDataException($"Archive entry contains unsafe path segment: {entryName}");
        }

        if (string.IsNullOrWhiteSpace(archiveSubdir))
        {
            var firstSlash = normalized.IndexOf('/');
            return firstSlash >= 0 ? normalized[(firstSlash + 1)..] : normalized;
        }

        var marker = "/" + archiveSubdir.Trim('/') + "/";
        var markerIndex = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            if (!normalized.StartsWith(archiveSubdir + "/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return normalized[(archiveSubdir.Length + 1)..];
        }

        return normalized[(markerIndex + marker.Length)..];
    }

    private static string NormalizeZipPath(string value)
    {
        return value.Replace('\\', '/').TrimStart('/');
    }
}
