extends SceneTree

const EXPECTED_SCENE_PATH := "res://scenes/default/MainMenu.tscn"
const EXPECTED_PROCEDURE := "current_procedure_id=default.enter_main"
const EXPECTED_ROUTE := "recent_diagnostic_routes=fairygui-uiform"
const EXPECTED_VISUAL_PATH := "Loading -> Home -> Guide -> Home"
const EXPECTED_HEADLESS_PROCEDURE := "current_procedure_id=framework.idle"
const EXPECTED_HEADLESS_PROCEDURE_COUNT := "project_default_procedure_count=0"
const EXPECTED_COMPOSITION_DIAGNOSTIC := "gf.project_default.composition.default_flow_not_ready"
const FORBIDDEN_FALLBACK_DIAGNOSTIC := "gf.ui.adapter.unavailable"


func _initialize() -> void:
	call_deferred("_run_probe")


func _run_probe() -> void:
	await process_frame
	var is_headless := DisplayServer.get_name().to_lower() == "headless"
	var root_node := get_root().get_node_or_null("GameFrameworkRoot")
	if root_node == null:
		_print_result("FAIL", is_headless, "autoload_missing", "UNAVAILABLE", "")
		quit(2)
		return

	if not root_node.has_method("CaptureRuntimeProbeLine"):
		_print_result("FAIL", is_headless, "probe_method_missing", "MISSING", "")
		quit(3)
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
			_print_result("PASS_WITH_WARNINGS", true, "headless_composition_degraded_without_fallback", snapshot, scene_path)
			quit(0)
			return

		_print_result("FAIL", true, "headless_degradation_contract_missing", snapshot, scene_path)
		quit(4)
		return

	var core_ready := snapshot.find(EXPECTED_PROCEDURE) >= 0 and scene_path == EXPECTED_SCENE_PATH
	if not core_ready:
		_print_result("FAIL", is_headless, "default_flow_not_ready", snapshot, scene_path)
		quit(4)
		return

	if _snapshot_has_uiform_route(snapshot):
		_print_result("PASS", is_headless, "uiform_route_completed", snapshot, scene_path)
		quit(0)
		return

	_print_result("FAIL", is_headless, "uiform_route_missing", snapshot, scene_path)
	quit(5)


func _snapshot_has_uiform_route(snapshot: String) -> bool:
	return snapshot.find(EXPECTED_ROUTE) >= 0 and snapshot.find(EXPECTED_VISUAL_PATH) >= 0


func _snapshot_has_expected_headless_degradation(snapshot: String, scene_path: String) -> bool:
	return snapshot.find("boot_state=Booted") >= 0 \
		and snapshot.find(EXPECTED_HEADLESS_PROCEDURE) >= 0 \
		and snapshot.find(EXPECTED_HEADLESS_PROCEDURE_COUNT) >= 0 \
		and snapshot.find(EXPECTED_COMPOSITION_DIAGNOSTIC) >= 0 \
		and snapshot.find(FORBIDDEN_FALLBACK_DIAGNOSTIC) < 0 \
		and scene_path.is_empty()


func _print_result(status: String, is_headless: bool, reason: String, snapshot: String, scene_path: String) -> void:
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
