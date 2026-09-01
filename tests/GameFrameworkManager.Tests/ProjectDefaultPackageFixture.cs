internal sealed class ProjectDefaultPackageFixture : IDisposable
{
    public ProjectDefaultPackageFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "gf-project-default-package-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "packages",
            "project_default",
            "payload");
        CopyDirectory(source, Path.Combine(Root, "addons", "game_framework_project_default"));
    }

    public string Root { get; }

    public static string ResolveSourceResourcePath(string resourcePath)
    {
        const string installedPrefix = "res://addons/game_framework_project_default/";
        if (!resourcePath.StartsWith(installedPrefix, StringComparison.Ordinal))
        {
            return Path.Combine(
                TestRepository.FindRepositoryRoot(),
                resourcePath["res://".Length..].Replace('/', Path.DirectorySeparatorChar));
        }

        return Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "packages",
            "project_default",
            "payload",
            resourcePath[installedPrefix.Length..].Replace('/', Path.DirectorySeparatorChar));
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        foreach (var sourceFile in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var destinationFile = Path.Combine(destination, Path.GetRelativePath(source, sourceFile));
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            File.Copy(sourceFile, destinationFile);
        }
    }
}
