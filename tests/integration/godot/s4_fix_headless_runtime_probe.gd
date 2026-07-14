extends SceneTree

func _initialize() -> void:
	call_deferred("_run_probe")

func _run_probe() -> void:
	await process_frame
	var root_node := get_root().get_node_or_null("GameFrameworkRoot")
	print("GF_PROBE:autoload_present=" + str(root_node != null))
	if root_node == null:
		print("GF_PROBE:snapshot=UNAVAILABLE")
		quit(2)
		return

	if root_node.has_method("CaptureRuntimeProbeLine"):
		var snapshot := ""
		var scene_path := ""
		for _i in range(120):
			await process_frame
			snapshot = str(root_node.CaptureRuntimeProbeLine())
			scene_path = ""
			if current_scene != null:
				scene_path = str(current_scene.scene_file_path)
			if _is_expected_headless_degraded_path(snapshot, scene_path):
				break

		print("GF_PROBE:snapshot=" + snapshot)
		print("GF_PROBE:current_scene_path=" + scene_path)
		if _is_expected_headless_degraded_path(snapshot, scene_path):
			print("GF_PROBE:verdict=HEADLESS_COMPOSITION_DEGRADED_WITHOUT_FALLBACK")
			quit(0)
			return

		quit(4)
		return

	print("GF_PROBE:snapshot=MISSING")
	quit(3)

func _is_expected_headless_degraded_path(snapshot: String, scene_path: String) -> bool:
	return snapshot.find("boot_state=Booted") >= 0 \
		and snapshot.find("current_procedure_id=framework.idle") >= 0 \
		and snapshot.find("project_default_procedure_count=0") >= 0 \
		and snapshot.find("gf.project_default.composition.default_flow_not_ready") >= 0 \
		and snapshot.find("gf.ui.adapter.unavailable") < 0 \
		and scene_path.is_empty()
