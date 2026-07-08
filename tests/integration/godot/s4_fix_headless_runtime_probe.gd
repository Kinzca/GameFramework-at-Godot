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
			if snapshot.find("current_procedure_id=default.enter_main") >= 0 and scene_path == "res://scenes/default/MainMenu.tscn":
				break

		print("GF_PROBE:snapshot=" + snapshot)
		print("GF_PROBE:current_scene_path=" + scene_path)
		if snapshot.find("current_procedure_id=default.enter_main") >= 0 and scene_path == "res://scenes/default/MainMenu.tscn":
			quit(0)
			return

		quit(4)
		return

	print("GF_PROBE:snapshot=MISSING")
	quit(3)
