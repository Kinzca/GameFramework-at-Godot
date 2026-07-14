extends SceneTree

const MAX_BOOT_FRAMES := 600
const MAX_OPERATION_FRAMES := 240
const MAX_BRIDGE_FRAMES := 600


func _initialize() -> void:
	call_deferred("_run_probe")


func _run_probe() -> void:
	var phase := _user_argument("--gf-pd-phase=")
	var isolation_id := _user_argument("--gf-isolation-id=")
	var expected_user_root := _normalize_path(_user_argument("--gf-expected-user-root="))
	var temp_root := _normalize_path(_user_argument("--gf-temp-root="))
	if phase != "A" and phase != "B":
		_fail(phase, "phase_invalid", 2)
		return
	if not _is_safe_identifier(isolation_id):
		_fail(phase, "isolation_id_missing", 2)
		return
	if expected_user_root.is_empty() or not _is_descendant(expected_user_root, temp_root):
		_fail(phase, "expected_user_root_not_temp", 2)
		return
	var actual_user_root := _normalize_path(ProjectSettings.globalize_path("user://"))
	if actual_user_root != expected_user_root:
		_fail(phase, "user_namespace_mismatch", 2)
		return
	if DisplayServer.get_name().to_lower() == "headless":
		_fail(phase, "headless_forbidden", 2)
		return
	var version := Engine.get_version_info()
	if int(version.get("major", 0)) != 4 or int(version.get("minor", 0)) != 7:
		_fail(phase, "godot_version_mismatch", 2)
		return

	for _frame_index in range(MAX_BOOT_FRAMES + MAX_OPERATION_FRAMES * 2 + MAX_BRIDGE_FRAMES):
		await process_frame
	_fail(phase, "csharp_probe_timeout", 10)


func _user_argument(prefix: String) -> String:
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with(prefix):
			return argument.substr(prefix.length())
	return ""


func _normalize_path(value: String) -> String:
	return value.replace("\\", "/").simplify_path().trim_suffix("/")


func _is_descendant(path: String, parent: String) -> bool:
	return not parent.is_empty() and path.begins_with(parent + "/")


func _is_safe_identifier(value: String) -> bool:
	if value.is_empty() or value.length() > 64:
		return false
	for character_code in value.to_ascii_buffer():
		var is_ascii_letter := (character_code >= 65 and character_code <= 90) \
			or (character_code >= 97 and character_code <= 122)
		var is_ascii_digit := character_code >= 48 and character_code <= 57
		if not (is_ascii_letter or is_ascii_digit or character_code == 45 or character_code == 95):
			return false
	return true


func _fail(phase: String, reason: String, exit_code: int) -> void:
	print("GF_PD_CLOSURE:FAIL;phase=%s;reason=%s" % [phase, reason])
	quit(exit_code)
