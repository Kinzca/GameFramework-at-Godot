namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Reads generated GF-VERSION metadata from the local project tree for editor and test runs.
/// </summary>
public sealed class FileVersionBuildInfoSource : IVersionBuildInfoSource
{
    private const string ResourcePrefix = "res://";

    private readonly string _projectRootPath;

    /// <summary>Creates a file source for the default generated build-info artifact.</summary>
    public FileVersionBuildInfoSource(string projectRootPath, string sourcePath = VersionBuildInfoSchema.DefaultResourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        _projectRootPath = Path.GetFullPath(projectRootPath);
        SourcePath = sourcePath.Trim();
    }

    /// <inheritdoc />
    public string SourcePath { get; }

    /// <inheritdoc />
    public async Task<VersionBuildInfoSourceReadResult> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var filePath = ResolveFilePath();
        if (!File.Exists(filePath))
        {
            return VersionBuildInfoSourceReadResult.Missing(SourcePath);
        }

        try
        {
            var json = await File.ReadAllTextAsync(filePath, cancellationToken).ConfigureAwait(false);
            return VersionBuildInfoSourceReadResult.Success(SourcePath, json);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return VersionBuildInfoSourceReadResult.Failed(
                SourcePath,
                "gf.version.build_info.source_failed",
                $"Build metadata file read failed: {ex.GetType().Name}.");
        }
    }

    private string ResolveFilePath()
    {
        if (SourcePath.StartsWith(ResourcePrefix, StringComparison.Ordinal))
        {
            var relative = SourcePath[ResourcePrefix.Length..]
                .Replace('/', Path.DirectorySeparatorChar);
            return Path.Combine(_projectRootPath, relative);
        }

        return Path.IsPathRooted(SourcePath)
            ? SourcePath
            : Path.Combine(_projectRootPath, SourcePath.Replace('/', Path.DirectorySeparatorChar));
    }
}
