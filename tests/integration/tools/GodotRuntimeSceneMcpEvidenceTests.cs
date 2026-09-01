internal static class GodotRuntimeSceneMcpEvidenceTests
{
    private static readonly SceneSpec[] SceneSpecs =
    [
        new(
            "res://addons/game_framework_project_default/scenes/default/BootScene.tscn",
            "BootScene",
            "Node",
            [
                new SceneNodeSpec("RuntimeEntryMarker", "Node", null),
                new SceneNodeSpec("BootPlaceholderLabel", "Label", "Boot Scene Placeholder")
            ]),
        new(
            "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
            "MainMenu",
            "Control",
            [
                new SceneNodeSpec("MainMenuPlaceholderLabel", "Label", "Main Menu Placeholder"),
                new SceneNodeSpec("DefaultFlowEntryMarker", "Node", null)
            ]),
        new(
            "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
            "Loading",
            "Control",
            [
                new SceneNodeSpec("LoadingStatusPlaceholderLabel", "Label", "Loading Placeholder"),
                new SceneNodeSpec("SceneTransitionMarker", "Node", null)
            ])
    ];

    private static readonly string[] DeferredSystemTokens =
    [
        "FairyGUI",
        "SoundManager",
        "Platform SDK",
        "Luban",
        "IConfigService",
        "IResourceService",
        "ResourceLoader",
        "SceneTree",
        "script ="
    ];

    public static void MinimalDefaultScenesExistWithMcpAuthoredStructure()
    {
        foreach (var spec in SceneSpecs)
        {
            var scene = ReadScene(spec.ResourcePath);
            RequireSceneToken(scene, $"[node name=\"{spec.RootName}\" type=\"{spec.RootType}\"");

            foreach (var child in spec.Children)
            {
                RequireSceneToken(scene, $"[node name=\"{child.Name}\" type=\"{child.Type}\" parent=\".\"");
                if (child.Text is not null)
                {
                    RequireSceneToken(scene, $"text = \"{child.Text}\"");
                }
            }
        }
    }

    public static void LoadingSceneSatisfiesCurrentCatalogExpectation()
    {
        var loading = SceneSpecs.Single(spec => spec.RootName == "Loading");
        var scene = ReadScene(loading.ResourcePath);

        RequireSceneToken(scene, "[node name=\"Loading\" type=\"Control\"");
        RequireSceneToken(scene, "[node name=\"LoadingStatusPlaceholderLabel\" type=\"Label\" parent=\".\"");
        RequireSceneToken(scene, "[node name=\"SceneTransitionMarker\" type=\"Node\" parent=\".\"");
    }

    public static void MinimalScenesStayWhiteboxAndAvoidDeferredSystems()
    {
        foreach (var spec in SceneSpecs)
        {
            var scene = ReadScene(spec.ResourcePath);
            foreach (var token in DeferredSystemTokens)
            {
                TestAssert.True(
                    !scene.Contains(token, StringComparison.Ordinal),
                    $"{spec.ResourcePath} should not introduce deferred dependency token: {token}");
            }
        }
    }

    public static void McpEvidenceDocumentsCreateReadOutcomesForEachScene()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Sprint 4 Godot Runtime Scenes MCP Evidence");
        RequireEvidence(evidence, "get_godot_status");
        RequireEvidence(evidence, "`create_scene` | PASS");
        RequireEvidence(evidence, "`read_scene` | PASS");

        foreach (var spec in SceneSpecs)
        {
            RequireEvidence(evidence, spec.ResourcePath);
            RequireEvidence(evidence, $"root type `{spec.RootType}`");
            RequireEvidence(evidence, $"`{spec.RootName}`");

            foreach (var child in spec.Children)
            {
                RequireEvidence(evidence, $"`{child.Name}`");
            }
        }
    }

    public static void EvidenceSeparatesMcpSceneValidationFromRuntimeCoverage()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "| Godot MCP `create_scene` | PASS |");
        RequireEvidence(evidence, "| Godot MCP `read_scene` | PASS |");
        RequireEvidence(evidence, "| Godot editor manual walkthrough | NOT RUN |");
        RequireEvidence(evidence, "| Godot runtime play mode | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Export | NOT RUN |");
        RequireEvidence(evidence, "| CI workflow | NOT RUN |");

        RejectFalsePass(evidence, "Godot editor manual walkthrough");
        RejectFalsePass(evidence, "Godot runtime play mode");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Export");
        RejectFalsePass(evidence, "CI workflow");
    }

    public static void StoryScopeKeepsDeferredSystemsOutOfSceneWork()
    {
        var root = TestRepository.FindRepositoryRoot();
        var story = File.ReadAllText(Path.Combine(
            root,
            "ccgs-data",
            "production",
            "epics",
            "sprint-4-godot-runtime-entry-minimal-scenes",
            "story-001-mcp-authored-minimal-default-scenes.md"));
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "No Luban baseline was copied or modified.");
        RequireEvidence(evidence, "No `IConfigService`, generated config model, or config runtime bridge was added.");
        RequireEvidence(evidence, "No `IResourceService`, resource manifest, resource cache policy, CDN, patch, or asset loading service was added.");
        TestAssert.True(story.Contains("S4-03/S4-04: Luban baseline import and config runtime bridge.", StringComparison.Ordinal), "Story should keep Luban/config work out of scope.");
        TestAssert.True(story.Contains("S4-05/S4-06: GF-RESOURCE service and Godot Loading UI adapter.", StringComparison.Ordinal), "Story should keep resource/loading UI adapter work out of scope.");
    }

    private static string ReadScene(string resourcePath)
    {
        var filePath = ProjectDefaultPackageFixture.ResolveSourceResourcePath(resourcePath);

        TestAssert.True(File.Exists(filePath), $"Scene file should exist: {resourcePath}");
        return File.ReadAllText(filePath);
    }

    private static string ReadEvidence()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-4-godot-runtime-scenes-mcp.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 4 Godot runtime scenes MCP evidence should exist.");
        return File.ReadAllText(evidencePath);
    }

    private static void RequireSceneToken(string scene, string expected)
    {
        TestAssert.True(scene.Contains(expected, StringComparison.Ordinal), "Scene should include: " + expected);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), "Evidence should include: " + expected);
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }

    private sealed record SceneSpec(
        string ResourcePath,
        string RootName,
        string RootType,
        IReadOnlyList<SceneNodeSpec> Children);

    private sealed record SceneNodeSpec(
        string Name,
        string Type,
        string? Text);
}
