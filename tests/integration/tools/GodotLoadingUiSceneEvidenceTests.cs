using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotLoadingUiSceneEvidenceTests
{
    private const string SceneResourcePath = "res://addons/game_framework_project_default/scenes/default/Loading.tscn";
    private const string SceneRelativePath = "packages/project_default/payload/scenes/default/Loading.tscn";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-loading-ui-scene-mcp.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/story-002-mcp-authored-loading-control-scene-and-resource-key.md";

    private static readonly string[] RequiredNodeNames =
    [
        "LoadingStatusPlaceholderLabel",
        "SceneTransitionMarker",
        "LoadingPanel",
        "LoadingContent",
        "StatusTitleLabel",
        "StatusMessageLabel",
        "ProgressBar",
        "ProgressStatusLabel",
        "DegradedMessageLabel",
        "ErrorMessageLabel",
        "CommandHintLabel"
    ];

    private static readonly string[] ForbiddenScopeTokens =
    [
        "script =",
        "FairyGUI",
        "UIForm",
        "SoundManager",
        "InputHelper",
        "PhantomCamera",
        "Platform SDK",
        "CDN"
    ];

    public static void LoadingControlSceneContainsExpectedPlaceholderHierarchy()
    {
        var scene = ReadRepositoryFile(SceneRelativePath);

        RequireContains(scene, "[node name=\"Loading\" type=\"Control\"", "Loading scene root should be a Godot Control.");
        foreach (var nodeName in RequiredNodeNames)
        {
            RequireContains(scene, $"[node name=\"{nodeName}\"", "Loading scene should contain node: " + nodeName);
        }

        RequireContains(scene, "text = \"Loading Placeholder\"", "Legacy S4-02 placeholder label should remain for compatibility.");
        RequireContains(scene, "text = \"Preparing default flow\"", "Status message placeholder should be visible in the scene source.");
        RequireContains(scene, "text = \"Boot -> Config -> Resource -> Scene\"", "Progress status placeholder should describe the startup chain.");
        RequireContains(scene, "text = \"Degraded state will appear here\"", "Degraded placeholder should be present.");
        RequireContains(scene, "text = \"Error details will appear here\"", "Error placeholder should be present.");
        RequireContains(scene, "text = \"Continue\"", "Command affordance placeholder should be present.");

        foreach (var token in ForbiddenScopeTokens)
        {
            TestAssert.True(!scene.Contains(token, StringComparison.Ordinal), "Loading scene should not introduce deferred dependency token: " + token);
        }
    }

    public static void LoadingUiResourceKeyResolvesThroughCatalogAndLocalFile()
    {
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var resolved = catalog.Resolve("ui.default.loading");

        TestAssert.True(resolved.Succeeded, "UI key should resolve through GF-RESOURCE metadata.");
        TestAssert.Equal(ResourceResolveStatus.Resolved, resolved.Status);
        TestAssert.Equal("ui.default.loading", resolved.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, resolved.Category);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, resolved.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, resolved.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.Session, resolved.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.EditorAuthored, resolved.Source);
        TestAssert.True(catalog.TryGet("ui.default.loading", out var entry), "Catalog should expose the internal entry for tooling checks.");
        TestAssert.Equal(SceneResourcePath, entry!.Path);
        TestAssert.True(File.Exists(RepositoryPath(SceneRelativePath)), "Loading UI scene file should exist at the catalog-owned path.");

        foreach (var relativePath in DefaultFlowCallerFiles())
        {
            var source = ReadRepositoryFile(relativePath);
            TestAssert.True(
                !source.Contains(SceneResourcePath, StringComparison.Ordinal),
                "Default flow callers must not hard-code the raw Loading UI scene path: " + relativePath);
        }
    }

    public static void EvidenceRecordsMcpUnavailableAndSeparatesCoverageBoundaries()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Sprint 4 Loading UI Scene MCP Evidence", "Evidence should declare the S4-06 scene scope.");
        RequireContains(evidence, "| Godot MCP configuration | PASS |", "Evidence should record that MCP configuration exists.");
        RequireContains(evidence, "| Godot MCP `read_file` | UNAVAILABLE |", "Evidence should record the failed MCP read attempt.");
        RequireContains(evidence, "| Godot MCP `get_resource_info` | UNAVAILABLE |", "Evidence should record the failed MCP resource inspection attempt.");
        RequireContains(evidence, "| Local fallback scene edit | PASS |", "Evidence should record the fallback path separately from MCP.");
        RequireContains(evidence, "| GF-RESOURCE UI key | PASS |", "Evidence should record catalog key proof.");
        RequireContains(evidence, "| Runtime adapter opening | NOT RUN |", "Evidence should not claim Story 003 adapter behavior.");
        RequireContains(evidence, "| Godot editor manual play | NOT RUN |", "Evidence should record editor play boundary.");
        RequireContains(evidence, "| Godot headless | NOT RUN |", "Evidence should record headless boundary.");
        RequireContains(evidence, "| GdUnit | NOT RUN |", "Evidence should record GdUnit boundary.");
        RequireContains(evidence, "| Export | NOT RUN |", "Evidence should record export boundary.");
        RequireContains(evidence, "| Screenshot | NOT RUN |", "Evidence should record screenshot boundary.");

        RejectFalsePass(evidence, "Godot MCP `read_file`");
        RejectFalsePass(evidence, "Godot MCP `get_resource_info`");
        RejectFalsePass(evidence, "Runtime adapter opening");
        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Export");
        RejectFalsePass(evidence, "Screenshot");
    }

    public static void EvidenceDocumentsNodeHierarchyResourceKeyAndScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "root node `Loading` type `Control`", "Evidence should record root node type.");
        foreach (var nodeName in RequiredNodeNames)
        {
            RequireContains(evidence, $"`{nodeName}`", "Evidence should record node: " + nodeName);
        }

        RequireContains(evidence, "`ui.default.loading` -> `res://addons/game_framework_project_default/scenes/default/Loading.tscn`", "Evidence should record the UI resource key mapping.");
        RequireContains(evidence, "No attached scripts, groups, or persisted signal connections were added in this Story.", "Evidence should record script/group/signal state.");
        RequireContains(evidence, "File existence is not counted as runtime adapter open proof.", "Evidence should avoid flattening file presence into runtime behavior.");
        RequireContains(evidence, "No FairyGUI, UIForm, SoundManager, input, camera, network, CDN, platform SDK, or final UI art was introduced.", "Evidence should keep middleware out of scope.");
        RequireContains(story, "Story 003: Runtime Godot Loading UI adapter open/close/status binding.", "Story should keep adapter work out of scope.");
    }

    private static IEnumerable<string> DefaultFlowCallerFiles()
    {
        var root = Path.Combine(TestRepository.FindRepositoryRoot(), "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime");
        return Directory
            .EnumerateFiles(root, "*.cs", SearchOption.TopDirectoryOnly)
            .Where(path => !Path.GetFileName(path).Equals("ProjectDefaultRuntimeCatalog.cs", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(TestRepository.FindRepositoryRoot(), path).Replace('\\', '/'));
    }

    private static string RepositoryPath(string relativePath)
    {
        return Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = RepositoryPath(relativePath);
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }
}
