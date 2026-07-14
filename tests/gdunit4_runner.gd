extends SceneTree

const GDUNIT_CMD_TOOL_PATH := "res://addons/gdUnit4/bin/GdUnitCmdTool.gd"
const GDUNIT_CI_RUNNER_PATH := "res://addons/gdUnit4/src/core/runners/GdUnitTestCIRunner.gd"
const UIFORM_WALKTHROUGH_PROBE_PATH := "res://tests/integration/godot/fairygui_uiform_walkthrough_probe.gd"
const EXPECTED_SCENE_PATH := "res://scenes/default/MainMenu.tscn"
const EXPECTED_PROCEDURE := "current_procedure_id=default.enter_main"
const EXPECTED_ROUTE := "recent_diagnostic_routes=fairygui-uiform"
const EXPECTED_VISUAL_PATH := "Loading -> Home -> Guide -> Home"
const EXPECTED_HEADLESS_PROCEDURE := "current_procedure_id=framework.idle"
const EXPECTED_HEADLESS_PROCEDURE_COUNT := "project_default_procedure_count=0"
const EXPECTED_COMPOSITION_DIAGNOSTIC := "gf.project_default.composition.default_flow_not_ready"
const FORBIDDEN_FALLBACK_DIAGNOSTIC := "gf.ui.adapter.unavailable"


func _initialize() -> void:
	call_deferred("_run_preflight")


func _run_preflight() -> void:
	var cmd_tool_exists := ResourceLoader.exists(GDUNIT_CMD_TOOL_PATH)
	var ci_runner_exists := ResourceLoader.exists(GDUNIT_CI_RUNNER_PATH)
	var walkthrough_probe_exists := ResourceLoader.exists(UIFORM_WALKTHROUGH_PROBE_PATH)
	var display_server := DisplayServer.get_name()
	var is_headless := display_server.to_lower() == "headless"
	var status := "PASS" if cmd_tool_exists and ci_runner_exists and walkthrough_probe_exists else "MISSING"
	var exit_code := 0 if cmd_tool_exists and ci_runner_exists else 2
	if exit_code == 0 and not walkthrough_probe_exists:
		exit_code = 3

	var report := {
		"scope": "Sprint 4 GdUnit UIForm walkthrough preflight",
		"status": status,
		"display_server": display_server,
		"headless": is_headless,
		"gdunit_cmd_tool_path": GDUNIT_CMD_TOOL_PATH,
		"gdunit_cmd_tool_exists": cmd_tool_exists,
		"gdunit_ci_runner_path": GDUNIT_CI_RUNNER_PATH,
		"gdunit_ci_runner_exists": ci_runner_exists,
		"uiform_walkthrough_probe_path": UIFORM_WALKTHROUGH_PROBE_PATH,
		"uiform_walkthrough_probe_exists": walkthrough_probe_exists,
		"next_step": "Run the UIForm walkthrough probe through Godot; headless mode validates safe composition degradation, while a display-backed run is required for visual FairyGUI proof."
	}

	print("S4_FIX_02_GDUNIT_PREFLIGHT " + JSON.stringify(report))
	if exit_code != 0:
		quit(exit_code)
		return

	await _run_uiform_walkthrough_probe(is_headless)


func _run_uiform_walkthrough_probe(is_headless: bool) -> void:
	await process_frame
	var root_node := get_root().get_node_or_null("GameFrameworkRoot")
	if root_node == null:
		_print_uiform_result("FAIL", is_headless, "autoload_missing", "UNAVAILABLE", "")
		quit(4)
		return

	if not root_node.has_method("CaptureRuntimeProbeLine"):
		_print_uiform_result("FAIL", is_headless, "probe_method_missing", "MISSING", "")
		quit(5)
		return

	var snapshot := ""
	var scene_path := ""
	for _i in range(240):
		await process_frame
		snapshot = str(root_node.CaptureRuntimeProbeLine())
		scene_path = ""
		if current_scene != null:
			scene_path = str(current_scene.scene_file_path)

		if snapshot.find(EXPECTED_PROCEDURE) >= 0 and scene_path == EXPECTED_SCENE_PATH:
			if not is_headless and _snapshot_has_uiform_route(snapshot):
				break
		if is_headless and _snapshot_has_expected_headless_degradation(snapshot, scene_path):
			break

	if is_headless:
		if _snapshot_has_expected_headless_degradation(snapshot, scene_path):
			_print_uiform_result("PASS_WITH_WARNINGS", true, "headless_composition_degraded_without_fallback", snapshot, scene_path)
			quit(0)
			return

		_print_uiform_result("FAIL", true, "headless_degradation_contract_missing", snapshot, scene_path)
		quit(6)
		return

	var core_ready := snapshot.find(EXPECTED_PROCEDURE) >= 0 and scene_path == EXPECTED_SCENE_PATH
	if not core_ready:
		_print_uiform_result("FAIL", is_headless, "default_flow_not_ready", snapshot, scene_path)
		quit(6)
		return

	if _snapshot_has_uiform_route(snapshot):
		_print_uiform_result("PASS", is_headless, "uiform_route_completed", snapshot, scene_path)
		quit(0)
		return

	_print_uiform_result("FAIL", is_headless, "uiform_route_missing", snapshot, scene_path)
	quit(7)


func _snapshot_has_uiform_route(snapshot: String) -> bool:
	return snapshot.find(EXPECTED_ROUTE) >= 0 and snapshot.find(EXPECTED_VISUAL_PATH) >= 0


func _snapshot_has_expected_headless_degradation(snapshot: String, scene_path: String) -> bool:
	return snapshot.find("boot_state=Booted") >= 0 \
		and snapshot.find(EXPECTED_HEADLESS_PROCEDURE) >= 0 \
		and snapshot.find(EXPECTED_HEADLESS_PROCEDURE_COUNT) >= 0 \
		and snapshot.find(EXPECTED_COMPOSITION_DIAGNOSTIC) >= 0 \
		and snapshot.find(FORBIDDEN_FALLBACK_DIAGNOSTIC) < 0 \
		and scene_path.is_empty()


func _print_uiform_result(status: String, is_headless: bool, reason: String, snapshot: String, scene_path: String) -> void:
	var report := {
		"scope": "FairyGUI UIForm GdUnit walkthrough probe",
		"status": status,
		"headless": is_headless,
		"reason": reason,
		"expected_route": "Loading -> Home -> Guide -> Home",
		"current_scene_path": scene_path,
		"snapshot": snapshot
	}
	print("GF_GDUNIT_UIFORM_WALKTHROUGH " + JSON.stringify(report))
