using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotRuntimeSceneKeyWiringTests
{
    private static readonly string[] ForbiddenRuntimeSceneApiTokens =
    [
        "SceneTree",
        "ResourceLoader",
        "PackedScene",
        "ChangeSceneToFile",
        "ChangeSceneToPacked",
        "res://scenes/default"
    ];

    public static void DefaultSceneKeysResolveToMcpAuthoredSceneFiles()
    {
        var resolver = new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog());
        var loading = resolver.Resolve("scene.default.loading");
        var mainMenu = resolver.Resolve("scene.default.main_menu");

        AssertResolvedSceneFile(loading, "res://addons/game_framework_project_default/scenes/default/Loading.tscn");
        AssertResolvedSceneFile(mainMenu, "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn");
        AssertSceneFileContainsRootNode(loading, "Loading");
        AssertSceneFileContainsRootNode(mainMenu, "MainMenu");
    }

    public static void MainMenuAndLoadingSceneKeysStayInCatalogBoundary()
    {
        var catalog = ProjectDefaultRuntimeCatalog.CreateSceneCatalog();
        var loading = catalog.Entries.Single(entry => entry.SceneKey == "scene.default.loading");
        var mainMenu = catalog.Entries.Single(entry => entry.SceneKey == "scene.default.main_menu");

        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", loading.Path);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/MainMenu.tscn", mainMenu.Path);
        TestAssert.Equal(SceneCatalogEntry.PackedSceneExpectedType, loading.ExpectedType);
        TestAssert.Equal(SceneCatalogEntry.PackedSceneExpectedType, mainMenu.ExpectedType);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, mainMenu.SceneKey);
    }

    public static void ProcedureAndDefaultFlowRequestScenesByKeyOnly()
    {
        foreach (var path in ProcedureFacingRuntimeSources())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenRuntimeSceneApiTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{path} must request scenes by key through service contracts, not by direct runtime token {token}.");
            }
        }
    }

    public static void SceneRequestAndResolverPayloadsRemainPlainValues()
    {
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.SceneKey), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Status), typeof(SceneRequestStatus));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Message), typeof(string));
        TestAssert.True(typeof(SceneRequestResult).GetProperty("Path") is null, "SceneRequestResult must not expose catalog resource paths.");
        TestAssert.True(typeof(SceneRequestResult).GetProperty("PackedScene") is null, "SceneRequestResult must not expose PackedScene.");

        foreach (var type in PublicPayloadTypes())
        {
            AssertPublicApiAvoidsForbiddenTypes(type);
        }
    }

    public static void MissingCatalogSceneFileFailsWithKeyAndPath()
    {
        var missing = new SceneCatalogEntry(
            "scene.default.missing_file",
            "res://addons/game_framework_project_default/scenes/default/MissingForSceneKeyWiringTest.tscn");

        var ex = CaptureThrows<Exception>(() => AssertSceneFileExists(missing));

        TestAssert.True(
            ex.Message.Contains(missing.SceneKey, StringComparison.Ordinal) &&
            ex.Message.Contains(missing.Path, StringComparison.Ordinal),
            "Missing scene file failure should name the stable key and catalog path.");
    }

    public static void StoryOneMcpEvidenceReferencesSceneFiles()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-4-godot-runtime-scenes-mcp.md");
        var evidence = File.ReadAllText(evidencePath);

        TestAssert.True(evidence.Contains("BootScene.tscn", StringComparison.Ordinal), "MCP evidence should mention BootScene.");
        TestAssert.True(evidence.Contains("MainMenu.tscn", StringComparison.Ordinal), "MCP evidence should mention MainMenu.");
        TestAssert.True(evidence.Contains("Loading.tscn", StringComparison.Ordinal), "MCP evidence should mention Loading.");
        TestAssert.True(evidence.Contains("read_scene", StringComparison.Ordinal), "MCP evidence should record scene read outcomes.");
    }

    private static void AssertResolvedSceneFile(SceneKeyResolutionResult result, string expectedPath)
    {
        TestAssert.True(result.Succeeded, $"Scene key {result.SceneKey} should resolve.");
        TestAssert.Equal(expectedPath, result.Path);
        TestAssert.Equal(SceneCatalogEntry.PackedSceneExpectedType, result.ExpectedType);
        AssertSceneFileExists(new SceneCatalogEntry(result.SceneKey, result.Path!));
    }

    private static void AssertSceneFileExists(SceneCatalogEntry entry)
    {
        var filePath = ResolveProjectPath(entry.Path);
        TestAssert.True(
            File.Exists(filePath),
            $"Catalog key {entry.SceneKey} points to missing scene file {entry.Path}.");
    }

    private static void AssertSceneFileContainsRootNode(SceneKeyResolutionResult result, string rootNodeName)
    {
        var filePath = ResolveProjectPath(result.Path!);
        var sceneText = File.ReadAllText(filePath);
        TestAssert.True(
            sceneText.Contains($"[node name=\"{rootNodeName}\"", StringComparison.Ordinal),
            $"{result.SceneKey} should point to a scene with root node {rootNodeName}.");
    }

    private static string ResolveProjectPath(string resourcePath)
    {
        const string ResourcePrefix = "res://";
        TestAssert.True(resourcePath.StartsWith(ResourcePrefix, StringComparison.Ordinal), "Scene path should be res:// local.");
        return ProjectDefaultPackageFixture.ResolveSourceResourcePath(resourcePath);
    }

    private static IReadOnlyList<string> ProcedureFacingRuntimeSources()
    {
        var root = TestRepository.FindRepositoryRoot();
        return Directory
            .EnumerateFiles(Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime"), "*.cs", SearchOption.AllDirectories)
            .Where(IsProcedureFacingProjectDefaultSource)
            .Concat(
            [
                Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "ProcedureSceneRequestBoundary.cs"),
                Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "SceneRequest.cs"),
                Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "SceneRequestResult.cs")
            ])
            .ToArray();
    }

    private static bool IsProcedureFacingProjectDefaultSource(string path)
    {
        var fileName = Path.GetFileName(path);
        return !fileName.Equals("GodotLoadingUiControlHost.cs", StringComparison.Ordinal) &&
               !fileName.Equals("ProjectDefaultRuntimeCatalog.cs", StringComparison.Ordinal);
    }

    private static IReadOnlyList<Type> PublicPayloadTypes()
    {
        return
        [
            typeof(SceneKeyResolutionResult),
            typeof(SceneRequest),
            typeof(SceneRequestResult),
            typeof(SceneTransitionAdapterResult)
        ];
    }

    private static void AssertPublicApiAvoidsForbiddenTypes(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var name = memberType.FullName ?? memberType.Name;
            TestAssert.True(
                !IsForbiddenPublicPayloadType(memberType),
                $"{type.Name} should not expose forbidden runtime object type {name}.");
        }
    }

    private static bool IsForbiddenPublicPayloadType(Type type)
    {
        var name = type.FullName ?? type.Name;
        return name.StartsWith("Godot.", StringComparison.Ordinal) ||
               ContainsAny(name, "PackedScene", "SceneTree", "FairyGUI", "SoundManager");
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static Exception CaptureThrows<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            return ex;
        }

        throw new Exception($"Expected exception {typeof(T).Name}.");
    }

    private static bool ContainsAny(string value, params string[] tokens)
    {
        return tokens.Any(token => value.Contains(token, StringComparison.OrdinalIgnoreCase));
    }
}
