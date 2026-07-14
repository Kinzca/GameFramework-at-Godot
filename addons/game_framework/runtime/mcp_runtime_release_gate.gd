extends Node
## Release-safe gate for the optional local Godot MCP runtime bridge.
##
## The third-party add-on is intentionally ignored by this reusable template.
## Development/editor runs may load it when installed and enabled, while release
## exports keep this Autoload inert and never load or process the bridge script.

const MCP_PLUGIN_CONFIG_PATH := "res://addons/godot_mcp/plugin.cfg"
const MCP_RUNTIME_SCRIPT_PATH := "res://addons/godot_mcp/runtime/mcp_runtime.gd"
const RELEASE_GATE_CONTRACT := "gf.mcp.release-gate.v1"

var _runtime_bridge: Node = null


func _enter_tree() -> void:
	if not OS.is_debug_build():
		process_mode = Node.PROCESS_MODE_DISABLED
		set_process(false)


func _ready() -> void:
	if not OS.is_debug_build() or not _is_mcp_plugin_enabled():
		return
	if not FileAccess.file_exists(MCP_RUNTIME_SCRIPT_PATH):
		push_warning("[Godot MCP] Development runtime bridge is not installed: %s" % MCP_RUNTIME_SCRIPT_PATH)
		return

	var runtime_script := load(MCP_RUNTIME_SCRIPT_PATH) as Script
	if runtime_script == null:
		push_warning("[Godot MCP] Development runtime bridge script could not be loaded.")
		return

	var runtime_instance := runtime_script.new() as Node
	if runtime_instance == null:
		push_warning("[Godot MCP] Development runtime bridge must extend Node.")
		return

	_runtime_bridge = runtime_instance
	_runtime_bridge.name = "DevelopmentBridge"
	add_child(_runtime_bridge)


func push_runtime_log(level: String, text: String) -> void:
	if _runtime_bridge != null and _runtime_bridge.has_method("push_runtime_log"):
		_runtime_bridge.call("push_runtime_log", level, text)


func is_runtime_bridge_available() -> bool:
	return _runtime_bridge != null and is_instance_valid(_runtime_bridge)


func _is_mcp_plugin_enabled() -> bool:
	var enabled_plugins: Variant = ProjectSettings.get_setting("editor_plugins/enabled", PackedStringArray())
	return enabled_plugins is PackedStringArray and enabled_plugins.has(MCP_PLUGIN_CONFIG_PATH)
