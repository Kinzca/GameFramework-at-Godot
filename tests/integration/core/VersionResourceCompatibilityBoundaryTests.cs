using GameFrameworkAtGodot.Core;

internal static class VersionResourceCompatibilityBoundaryTests
{
    public static void ResourceManifestCompatibilityDoesNotTouchResourceNetworkOrPatchBoundaries()
    {
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(
            root,
            "src",
            "GameFramework.Runtime.Core",
            "Runtime",
            "VersionResourceManifestCompatibility.cs"));

        foreach (var forbidden in new[]
        {
            "ResourceService",
            "IResourceService",
            "LoadAsync",
            "ActivatePatch",
            "PatchCatalog",
            "ResourceLoader",
            "HttpClient",
            "System.Net",
            "FileAccess",
            "DirAccess",
            "ProjectSettings"
        })
        {
            TestAssert.True(
                !source.Contains(forbidden, StringComparison.Ordinal),
                "GF-VERSION resource manifest compatibility must stay a pure identity check and avoid: " + forbidden);
        }
    }

    public static void UnsafeManifestValuesAreRedactedFromCompatibilityIssues()
    {
        var result = VersionResourceManifestCompatibility.Check(
            Current(),
            new VersionResourceManifestInfo(
                "https://cdn.example.test/manifests/manifest.json",
                "1.2.3-app",
                "/Users/example/project/private/resources",
                "access_token",
                "config-20260706",
                "internal",
                "macos"));

        TestAssert.True(!result.Succeeded, "Unsafe manifest identity values should not pass compatibility.");
        TestAssert.True(result.Issues.Count >= 3, "Unsafe manifest identity should produce field-specific issues.");

        foreach (var issue in result.Issues)
        {
            foreach (var value in new[] { issue.FieldName, issue.ExpectedValue, issue.ActualValue })
            {
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                AssertSanitized(value);
            }
        }

        TestAssert.True(
            result.Issues.Select(issue => issue.ActualValue).Any(value => value == "[redacted]"),
            "At least one unsafe manifest value should be redacted.");
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("cdn.example", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("/Users/", StringComparison.Ordinal) &&
            !value.Contains("access_token", StringComparison.OrdinalIgnoreCase),
            "Compatibility issues should not expose raw paths, URLs, CDN hosts, or token-like values.");
    }

    private static FrameworkVersionInfo Current()
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            "1.2.3-app",
            "build-20260706",
            "config-20260706",
            "resources-20260706",
            "internal",
            "qa",
            "macos",
            VersionBuildMode.Qa);
    }
}
