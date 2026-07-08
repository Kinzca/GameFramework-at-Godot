internal static class FairyGuiReferenceInventoryTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-fairygui-reference-inventory.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-001-unity-fairygui-reference-inventory-and-migration-boundary.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/EPIC.md";
    private const string UnityReferenceRoot = "/Users/chengyibo/Documents/XZQ/Gameframework-at-Unity-main";

    private static readonly string[] RequiredReferencePaths =
    [
        "Client/UIProject/FrameworkGuideUI/FrameworkGuideUI.fairy",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkLoading/framework_load_main.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkLoading/progressBar.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkLoading/package.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkHome/framework_home_main.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkHome/learnButton.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkHome/package.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/framework_guide_main.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/MainBtn.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/MainContent.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/MainBG.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/leftNav.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/rightInfo.xml",
        "Client/UIProject/FrameworkGuideUI/assets/FrameworkGuide/package.xml",
        "Client/UIProject/FrameworkGuideUI/settings/Publish.json",
        "Client/Assets/AssetRaw/UI/FrameworkLoading/FrameworkLoading_fui.bytes",
        "Client/Assets/AssetRaw/UI/FrameworkHome/FrameworkHome_fui.bytes",
        "Client/Assets/AssetRaw/UI/FrameworkGuide/FrameworkGuide_fui.bytes",
        "Client/Assets/GameMain/Resources/UI/FrameworkLoading_fui.bytes"
    ];

    public static void UnityReferenceInventoryIncludesRequiredTemplateInputs()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(Directory.Exists(UnityReferenceRoot), "Unity reference root should exist for this local Spike inventory.");
        foreach (var relativePath in RequiredReferencePaths)
        {
            var absolutePath = Path.Combine(UnityReferenceRoot, ToSystemPath(relativePath));
            TestAssert.True(File.Exists(absolutePath), "Unity FairyGUI reference file should exist: " + relativePath);
            RequireContains(evidence, absolutePath, "Evidence should list source path: " + relativePath);
        }

        RequireContains(evidence, "FrameworkGuideUI.fairy", "Evidence should include FairyGUI project file.");
        RequireContains(evidence, "FrameworkLoading", "Evidence should include Loading package.");
        RequireContains(evidence, "FrameworkHome", "Evidence should include Home package.");
        RequireContains(evidence, "FrameworkGuide", "Evidence should include Guide package.");
        RequireContains(evidence, "Publish.json", "Evidence should include publish settings.");
    }

    public static void InventoryClassifiesMigrationStatusWithoutFalsePortabilityClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| FrameworkLoading | PRESENT |", "Evidence should classify FrameworkLoading.");
        RequireContains(evidence, "| FrameworkHome | PRESENT |", "Evidence should classify FrameworkHome.");
        RequireContains(evidence, "| FrameworkGuide | PRESENT |", "Evidence should classify FrameworkGuide.");
        RequireContains(evidence, "REGENERATE_OR_IMPORT_INPUT", "Source XML/package assets should be migration inputs, not runtime proof.");
        RequireContains(evidence, "DIRECT_COPY_CANDIDATE_IMPORT_PENDING", "Published bytes should be direct-copy candidates pending import proof.");
        RequireContains(evidence, "Unity FairyGUI runtime scripts", "Evidence should include runtime script group.");
        RequireContains(evidence, "Unity FairyGUI editor scripts", "Evidence should include editor script group.");
        RequireContains(evidence, "Unity FairyGUI shaders", "Evidence should include shader group.");
        RequireContains(evidence, "REFERENCE_ONLY", "Unity-only material should be classified as reference-only.");
        RequireContains(evidence, "Do not copy into Godot runtime", "Evidence should reject direct Unity runtime/script copying.");
        RequireContains(evidence, "Unity shader format is not Godot shader format", "Evidence should classify shaders correctly.");
    }

    public static void EvidencePreservesRuntimeAcceptanceBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Loading -> Start/Home -> Game/Guide", "Evidence should name the target feasibility flow.");
        RequireContains(evidence, "| Loading -> Start/Home -> Game/Guide runtime flow | NOT RUN |", "Runtime flow should remain not run in Story 001.");
        RequireContains(evidence, "Story 005 owns visual/runtime walkthrough", "Evidence should hand visual proof to Story 005.");
        RequireContains(evidence, "| Godot FairyGUI plugin import | NOT RUN |", "Evidence should not claim plugin import.");
        RequireContains(evidence, "| Godot editor visual confirmation | NOT RUN |", "Evidence should not claim editor visual confirmation.");
        RequireContains(evidence, "File existence is inventory evidence only and must not be counted as visual/runtime PASS.", "Evidence should reject file-only runtime proof.");

        RejectFalsePass(evidence, "Loading -> Start/Home -> Game/Guide runtime flow");
        RejectFalsePass(evidence, "Godot FairyGUI plugin import");
        RejectFalsePass(evidence, "Godot editor visual confirmation");
        RejectFalsePass(evidence, "FairyGUI runtime is usable in Godot");
        RejectFalsePass(evidence, "Copied bytes are rendered UI");
    }

    public static void StoryAndEpicReferenceInventoryEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the inventory evidence file.");
        RequireContains(story, "tests/integration/tools/FairyGuiReferenceInventoryTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created.");
        RequireContains(story, "Current implementation result: `S4_09_STORY_001_FAIRYGUI_REFERENCE_INVENTORY_CREATED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-09 stories are in progress or complete after closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-unity-fairygui-reference-inventory-and-migration-boundary.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 001 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 001 as active or complete: " + row);
    }

    public static void InventoryDoesNotMutateGodotProjectOrManifest()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var combined = evidence + "\n" + story;

        RequireContains(evidence, "This Story is inventory/evidence only", "Evidence should declare inventory-only scope.");
        RequireContains(evidence, "does not prove that it runs in Godot", "Evidence should keep runtime proof out of scope.");
        RequireContains(story, "does not mutate `framework.addons.json`, project settings, or `project.godot`", "Story should retain no-mutation scope.");

        RejectContains(combined, "| `framework.addons.json` | MODIFIED |", "Story 001 must not claim manifest mutation.");
        RejectContains(combined, "| `project.godot` | MODIFIED |", "Story 001 must not claim project settings mutation.");
        RejectContains(combined, "FairyGUI adapter implemented", "Story 001 must not claim adapter implementation.");
        RejectContains(combined, "runtime visible | PASS", "Story 001 must not claim rendered UI.");
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }
}
