namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Validates download staging paths without performing file system writes.
/// </summary>
public static class DownloadStagingPolicy
{
    /// <summary>Approved user storage root for staged download candidates.</summary>
    public const string ApprovedRoot = "user://game_framework/downloads/";

    /// <summary>Validates a candidate staging path.</summary>
    public static DownloadStagingPolicyResult Validate(string? stagingPath)
    {
        if (string.IsNullOrWhiteSpace(stagingPath))
        {
            return Invalid(
                DownloadStagingPolicyStatus.Empty,
                string.Empty,
                "gf.network.download.staging_path.empty",
                "Download staging path is empty.");
        }

        var normalized = stagingPath.Trim().Replace('\\', '/');
        if (IsMachineLocalAbsolutePath(normalized))
        {
            return Invalid(
                DownloadStagingPolicyStatus.AbsolutePath,
                normalized,
                "gf.network.download.staging_path.absolute",
                "Download staging path cannot be a machine-local absolute path.");
        }

        if (normalized.StartsWith("res://", StringComparison.Ordinal) ||
            normalized.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
            (normalized.Contains("://", StringComparison.Ordinal) &&
                !normalized.StartsWith(ApprovedRoot, StringComparison.Ordinal)))
        {
            return Invalid(
                DownloadStagingPolicyStatus.UnsupportedScheme,
                normalized,
                "gf.network.download.staging_path.scheme",
                "Download staging path must use the approved user:// download root.");
        }

        if (!normalized.StartsWith(ApprovedRoot, StringComparison.Ordinal))
        {
            return Invalid(
                IsSourceTreePath(normalized) ? DownloadStagingPolicyStatus.SourceTreePath : DownloadStagingPolicyStatus.OutsideApprovedRoot,
                normalized,
                IsSourceTreePath(normalized)
                    ? "gf.network.download.staging_path.source_tree"
                    : "gf.network.download.staging_path.root",
                IsSourceTreePath(normalized)
                    ? "Download staging path cannot target source-tree folders."
                    : "Download staging path is outside the approved user download root.");
        }

        var relative = normalized[ApprovedRoot.Length..];
        var segments = relative.Split('/', StringSplitOptions.None);
        if (segments.Length == 0 || segments.Any(string.IsNullOrWhiteSpace))
        {
            return Invalid(
                DownloadStagingPolicyStatus.PathTraversal,
                normalized,
                "gf.network.download.staging_path.traversal",
                "Download staging path must not contain empty path segments.");
        }

        foreach (var segment in segments)
        {
            if (segment is "." or "..")
            {
                return Invalid(
                    DownloadStagingPolicyStatus.PathTraversal,
                    normalized,
                    "gf.network.download.staging_path.traversal",
                    "Download staging path must not contain path traversal segments.");
            }

            if (IsReservedSourceTreeSegment(segment))
            {
                return Invalid(
                    DownloadStagingPolicyStatus.SourceTreePath,
                    normalized,
                    "gf.network.download.staging_path.source_tree",
                    "Download staging path must not mirror source-tree folders.");
            }
        }

        return new DownloadStagingPolicyResult(
            DownloadStagingPolicyStatus.Valid,
            normalized,
            normalized,
            DownloadStagingPathCategory.UserGameFrameworkDownloads,
            errorCode: null,
            "Download staging path is under the approved user download root.");
    }

    private static DownloadStagingPolicyResult Invalid(
        DownloadStagingPolicyStatus status,
        string path,
        string errorCode,
        string message)
    {
        return new DownloadStagingPolicyResult(
            status,
            SanitizePath(path),
            normalizedPath: null,
            DownloadStagingPathCategory.Invalid,
            errorCode,
            message);
    }

    private static string SanitizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var normalized = path.Trim().Replace('\\', '/');
        return IsMachineLocalAbsolutePath(normalized) ||
            normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.Contains("/Users/", StringComparison.Ordinal) ||
            normalized.Contains("token", StringComparison.OrdinalIgnoreCase)
            ? "[redacted]"
            : normalized;
    }

    private static bool IsMachineLocalAbsolutePath(string path)
    {
        return path.StartsWith("/", StringComparison.Ordinal) ||
            path.StartsWith("~", StringComparison.Ordinal) ||
            IsWindowsAbsolutePath(path) ||
            path.StartsWith("file://", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWindowsAbsolutePath(string value)
    {
        return value.Length >= 3 &&
            char.IsLetter(value[0]) &&
            value[1] == ':' &&
            value[2] == '/';
    }

    private static bool IsSourceTreePath(string path)
    {
        var normalized = path.Trim().TrimStart('/').Replace('\\', '/');
        var firstSegment = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return firstSegment is not null && IsReservedSourceTreeSegment(firstSegment);
    }

    private static bool IsReservedSourceTreeSegment(string segment)
    {
        return segment.Equals(".godot", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("ccgs-data", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("src", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("addons", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("scenes", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("tests", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("Luban", StringComparison.OrdinalIgnoreCase);
    }
}
