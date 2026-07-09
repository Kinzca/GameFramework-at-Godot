extends SceneTree

const MARKER := "GF_ENTITY_PACKEDSCENE_ADAPTER_PROBE"


func _initialize() -> void:
	call_deferred("_run_probe")


func _run_probe() -> void:
	var report := {
		"scope": "Entity PackedScene adapter Godot headless node lifecycle probe",
		"status": "RUNNING",
		"packed_scene_instantiated": false,
		"attached_to_parent": false,
		"detached_from_parent": false,
		"queued_for_deletion": false,
		"freed_after_frame": false
	}

	var source_root := Node.new()
	source_root.name = "EntityProbeActor"
	var source_child := Node.new()
	source_child.name = "EntityProbeChild"
	source_root.add_child(source_child)
	source_child.owner = source_root

	var packed_scene := PackedScene.new()
	var pack_error := packed_scene.pack(source_root)
	if pack_error != OK:
		_fail(report, "packed_scene_pack_failed", 11)
		return

	var approved_parent := Node.new()
	approved_parent.name = "ApprovedEntityParent"
	get_root().add_child(approved_parent)

	var instance := packed_scene.instantiate()
	if instance == null or not instance is Node:
		_fail(report, "packed_scene_instantiate_failed", 12)
		return

	report["packed_scene_instantiated"] = true
	approved_parent.add_child(instance)
	report["attached_to_parent"] = instance.get_parent() == approved_parent and instance.is_inside_tree()
	if not bool(report["attached_to_parent"]):
		_fail(report, "approved_parent_attach_failed", 13)
		return

	approved_parent.remove_child(instance)
	report["detached_from_parent"] = instance.get_parent() == null and not instance.is_inside_tree()
	if not bool(report["detached_from_parent"]):
		_fail(report, "parent_detach_failed", 14)
		return

	approved_parent.add_child(instance)
	instance.request_ready()
	approved_parent.remove_child(instance)
	instance.queue_free()
	report["queued_for_deletion"] = instance.is_queued_for_deletion()
	await process_frame
	report["freed_after_frame"] = not is_instance_valid(instance)

	if not bool(report["queued_for_deletion"]) or not bool(report["freed_after_frame"]):
		_fail(report, "queue_free_lifecycle_failed", 15)
		return

	source_root.free()
	approved_parent.queue_free()
	report["status"] = "PASS"
	report["reason"] = "packed_scene_parent_attach_detach_queue_free_verified"
	print(MARKER + " " + JSON.stringify(report))
	quit(0)


func _fail(report: Dictionary, reason: String, exit_code: int) -> void:
	report["status"] = "FAIL"
	report["reason"] = reason
	print(MARKER + " " + JSON.stringify(report))
	quit(exit_code)
