using GameFrameworkAtGodot.Core;

internal static class DownloadStagingPolicyTests
{
    public static void StagingPolicyAcceptsApprovedUserDownloadPaths()
    {
        var result = DownloadStagingPolicy.Validate(" user://game_framework/downloads/projectdefault/patch_catalog.bin ");
        var nested = DownloadStagingPolicy.Validate("user://game_framework/downloads/resource/v1/catalog.bytes");
        var backslash = DownloadStagingPolicy.Validate("user://game_framework/downloads\\resource\\v1\\catalog.bytes");

        TestAssert.True(result.Succeeded, "Approved user download staging path should pass.");
        TestAssert.Equal(DownloadStagingPolicyStatus.Valid, result.Status);
        TestAssert.Equal(DownloadStagingPathCategory.UserGameFrameworkDownloads, result.Category);
        TestAssert.Equal("user://game_framework/downloads/projectdefault/patch_catalog.bin", result.NormalizedPath);
        TestAssert.Equal("user://game_framework/downloads/resource/v1/catalog.bytes", nested.NormalizedPath);
        TestAssert.Equal("user://game_framework/downloads/resource/v1/catalog.bytes", backslash.NormalizedPath);
        TestAssert.True(result.ErrorCode is null, "Valid staging paths should not carry error codes.");
    }

    public static void StagingPolicyRejectsUnsafeDestinations()
    {
        var cases = new (string Path, DownloadStagingPolicyStatus Status, string Code)[]
        {
            ("", DownloadStagingPolicyStatus.Empty, "gf.network.download.staging_path.empty"),
            ("res://addons/game_framework/patch_catalog.bin", DownloadStagingPolicyStatus.UnsupportedScheme, "gf.network.download.staging_path.scheme"),
            ("file:///tmp/patch_catalog.bin", DownloadStagingPolicyStatus.AbsolutePath, "gf.network.download.staging_path.absolute"),
            ("/Users/chengyibo/private/patch_catalog.bin", DownloadStagingPolicyStatus.AbsolutePath, "gf.network.download.staging_path.absolute"),
            ("C:\\project\\patch_catalog.bin", DownloadStagingPolicyStatus.AbsolutePath, "gf.network.download.staging_path.absolute"),
            ("ccgs-data/production/patch_catalog.bin", DownloadStagingPolicyStatus.SourceTreePath, "gf.network.download.staging_path.source_tree"),
            ("src/GameFramework.Runtime.Core/Runtime/patch_catalog.bin", DownloadStagingPolicyStatus.SourceTreePath, "gf.network.download.staging_path.source_tree"),
            ("addons/game_framework/patch_catalog.bin", DownloadStagingPolicyStatus.SourceTreePath, "gf.network.download.staging_path.source_tree"),
            ("user://game_framework/downloads/.godot/imported/patch_catalog.bin", DownloadStagingPolicyStatus.SourceTreePath, "gf.network.download.staging_path.source_tree"),
            ("user://game_framework/downloads/ccgs-data/patch_catalog.bin", DownloadStagingPolicyStatus.SourceTreePath, "gf.network.download.staging_path.source_tree"),
            ("user://game_framework/downloads/../patch_catalog.bin", DownloadStagingPolicyStatus.PathTraversal, "gf.network.download.staging_path.traversal"),
            ("user://game_framework/downloads/projectdefault//patch_catalog.bin", DownloadStagingPolicyStatus.PathTraversal, "gf.network.download.staging_path.traversal"),
            ("user://game_framework/downloads_evil/patch_catalog.bin", DownloadStagingPolicyStatus.UnsupportedScheme, "gf.network.download.staging_path.scheme"),
            ("user://other/downloads/patch_catalog.bin", DownloadStagingPolicyStatus.UnsupportedScheme, "gf.network.download.staging_path.scheme")
        };

        foreach (var (path, expectedStatus, expectedCode) in cases)
        {
            var result = DownloadStagingPolicy.Validate(path);
            TestAssert.True(!result.Succeeded, $"{path} should be rejected.");
            TestAssert.Equal(expectedStatus, result.Status);
            TestAssert.Equal(DownloadStagingPathCategory.Invalid, result.Category);
            TestAssert.Equal(expectedCode, result.ErrorCode);
            TestAssert.True(result.NormalizedPath is null, "Rejected staging paths should not expose normalized output paths.");
            AssertDoesNotLeakLocalPath(result);
        }
    }

    public static void StagingPolicyDiagnosticsStayStableAndSanitized()
    {
        var absolute = DownloadStagingPolicy.Validate("/Users/chengyibo/private/token.patch");
        var remote = DownloadStagingPolicy.Validate("https://cdn.example.test/patch.patch");
        var traversal = DownloadStagingPolicy.Validate("user://game_framework/downloads/../token.patch");

        TestAssert.Equal("[redacted]", absolute.OriginalPath);
        TestAssert.Equal("[redacted]", remote.OriginalPath);
        TestAssert.Equal("[redacted]", traversal.OriginalPath);
        TestAssert.Equal("gf.network.download.staging_path.absolute", absolute.ErrorCode);
        TestAssert.Equal("gf.network.download.staging_path.scheme", remote.ErrorCode);
        TestAssert.Equal("gf.network.download.staging_path.traversal", traversal.ErrorCode);
    }

    private static void AssertDoesNotLeakLocalPath(DownloadStagingPolicyResult result)
    {
        var combined = string.Join("\n", result.OriginalPath, result.NormalizedPath ?? string.Empty, result.Message);
        TestAssert.True(!combined.Contains("/Users/chengyibo", StringComparison.Ordinal), "Staging diagnostics should not leak machine-local paths.");
        TestAssert.True(!combined.Contains("token", StringComparison.OrdinalIgnoreCase), "Staging diagnostics should not leak secret-like path fragments.");
    }
}
