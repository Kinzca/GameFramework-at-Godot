internal static class GodotMcpRuntimeReleaseGateTests
{
    private const string GatePath = "addons/game_framework/runtime/mcp_runtime_release_gate.gd";
    private const string UngatedRuntimePath = "addons/godot_mcp/runtime/mcp_runtime.gd";

    public static void ProjectAutoloadUsesTrackedReleaseGateInsteadOfVendorRuntime()
    {
        var project = Read("project.godot");

        RequireContains(
            project,
            "MCPRuntime=\"*res://" + GatePath + "\"",
            "The committed MCPRuntime Autoload should use the framework-owned release gate.");
        RejectContains(
            project,
            "MCPRuntime=\"*res://" + UngatedRuntimePath + "\"",
            "The committed project must not expose the ungated vendor runtime as an Autoload.");
    }

    public static void ReleaseGateFailsClosedBeforeLoadingOrProcessingVendorRuntime()
    {
        var gate = Read(GatePath);
        var readyIndex = gate.IndexOf("func _ready()", StringComparison.Ordinal);
        var releaseCheckIndex = gate.IndexOf("if not OS.is_debug_build()", readyIndex, StringComparison.Ordinal);
        var vendorLoadIndex = gate.IndexOf("load(MCP_RUNTIME_SCRIPT_PATH)", readyIndex, StringComparison.Ordinal);

        RequireContains(gate, "func _enter_tree()", "Release gate should disable processing at the earliest Node lifecycle boundary.");
        RequireContains(gate, "gf.mcp.release-gate.v1", "Release preflight should have a stable gate contract marker.");
        RequireContains(gate, "process_mode = Node.PROCESS_MODE_DISABLED", "Release gate should disable inherited processing in release builds.");
        RequireContains(gate, "set_process(false)", "Release gate should explicitly disable per-frame processing in release builds.");
        TestAssert.True(
            readyIndex >= 0 && releaseCheckIndex > readyIndex && vendorLoadIndex > releaseCheckIndex,
            "The release check must run before loading the ignored vendor runtime script.");
        RejectContains(gate, "func _process(", "The tracked release gate must not add a regular frame callback.");
        RejectContains(gate, "WebSocketPeer", "The tracked release gate must not own a network client.");
        RejectContains(gate, "connect_to_url", "The tracked release gate must not connect to a remote debugger endpoint.");
        RejectContains(gate, "func _dispatch", "The tracked release gate must not expose MCP tool dispatch entry points.");

        var exportPresets = Read("export_presets.cfg");
        foreach (var platform in new[] { "Linux", "Windows", "macOS", "Android", "iOS" })
        {
            RequirePresetFilters(
                exportPresets,
                platform + " Debug Preflight",
                requiredFilters: ["packages/**", "addons/game_framework_project_default/**"],
                forbiddenFilters: ["addons/godot_mcp/**"]);
            RequirePresetFilters(
                exportPresets,
                platform + " Release Preflight",
                requiredFilters: ["packages/**", "addons/game_framework_project_default/**", "addons/godot_mcp/**"],
                forbiddenFilters: []);
        }
    }

    public static void ManagerRepairsOnlyTheKnownUngatedVendorAutoload()
    {
        var manager = Read("addons/game_framework_manager/plugin.gd");

        RequireContains(manager, "const GODOT_MCP_RUNTIME_GATE_PATH", "Manager should know the tracked release gate path.");
        RequireContains(manager, "const GODOT_MCP_UNGATED_RUNTIME_PATH", "Manager should identify the known unsafe vendor Autoload path.");
        RequireContains(manager, "_ensure_mcp_runtime_gate_autoload()", "Manager should enforce the gate during editor startup and managed installs.");
        RequireContains(manager, "if current_path != GODOT_MCP_UNGATED_RUNTIME_PATH:", "Manager should preserve unrelated user-owned Autoloads.");
        RequireContains(manager, "left the user-owned MCPRuntime Autoload unchanged", "Manager should report rather than overwrite an unrelated Autoload.");
        RequireContains(manager, "remove_autoload_singleton(GODOT_MCP_RUNTIME_AUTOLOAD_NAME)", "Manager should remove the known ungated vendor registration.");
        RequireContains(manager, "add_autoload_singleton(GODOT_MCP_RUNTIME_AUTOLOAD_NAME, GODOT_MCP_RUNTIME_GATE_PATH)", "Manager should restore the tracked release gate.");
    }

    private static string Read(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        return File.ReadAllText(Path.Combine(root, relativePath));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static void RejectContains(string source, string unexpected, string message)
    {
        TestAssert.True(!source.Contains(unexpected, StringComparison.Ordinal), message + " Unexpected: " + unexpected);
    }

    private static void RequirePresetFilters(
        string source,
        string presetName,
        IReadOnlyList<string> requiredFilters,
        IReadOnlyList<string> forbiddenFilters)
    {
        var nameIndex = source.IndexOf("name=\"" + presetName + "\"", StringComparison.Ordinal);
        TestAssert.True(nameIndex >= 0, "Missing export preset: " + presetName);
        var nextPresetIndex = source.IndexOf("[preset.", nameIndex + 1, StringComparison.Ordinal);
        var section = nextPresetIndex < 0
            ? source[nameIndex..]
            : source[nameIndex..nextPresetIndex];
        foreach (var requiredFilter in requiredFilters)
        {
            TestAssert.True(
                section.Contains(requiredFilter, StringComparison.Ordinal),
                presetName + " should exclude " + requiredFilter + ".");
        }

        foreach (var forbiddenFilter in forbiddenFilters)
        {
            TestAssert.True(
                !section.Contains(forbiddenFilter, StringComparison.Ordinal),
                presetName + " should not exclude " + forbiddenFilter + ".");
        }
    }
}
