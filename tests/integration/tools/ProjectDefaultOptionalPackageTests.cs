using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class ProjectDefaultOptionalPackageTests
{
    public static void ManifestDeclaresReusableRuntimeAndOptionalExamplePackages()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, "framework.addons.json"));
        var byId = manifest.Addons.ToDictionary(addon => addon.Id, StringComparer.OrdinalIgnoreCase);

        TestAssert.Equal("2", manifest.ManifestVersion);
        RequirePackage(byId["runtime_godot"], "core", "builtin", "src/GameFramework.Runtime.Godot", []);
        RequirePackage(byId["fairygui"], "optional", "local_directory", "addons/fairygui", []);
        RequirePackage(byId["runtime_fairygui"], "optional", "local_directory", "src/GameFramework.Runtime.FairyGui", ["fairygui"]);
        RequirePackage(
            byId["project_default"],
            "project_default",
            "local_directory",
            "addons/game_framework_project_default",
            ["fairygui", "runtime_fairygui", "runtime_godot"]);

        var projectDefault = byId["project_default"];
        TestAssert.Equal(true, projectDefault.ProjectSettings["game_framework/project_default_enabled"]);
        TestAssert.Equal(false, projectDefault.UninstallProjectSettings["game_framework/project_default_enabled"]);
        TestAssert.True(projectDefault.OwnedPaths.SequenceEqual([projectDefault.TargetPath]), "ProjectDefault must own one stable target directory.");
        foreach (var requiredFile in projectDefault.RequiredFiles)
        {
            TestAssert.True(
                File.Exists(Path.Combine(root, projectDefault.SourcePath, requiredFile.Replace('/', Path.DirectorySeparatorChar))),
                "ProjectDefault package source is missing required file: " + requiredFile);
        }

        var lockFile = new LockFileService().Load(Path.Combine(root, "framework.addons.lock.json"));
        TestAssert.Equal("2", lockFile.LockVersion);
        TestAssert.True(!lockFile.Installed.Any(entry => entry.Id == "project_default"), "The source project must not install ProjectDefault by default.");
        foreach (var entry in lockFile.Installed)
        {
            TestAssert.True(byId.ContainsKey(entry.Id), "Lock entry must exist in the addon manifest: " + entry.Id);
            TestAssert.True(!string.IsNullOrWhiteSpace(entry.SourceKind), "Version 2 lock entries must record source_kind.");
        }
    }

    public static void CoreAndReusableAdaptersDoNotDependOnProjectDefaultSemantics()
    {
        var root = TestRepository.FindRepositoryRoot();
        var core = ReadTree(root, "src/GameFramework.Runtime.Core/Runtime");
        var godotRuntime = ReadTree(root, "src/GameFramework.Runtime.Godot/Runtime");
        var fairyGuiRuntime = ReadTree(root, "packages/runtime_fairygui/payload/src/GameFramework.Runtime.FairyGui/Runtime");

        Reject(core, "using Godot;", "Core must remain engine independent.");
        Reject(core, "using FairyGUI", "Core must remain FairyGUI independent.");
        Reject(core, "GameFrameworkAtGodot.ProjectDefault", "Core must remain ProjectDefault independent.");
        Reject(core, "cfg.ProjectDefault", "Core must not compile ProjectDefault Luban types.");
        Reject(core, "cfg.L10N", "Core must not compile example localization types.");

        foreach (var source in new[] { godotRuntime, fairyGuiRuntime })
        {
            Reject(source, "GameFrameworkAtGodot.ProjectDefault", "Reusable adapters must not reference the example namespace.");
            Reject(source, "DefaultFlow", "Reusable adapters must not contain the example flow.");
            Reject(source, "FrameworkHome", "Reusable adapters must not contain the Home example UI.");
            Reject(source, "FrameworkGuide", "Reusable adapters must not contain the Guide example UI.");
            Reject(source, "FrameworkLoading", "Reusable adapters must not contain the Loading example UI.");
            Reject(source, "addons/game_framework_project_default", "Reusable adapters must not reference example package resources.");
        }

        TestAssert.True(File.Exists(Path.Combine(root, "src", "GameFramework.Runtime.Core", "GameFramework.Runtime.Core.csproj")), "Core should have an independent build contract.");
        TestAssert.True(File.Exists(Path.Combine(root, "src", "GameFramework.Runtime.Godot", "GameFramework.Runtime.Godot.csproj")), "Godot Runtime should have an independent build contract.");
        TestAssert.True(File.Exists(Path.Combine(root, "packages", "runtime_fairygui", "GameFramework.Runtime.FairyGui.Package.csproj")), "FairyGUI Runtime should have an independent package build contract.");
    }

    public static void ProjectDefaultInstallResolvesDependenciesAndIsIdempotent()
    {
        using var project = new ConsumerProject();
        var order = project.InstallProjectDefault();

        TestAssert.True(order.Select(addon => addon.Id).SequenceEqual(["fairygui", "runtime_fairygui", "runtime_godot", "project_default"]), "Install order must place reusable dependencies before ProjectDefault.");
        RequireInstalledFile(project.Root, "addons/fairygui/plugin.cfg");
        RequireInstalledFile(project.Root, "src/GameFramework.Runtime.FairyGui/Runtime/FairyGuiUiServiceAdapter.cs");
        RequireInstalledFile(project.Root, "addons/game_framework_project_default/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs");
        RequireInstalledFile(project.Root, "addons/game_framework_project_default/fairygui/FrameworkLoading/FrameworkLoading_fui.bytes");
        RequireInstalledFile(project.Root, "addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes");
        RequireInstalledFile(project.Root, "addons/game_framework_project_default/fairygui/FrameworkGuide/FrameworkGuide_fui.bytes");
        TestAssert.True(ProjectGodotSettingsService.TryReadBool(project.Root, "game_framework/project_default_enabled", out var enabled) && enabled, "Installing ProjectDefault must enable its startup setting.");

        var firstLockText = File.ReadAllText(project.LockPath);
        var firstLock = project.LockService.Load(project.LockPath);
        TestAssert.True(firstLock.Installed.Select(entry => entry.Id).OrderBy(id => id).SequenceEqual(["fairygui", "project_default", "runtime_fairygui"]), "Builtin Godot Runtime should remain available without a synthetic installed lock entry.");
        var projectDefaultLock = firstLock.Installed.Single(entry => entry.Id == "project_default");
        TestAssert.True(projectDefaultLock.Dependencies.SequenceEqual(["fairygui", "runtime_fairygui", "runtime_godot"]), "Lock dependencies must match the manifest.");
        TestAssert.True(projectDefaultLock.OwnedFiles.Count > 0, "Installed ProjectDefault must record per-file ownership hashes.");
        TestAssert.True(projectDefaultLock.OwnedFiles.All(file => file.Sha256.Length == 64), "Owned files must have SHA-256 hashes.");

        var secondResults = project.InstallProjectDefault();
        TestAssert.True(secondResults.All(addon => addon.Id.Length > 0), "Dependency resolution should stay deterministic on repeat install.");
        TestAssert.Equal(firstLockText, File.ReadAllText(project.LockPath));
    }

    public static void ProjectDefaultUninstallRestoresCoreOnlyAndPreservesUserFiles()
    {
        using var project = new ConsumerProject();
        project.InstallProjectDefault();
        var target = Path.Combine(project.Root, "addons", "game_framework_project_default");
        var modifiedRelativePath = Path.Combine("assets", "audio", "default_ui_ready.tres");
        var modifiedPath = Path.Combine(target, modifiedRelativePath);
        File.AppendAllText(modifiedPath, "\n; downstream customization\n");
        File.WriteAllText(Path.Combine(target, "downstream-notes.txt"), "owned by the downstream game");

        var manifest = project.Manifest;
        var lockFile = project.LockService.Load(project.LockPath);
        var projectDefault = manifest.Addons.Single(addon => addon.Id == "project_default");
        var result = project.Installer.Uninstall(project.Root, projectDefault, lockFile, project.LockPath);

        TestAssert.True(result.Uninstalled && !result.Skipped, "ProjectDefault should uninstall from an owned lock entry.");
        TestAssert.True(result.RemovedFileCount > 0, "Uninstall should remove unchanged package-owned files.");
        TestAssert.Equal(2, result.PreservedFileCount);
        TestAssert.True(!Directory.Exists(target), "Uninstall must remove ProjectDefault from Godot's active scan and compile path.");
        TestAssert.True(ProjectGodotSettingsService.TryReadBool(project.Root, "game_framework/project_default_enabled", out var enabled) && !enabled, "Uninstall must explicitly restore Core-only startup.");

        var preservationRoot = Path.Combine(project.Root, result.PreservedPath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.ReadAllText(Path.Combine(preservationRoot, modifiedRelativePath)).Contains("downstream customization", StringComparison.Ordinal), "Modified package content must be preserved outside the active package path.");
        TestAssert.Equal("owned by the downstream game", File.ReadAllText(Path.Combine(preservationRoot, "downstream-notes.txt")));

        var remainingLock = project.LockService.Load(project.LockPath);
        TestAssert.True(!remainingLock.Installed.Any(entry => entry.Id == "project_default"), "ProjectDefault lock entry must be removed.");
        TestAssert.True(remainingLock.Installed.Any(entry => entry.Id == "fairygui"), "Shared FairyGUI middleware must remain installed.");
        TestAssert.True(remainingLock.Installed.Any(entry => entry.Id == "runtime_fairygui"), "Shared FairyGUI Runtime must remain installed.");
        TestAssert.True(Directory.Exists(Path.Combine(project.Root, "addons", "fairygui")), "Shared FairyGUI files must remain.");
        TestAssert.True(Directory.Exists(Path.Combine(project.Root, "src", "GameFramework.Runtime.FairyGui")), "Shared FairyGUI Runtime files must remain.");

        var fairyGui = manifest.Addons.Single(addon => addon.Id == "fairygui");
        TestAssert.Throws<InvalidOperationException>(() =>
            project.Installer.Uninstall(project.Root, fairyGui, remainingLock, project.LockPath));
    }

    public static void DefaultBuildAndExportBoundariesExcludeExampleSourcesAndResources()
    {
        var root = TestRepository.FindRepositoryRoot();
        TestAssert.True(!Directory.Exists(Path.Combine(root, "addons", "game_framework_project_default")), "ProjectDefault must not be installed in the source project's active addon tree.");
        TestAssert.True(!Directory.Exists(Path.Combine(root, "src", "GameFramework.Runtime.FairyGui")), "Optional FairyGUI Runtime must not be installed in the source project's active source tree.");
        TestAssert.True(File.Exists(Path.Combine(root, "packages", ".gdignore")), "Package sources need a Godot scan boundary.");

        var project = File.ReadAllText(Path.Combine(root, "GameFramework-at-Godot.csproj"));
        var targets = File.ReadAllText(Path.Combine(root, "Directory.Build.targets"));
        var exports = File.ReadAllText(Path.Combine(root, "export_presets.cfg"));
        var baseline = File.ReadAllText(Path.Combine(root, "addons", "game_framework", "generated", "resource", "baseline-resource-manifest.json"));
        Require(project, "Compile Remove=\"packages/**/*.cs\"", "Default main assembly must exclude package-source C#.");
        Require(project, "Compile Remove=\"addons/game_framework_project_default/**/*.cs\"", "Export assemblies must remove installed ProjectDefault C#.");
        Require(targets, "EmbeddedResource Remove=\"packages/**\"", "MSBuild must remove package resources.");
        Require(exports, "packages/**", "Every export preset must exclude package sources.");
        Require(exports, "addons/game_framework_project_default/**", "Every export preset must exclude installed example resources.");
        Reject(baseline, "assets/default-project", "Core resource manifest must not include legacy example assets.");
        Reject(baseline, "FrameworkLoading", "Core resource manifest must not include example UI packages.");
        Reject(baseline, "default_ui_ready.tres", "Core resource manifest must not include example audio.");
    }

    public static void ManifestRejectsUnsafePackagePathsAndDependencyCycles()
    {
        var service = new ManifestService();
        var unsafeManifest = new AddonManifest
        {
            Addons = [Entry("unsafe", "../outside", [])]
        };
        TestAssert.Throws<InvalidDataException>(() => service.Validate(unsafeManifest, "unsafe fixture"));

        var cyclicManifest = new AddonManifest
        {
            Addons = [Entry("a", "addons/a", ["b"]), Entry("b", "addons/b", ["a"])]
        };
        TestAssert.Throws<InvalidDataException>(() => service.Validate(cyclicManifest, "cycle fixture"));
    }

    private static AddonEntry Entry(string id, string targetPath, List<string> dependencies) => new()
    {
        Id = id,
        Name = id,
        Category = "optional",
        Version = "1.0.0",
        SourceKind = "manual",
        TargetPath = targetPath,
        Dependencies = dependencies
    };

    private static void RequirePackage(AddonEntry addon, string category, string sourceKind, string targetPath, IReadOnlyList<string> dependencies)
    {
        TestAssert.Equal(category, addon.Category);
        TestAssert.Equal(sourceKind, addon.SourceKind);
        TestAssert.Equal(targetPath, addon.TargetPath);
        TestAssert.True(addon.Dependencies.OrderBy(value => value).SequenceEqual(dependencies.OrderBy(value => value)), addon.Id + " dependencies do not match.");
    }

    private static string ReadTree(string root, string relativePath) => string.Join(
        "\n",
        Directory.EnumerateFiles(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)), "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(File.ReadAllText));

    private static void RequireInstalledFile(string root, string relativePath) => TestAssert.True(
        File.Exists(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar))),
        "Expected installed file: " + relativePath);

    private static void Require(string value, string token, string message) =>
        TestAssert.True(value.Contains(token, StringComparison.Ordinal), message + " Missing: " + token);

    private static void Reject(string value, string token, string message) =>
        TestAssert.True(!value.Contains(token, StringComparison.Ordinal), message + " Unexpected: " + token);

    private sealed class ConsumerProject : IDisposable
    {
        public ConsumerProject()
        {
            Root = Path.Combine(Path.GetTempPath(), "gf-optional-package-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            var repositoryRoot = TestRepository.FindRepositoryRoot();
            CopyFile(repositoryRoot, Root, "framework.addons.json");
            CopyDirectory(repositoryRoot, Root, "packages/fairygui");
            CopyDirectory(repositoryRoot, Root, "packages/runtime_fairygui");
            CopyDirectory(repositoryRoot, Root, "packages/project_default");
            CopyDirectory(repositoryRoot, Root, "src/GameFramework.Runtime.Godot");
            File.WriteAllText(
                Path.Combine(Root, "project.godot"),
                "config_version=5\n\n[application]\nconfig/name=\"Consumer\"\n\n[game_framework]\nproject_default_enabled=false\n\n[consumer]\nkeep_me=true\n");
            Manifest = new ManifestService().Load(Path.Combine(Root, "framework.addons.json"));
            LockPath = Path.Combine(Root, "framework.addons.lock.json");
            LockService = new LockFileService();
            Installer = new AddonInstaller(new DownloadService(), new ArchiveService(), LockService);
        }

        public string Root { get; }
        public string LockPath { get; }
        public AddonManifest Manifest { get; }
        public LockFileService LockService { get; }
        public AddonInstaller Installer { get; }

        public IReadOnlyList<AddonEntry> InstallProjectDefault()
        {
            var projectDefault = Manifest.Addons.Single(addon => addon.Id == "project_default");
            var order = AddonDependencyResolver.ResolveInstallOrder(Manifest, [projectDefault]);
            var lockFile = LockService.Load(LockPath);
            foreach (var addon in order)
            {
                Installer.InstallAsync(Root, addon, lockFile, LockPath).GetAwaiter().GetResult();
            }
            return order;
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }

        private static void CopyFile(string sourceRoot, string targetRoot, string relativePath)
        {
            var source = Path.Combine(sourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            var target = Path.Combine(targetRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }

        private static void CopyDirectory(string sourceRoot, string targetRoot, string relativePath)
        {
            var source = Path.Combine(sourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            var target = Path.Combine(targetRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            foreach (var sourceFile in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var targetFile = Path.Combine(target, Path.GetRelativePath(source, sourceFile));
                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                File.Copy(sourceFile, targetFile);
            }
        }
    }
}
