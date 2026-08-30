internal static class LubanBaselineImportBoundaryTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-001-luban-reference-inventory-and-import-boundary.md";

    private static readonly string[] RequiredConfigFiles =
    [
        "Luban/Config/luban.conf",
        "Luban/Config/check.sh",
        "Luban/Config/check.bat",
        "Luban/Config/Defines/builtin.xml",
        "Luban/Config/Defines/l10n.xml",
        "Luban/Config/Datas/__beans__.xlsx",
        "Luban/Config/Datas/__enums__.xlsx",
        "Luban/Config/Datas/__tables__.xlsx",
        "Luban/Config/Datas/entity.xlsx",
        "Luban/Config/Datas/game_config.xlsx",
        "Luban/Config/Datas/Music/#MusicItem.xlsx",
        "Luban/Config/Datas/l10n/Localization.xlsx"
    ];

    private static readonly string[] DeniedRepositoryPaths =
    [
        "Luban/ProtoGen",
        "Luban/gen_server_bin.sh",
        "Luban/gen_server_bin.bat",
        "Luban/Tools/protoc",
        "Luban/Client",
        "Luban/GameMain",
        "Luban/HotFix",
        "Luban/UnityGameFramework"
    ];

    private static readonly string[] UnityOnlyRuntimeTokens =
    [
        "UnityEngine",
        "HybridCLR",
        "YooAsset",
        "HotFix",
        "UnityGameFramework",
        "GameMain",
        "Client/Assets",
        "GeekServer",
        "ProtoGen"
    ];

    public static void EvidenceDocumentsReferenceInventoryAndImportBoundary()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Sprint 4 Luban Generation Evidence");
        RequireEvidence(evidence, "Story 001");
        RequireEvidence(evidence, "/Users/chengyibo/Documents/XZQ/Gameframework-at-Unity-main/Luban");
        RequireEvidence(evidence, "| `Config` | PRESENT | ALLOW |");
        RequireEvidence(evidence, "| `Tools/Luban` | PRESENT | ALLOW |");
        RequireEvidence(evidence, "| `gen_client_bin.sh` | PRESENT | ALLOW |");
        RequireEvidence(evidence, "| `gen_client_bin.bat` | PRESENT | ALLOW |");
        RequireEvidence(evidence, "| `ProtoGen` | PRESENT | DENY |");
        RequireEvidence(evidence, "| `gen_server_bin.sh` | PRESENT | DENY |");
        RequireEvidence(evidence, "| `gen_server_bin.bat` | PRESENT | DENY |");
        RequireEvidence(evidence, "Import Allowlist");
        RequireEvidence(evidence, "Import Denylist");
    }

    public static void GodotRepositoryContainsOnlyWhitelistedLubanBaseline()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = File.ReadAllText(Path.Combine(root, "framework.addons.json"));

        TestAssert.True(Directory.Exists(Path.Combine(root, "Luban", "Config")), "Luban/Config should exist.");
        TestAssert.True(!Directory.Exists(Path.Combine(root, "Luban", "Tools")), "Machine-local Luban binaries must not be committed under Luban/Tools.");
        TestAssert.True(File.Exists(Path.Combine(root, "Luban", "gen_client_bin.sh")), "Client shell wrapper should exist.");
        TestAssert.True(File.Exists(Path.Combine(root, "Luban", "gen_client_bin.bat")), "Client batch wrapper should exist.");
        TestAssert.True(
            manifest.Contains("https://github.com/focus-creative-games/luban/releases/download/v4.7.0/Luban.7z", StringComparison.Ordinal),
            "Manifest should install the pinned executable Luban release instead of a source archive.");
        TestAssert.True(
            manifest.Contains("2a7dceae0f14fe248ef605b7a8cb5e97dc1db60c822683140dc967ebd27ae6de", StringComparison.Ordinal),
            "Manifest should pin the official Luban release SHA-256.");

        foreach (var relativePath in RequiredConfigFiles)
        {
            TestAssert.True(File.Exists(Path.Combine(root, ToSystemPath(relativePath))), "Whitelisted Luban config file should exist: " + relativePath);
        }

        var copiedDsStores = Directory.EnumerateFiles(Path.Combine(root, "Luban"), ".DS_Store", SearchOption.AllDirectories).ToList();
        TestAssert.Equal(0, copiedDsStores.Count);
    }

    public static void ImportDenylistIsAbsentFromGodotRepository()
    {
        var root = TestRepository.FindRepositoryRoot();

        foreach (var relativePath in DeniedRepositoryPaths)
        {
            var fullPath = Path.Combine(root, ToSystemPath(relativePath));
            TestAssert.True(!Directory.Exists(fullPath) && !File.Exists(fullPath), "Denied Unity-only Luban path must be absent: " + relativePath);
        }

        var generatedProtocolSources = Directory
            .EnumerateFiles(Path.Combine(root, "Luban"), "*.cs", SearchOption.AllDirectories)
            .Where(path => path.Contains("ProtoGen", StringComparison.Ordinal) || path.Contains("Template", StringComparison.Ordinal))
            .ToList();
        TestAssert.Equal(0, generatedProtocolSources.Count);
    }

    public static void LocalToolTargetIsPopulatedAndLockIsNotReadinessProof()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence();
        var manifest = File.ReadAllText(Path.Combine(root, "framework.addons.json"));
        var lockFile = File.ReadAllText(Path.Combine(root, "framework.addons.lock.json"));
        var toolTarget = Path.Combine(root, ".godot", "gfg_tools", "luban");

        TestAssert.True(manifest.Contains("\"id\": \"luban\"", StringComparison.Ordinal), "Manifest should contain the Luban tool entry.");
        TestAssert.True(lockFile.Contains("\"id\": \"luban\"", StringComparison.Ordinal), "Lock file should contain the Luban tool entry.");
        TestAssert.True(manifest.Contains(".godot/gfg_tools/luban", StringComparison.Ordinal), "Manifest should point at the local Luban tool target.");
        TestAssert.True(lockFile.Contains(".godot/gfg_tools/luban", StringComparison.Ordinal), "Lock file should record the local Luban tool target.");
        TestAssert.True(Directory.Exists(toolTarget), ".godot/gfg_tools/luban should be populated for this local evidence slice.");
        TestAssert.True(File.Exists(Path.Combine(toolTarget, "Luban.dll")), "Local ignored Luban tool target should contain Luban.dll.");
        RequireEvidence(evidence, "| `.godot/gfg_tools/luban` | PRESENT_LOCAL_IGNORED |");
        RequireEvidence(evidence, "lock file is not readiness proof");
    }

    public static void RuntimeSourcesRemainFreeOfUnityOnlyImports()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtimeAssemblyRoots = Directory
            .EnumerateDirectories(Path.Combine(root, "src"), "GameFramework.*", SearchOption.TopDirectoryOnly)
            .Where(path => !Path.GetFileName(path).StartsWith("GameFrameworkManager.", StringComparison.Ordinal))
            .ToList();

        TestAssert.True(runtimeAssemblyRoots.Count > 0, "Runtime source assemblies should be present.");

        foreach (var sourceFile in runtimeAssemblyRoots.SelectMany(path => Directory.EnumerateFiles(path, "*.cs", SearchOption.AllDirectories)))
        {
            var source = File.ReadAllText(sourceFile);
            foreach (var forbidden in UnityOnlyRuntimeTokens)
            {
                TestAssert.True(
                    !source.Contains(forbidden, StringComparison.Ordinal),
                    $"Runtime source should not import Unity-only token `{forbidden}`: {Path.GetRelativePath(root, sourceFile)}");
            }
        }
    }

    public static void StoryDocumentsFutureRewriteAndRuntimeBridgeBoundary()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadEvidence();
        var story = File.ReadAllText(Path.Combine(root, ToSystemPath(StoryRelativePath)));

        RequireEvidence(evidence, "Story 002 will rewrite Unity legacy output paths for Godot.");
        RequireEvidence(evidence, "No `IConfigService`, GF-RESOURCE, generated config runtime bridge, FairyGUI, or runtime UI adapter was implemented in Story 001.");
        TestAssert.True(story.Contains("Story 002: Rewrite generation paths for Godot output.", StringComparison.Ordinal), "Story should keep path rewrite out of Story 001.");
        TestAssert.True(story.Contains("S4-04: Implement `IConfigService`", StringComparison.Ordinal), "Story should keep config runtime out of Story 001.");
        TestAssert.True(story.Contains("S4-05: Implement GF-RESOURCE", StringComparison.Ordinal), "Story should keep resource runtime out of Story 001.");
    }

    private static string ReadEvidence()
    {
        var evidencePath = Path.Combine(TestRepository.FindRepositoryRoot(), ToSystemPath(EvidenceRelativePath));
        TestAssert.True(File.Exists(evidencePath), "Sprint 4 Luban generation evidence should exist.");
        return File.ReadAllText(evidencePath);
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), "Evidence should include: " + expected);
    }
}
