using System.Text.Json;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiAdapterBoundaryTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-fairygui-adapter-proof.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-004-minimal-fairygui-adapter-proof-boundary.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/EPIC.md";
    private const string TemplateCatalogRelativePath = "packages/project_default/payload/fairygui/fairygui_template_catalog.json";

    public static void ProofPathDefinesOpenCloseOperationsForMigratedKeys()
    {
        var entries = ReadTemplateCatalogEntries();
        var proof = new FairyGuiAdapterProofPath(entries, pluginDescriptorPresent: false);

        var result = proof.Evaluate();

        TestAssert.Equal(FairyGuiAdapterProofStatus.Blocked, result.Status);
        TestAssert.True(!result.Succeeded, "Missing plugin proof fixture should remain blocked while the FairyGUI plugin descriptor is absent.");
        TestAssert.True(!result.BlocksCoreBoot, "FairyGUI proof blockers must not block reusable Core boot.");
        TestAssert.Equal(6, result.Operations.Count);
        AssertOperation(result.Operations[0], FairyGuiAdapterProofOperationKind.Open, FairyGuiAdapterProofPath.LoadingUiKey, UiLayer.Loading);
        AssertOperation(result.Operations[1], FairyGuiAdapterProofOperationKind.CloseByKey, FairyGuiAdapterProofPath.LoadingUiKey, UiLayer.Loading);
        AssertOperation(result.Operations[2], FairyGuiAdapterProofOperationKind.Open, FairyGuiAdapterProofPath.StartUiKey, UiLayer.Screen);
        AssertOperation(result.Operations[3], FairyGuiAdapterProofOperationKind.CloseByKey, FairyGuiAdapterProofPath.StartUiKey, UiLayer.Screen);
        AssertOperation(result.Operations[4], FairyGuiAdapterProofOperationKind.Open, FairyGuiAdapterProofPath.GameUiKey, UiLayer.Screen);
        AssertOperation(result.Operations[5], FairyGuiAdapterProofOperationKind.CloseByKey, FairyGuiAdapterProofPath.GameUiKey, UiLayer.Screen);
        TestAssert.True(
            result.Operations.All(operation =>
                UiKey.TryNormalize(operation.UiKey, out _) &&
                ResourceKey.TryNormalize(operation.UiKey, out _)),
            "Proof operations should use stable keys consumable by IUiService and GF-RESOURCE.");
    }

    public static void ProofPathRecordsMissingPluginAsNonCoreBlockingBlocker()
    {
        var entries = ReadTemplateCatalogEntries();
        var proof = new FairyGuiAdapterProofPath(entries, pluginDescriptorPresent: false);

        var result = proof.Evaluate();
        var pluginIssue = result.Issues.SingleOrDefault(issue => issue.Code == "gf.ui.fairygui.plugin_missing");

        TestAssert.True(pluginIssue is not null, "Proof result should include the exact missing plugin descriptor blocker.");
        TestAssert.True(pluginIssue!.Message.Contains(FairyGuiAdapterProofPath.DefaultPluginDescriptorPath, StringComparison.Ordinal), "Plugin issue should name the missing descriptor path.");
        TestAssert.True(!pluginIssue.BlocksCoreBoot, "Missing FairyGUI plugin descriptor must not block Core boot.");
        TestAssert.True(
            result.Issues.All(issue => !issue.BlocksCoreBoot),
            "Every current FairyGUI proof issue should be scoped to Project Default adapter proof only.");
        TestAssert.True(
            result.Issues.All(issue => issue.Action.Length > 0),
            "Each proof issue should provide actionable remediation.");
        TestAssert.True(
            !result.Issues.Any(issue => issue.Code == "gf.ui.fairygui.package_missing"),
            "Story 003 migrated package entries should satisfy the package-key side of the proof.");
    }

    public static void ProofPathConsumesMigratedPackageBytesWithoutCoreCatalogMutation()
    {
        var defaultCatalog = ResourceCatalog.CreateDefault();
        var entries = ReadTemplateCatalogEntries();
        var proof = new FairyGuiAdapterProofPath(entries, pluginDescriptorPresent: true);
        var result = proof.Evaluate();

        TestAssert.Equal(FairyGuiAdapterProofStatus.Ready, result.Status);
        TestAssert.True(result.Succeeded, "With plugin descriptor present and migrated package bytes declared, the proof boundary should be ready.");
        foreach (var key in FairyGuiAdapterProofPath.DefaultUiKeys)
        {
            TestAssert.True(!defaultCatalog.TryGet(key, out _), "Optional FairyGUI keys must not be inserted into Core ResourceCatalog.CreateDefault(): " + key);
            var entry = entries.Single(candidate => candidate.ResourceKey == key);
            TestAssert.Equal(ResourceCatalogCategory.Ui, entry.Category);
            TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, entry.ExpectedType);
            TestAssert.True(entry.Path.StartsWith("res://addons/game_framework_project_default/fairygui/", StringComparison.Ordinal), "FairyGUI packages should live under the Project Default feasibility catalog path.");
            TestAssert.True(entry.Path.EndsWith("_fui.bytes", StringComparison.Ordinal), "FairyGUI proof entries should point at package bytes.");
        }
    }

    public static void CoreUiContractsRemainFreeOfFairyGuiGodotAndProjectDefaultTypes()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(path => File.ReadAllText(path)));
        var uiContractFiles = Directory
            .GetFiles(coreRuntime, "Ui*.cs", SearchOption.TopDirectoryOnly)
            .Concat([Path.Combine(coreRuntime, "IUiService.cs"), Path.Combine(coreRuntime, "FallbackUiService.cs")])
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must not reference FairyGUI.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not reference Project Default implementation namespaces.");
        TestAssert.True(!coreText.Contains("using GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not import Project Default implementation namespaces.");

        foreach (var path in uiContractFiles)
        {
            var text = File.ReadAllText(path);
            RejectContains(text, "using Godot;", "Core UI contract file must not import Godot: " + path);
            RejectContains(text, "Control", "Core UI contract file must not expose Godot Control: " + path);
            RejectContains(text, "Node", "Core UI contract file must not expose Godot Node: " + path);
            RejectContains(text, "Resource", "Core UI contract file must not expose Godot Resource: " + path);
            RejectContains(text, "FairyGui", "Core UI contract file must not expose FairyGUI: " + path);
        }
    }

    public static void MissingFairyGuiProofDoesNotBlockFallbackUiOrCoreBoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var uiService = root.GetService<IUiService>();
        var fallbackOpen = uiService
            .OpenAsync(GodotLoadingUiAdapter.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var proofResult = new FairyGuiAdapterProofPath(ReadTemplateCatalogEntries(), pluginDescriptorPresent: false).Evaluate();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(uiService is FallbackUiService, "Core-only boot should keep the fallback UI service active without FairyGUI.");
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackOpen.Status);
        TestAssert.Equal(FairyGuiAdapterProofStatus.Blocked, proofResult.Status);
        TestAssert.True(!proofResult.BlocksCoreBoot, "FairyGUI proof blocker should remain non-Core-blocking.");
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-UI" && !record.Code.Contains("fairygui", StringComparison.OrdinalIgnoreCase)),
            "FairyGUI proof failure must not add blocking Core health diagnostics.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void EvidenceDocumentsAdapterProofBoundaryAndAvoidsVisualRuntimeClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_STORY_004_FAIRYGUI_ADAPTER_PROOF_BLOCKED_BY_PLUGIN`", "Evidence should name the Story 004 result.");
        RequireContains(evidence, "`FairyGuiAdapterProofPath`", "Evidence should name the adapter proof boundary.");
        RequireContains(evidence, "`gf.ui.fairygui.plugin_missing`", "Evidence should record the exact plugin-missing diagnostic.");
        RequireContains(evidence, "`BlocksCoreBoot=false`", "Evidence should record non-Core-blocking proof failure.");
        RequireContains(evidence, "`ui.fairygui.loading`", "Evidence should include the loading key.");
        RequireContains(evidence, "`ui.fairygui.start`", "Evidence should include the start/home key.");
        RequireContains(evidence, "`ui.fairygui.game`", "Evidence should include the game/guide key.");
        RequireContains(evidence, "| FairyGUI visual flow | NOT RUN |", "Evidence must not claim the visual flow ran.");
        RequireContains(evidence, "Story 005 owns the user-assisted runtime walkthrough.", "Evidence should hand off visual proof to Story 005.");
        RequireContains(story, "tests/integration/core/FairyGuiAdapterBoundaryTests.cs", "Story should cite the integration test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-minimal-fairygui-adapter-proof-boundary.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);

        RejectContains(evidence, "| FairyGUI visual flow | PASS |", "Story 004 evidence must not claim visual runtime success.");
        RejectContains(evidence, "| Godot FairyGUI plugin import | PASS |", "Story 004 evidence must not claim plugin import success.");
        RejectContains(evidence, "| FairyGUI runtime adapter proof | PASS |", "Story 004 evidence must not claim concrete runtime adapter proof success.");
    }

    private static IReadOnlyList<ResourceCatalogEntry> ReadTemplateCatalogEntries()
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, TemplateCatalogRelativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected FairyGUI template catalog to exist: " + TemplateCatalogRelativePath);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("entries").EnumerateArray()
            .Select(entry => new ResourceCatalogEntry(
                entry.GetProperty("resource_key").GetString() ?? string.Empty,
                ResourceCatalogCategory.Ui,
                entry.GetProperty("path").GetString() ?? string.Empty,
                entry.GetProperty("expected_type").GetString() ?? string.Empty,
                ResourceLoadMode.Synchronous,
                ResourceCachePolicy.Session,
                ResourceCatalogSource.EditorAuthored,
                diagnosticName: entry.GetProperty("package").GetString(),
                displayName: entry.GetProperty("package").GetString()))
            .ToArray();
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void AssertOperation(
        FairyGuiAdapterProofOperation operation,
        FairyGuiAdapterProofOperationKind expectedKind,
        string expectedKey,
        UiLayer expectedLayer)
    {
        TestAssert.Equal(expectedKind, operation.Kind);
        TestAssert.Equal(expectedKey, operation.UiKey);
        TestAssert.Equal(expectedLayer, operation.Layer);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }
}
