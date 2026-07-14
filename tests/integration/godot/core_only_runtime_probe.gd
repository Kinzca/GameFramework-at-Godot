extends SceneTree

const EXPECTED_BOOT := "boot_state=Booted"
const EXPECTED_PROCEDURE := "current_procedure_id=framework.idle"
const EXPECTED_SERVICE_COUNT := "project_default_service_descriptor_count=0"
const EXPECTED_PROCEDURE_COUNT := "project_default_procedure_count=0"
const FORBIDDEN_DIAGNOSTIC_PREFIXES := [
	"gf.project_default",
	"gf.default_flow",
	"gf.ui.default_flow",
	"gf.audio.default_flow",
	"gf.input.default_flow",
]


func _initialize() -> void:
	call_deferred("_run_probe")


func _run_probe() -> void:
	await process_frame
	var isolation_id := _user_argument("--gf-isolation-id=")
	var expected_user_root := _normalize_path(_user_argument("--gf-expected-user-root="))
	var temp_root := _normalize_path(_user_argument("--gf-temp-root="))
	var godot_version := str(Engine.get_version_info().get("string", "unknown")).replace(";", "_")
	var display_server := DisplayServer.get_name()
	if not _is_safe_isolation_id(isolation_id):
		print("GF_CORE_ONLY_PROBE:FAIL;reason=isolation_id_invalid")
		quit(4)
		return
	if expected_user_root.is_empty() or not _is_descendant(expected_user_root, temp_root):
		print("GF_CORE_ONLY_PROBE:FAIL;reason=expected_user_root_not_temp")
		quit(5)
		return
	if _normalize_path(ProjectSettings.globalize_path("user://")) != expected_user_root:
		print("GF_CORE_ONLY_PROBE:FAIL;reason=user_namespace_not_isolated")
		quit(5)
		return
	if display_server.to_lower() != "headless":
		print("GF_CORE_ONLY_PROBE:FAIL;reason=headless_required;display_server=" + display_server)
		quit(6)
		return
	var version_info := Engine.get_version_info()
	if int(version_info.get("major", 0)) != 4 or int(version_info.get("minor", 0)) != 7:
		print("GF_CORE_ONLY_PROBE:FAIL;reason=godot_version_mismatch;godot=" + godot_version)
		quit(7)
		return

	var root_node := get_root().get_node_or_null("GameFrameworkRoot")
	if root_node == null or not root_node.has_method("CaptureRuntimeProbeLine"):
		print("GF_CORE_ONLY_PROBE:FAIL;reason=autoload_or_probe_missing")
		quit(2)
		return

	var snapshot := ""
	for _frame_index in range(240):
		await process_frame
		snapshot = str(root_node.CaptureRuntimeProbeLine())
		if _is_core_only_ready(snapshot):
			break

	if _is_core_only_ready(snapshot):
		print(
			"GF_CORE_ONLY_PROBE:PASS;godot=" + godot_version
			+ ";display_server=" + display_server
			+ ";isolation_id=" + isolation_id
			+ ";user_root_verified=true"
			+ ";" + snapshot
		)
		quit(0)
		return

	print("GF_CORE_ONLY_PROBE:FAIL;" + snapshot)
	quit(3)


func _is_core_only_ready(snapshot: String) -> bool:
	if snapshot.find(EXPECTED_BOOT) < 0 \
			or snapshot.find(EXPECTED_PROCEDURE) < 0 \
			or snapshot.find(EXPECTED_SERVICE_COUNT) < 0 \
			or snapshot.find(EXPECTED_PROCEDURE_COUNT) < 0:
		return false
	for prefix in FORBIDDEN_DIAGNOSTIC_PREFIXES:
		if snapshot.find(prefix) >= 0:
			return false
	return true


func _user_argument(prefix: String) -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with(prefix):
			return argument.substr(prefix.length())
	return ""


func _normalize_path(value: String) -> String:
	return value.replace("\\", "/").simplify_path().trim_suffix("/")


func _is_descendant(path: String, parent: String) -> bool:
	return not parent.is_empty() and path.begins_with(parent + "/")


func _is_safe_isolation_id(value: String) -> bool:
	if value.is_empty() or value.length() > 64:
		return false
	for character_code in value.to_ascii_buffer():
		var is_ascii_letter := (character_code >= 65 and character_code <= 90) \
			or (character_code >= 97 and character_code <= 122)
		var is_ascii_digit := character_code >= 48 and character_code <= 57
		if not (is_ascii_letter or is_ascii_digit or character_code == 45 or character_code == 95):
			return false
	return true
