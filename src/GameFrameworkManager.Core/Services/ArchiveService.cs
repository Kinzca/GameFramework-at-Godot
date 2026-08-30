using SharpCompress.Archives;

namespace GameFrameworkManager.Core.Services;

public sealed class ArchiveService
{
    private const int MaxArchiveEntries = 100_000;
    private const long MaxExtractedBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>兼容现有调用，并使用统一的 ZIP/7z 安全解压实现。</summary>
    public int ExtractZip(string archivePath, string destinationPath, string archiveSubdir = "")
    {
        return ExtractArchive(archivePath, destinationPath, archiveSubdir);
    }

    /// <summary>解压受支持的归档，并限制路径、条目数和总解压体积。</summary>
    public int ExtractArchive(string archivePath, string destinationPath, string archiveSubdir = "")
    {
        Directory.CreateDirectory(destinationPath);
        var destinationRoot = Path.GetFullPath(destinationPath);
        var extractedFiles = 0;
        var scannedEntries = 0;
        long extractedBytes = 0;
        var normalizedSubdir = NormalizeZipPath(archiveSubdir).Trim('/');

        using var archive = ArchiveFactory.OpenArchive(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (++scannedEntries > MaxArchiveEntries)
            {
                throw new InvalidDataException($"Archive exceeds the {MaxArchiveEntries} entry safety limit.");
            }

            if (entry.IsDirectory)
            {
                continue;
            }

            var entryName = entry.Key ?? string.Empty;
            var relativePath = ResolveEntryRelativePath(entryName, normalizedSubdir);
            if (relativePath is null)
            {
                continue;
            }

            var fullPath = PathSafety.ResolveInside(destinationRoot, relativePath);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            using var input = entry.OpenEntryStream();
            using var output = File.Create(fullPath);
            extractedBytes = CopyEntryWithLimit(input, output, extractedBytes);
            extractedFiles++;
        }

        return extractedFiles;
    }

    /// <summary>复制单个归档条目，并以实际读取字节数执行解压体积限制。</summary>
    private static long CopyEntryWithLimit(Stream input, Stream output, long extractedBytes)
    {
        var buffer = new byte[81920];
        while (true)
        {
            var read = input.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                return extractedBytes;
            }

            extractedBytes += read;
            if (extractedBytes > MaxExtractedBytes)
            {
                throw new InvalidDataException($"Archive exceeds the {MaxExtractedBytes} byte extraction safety limit.");
            }

            output.Write(buffer, 0, read);
        }
    }

    /// <summary>把归档路径映射到目标目录内的安全相对路径。</summary>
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

    /// <summary>统一不同平台和归档格式使用的路径分隔符。</summary>
    private static string NormalizeZipPath(string value)
    {
        return value.Replace('\\', '/').TrimStart('/');
    }
}
