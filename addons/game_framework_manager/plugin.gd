@tool
extends EditorPlugin

const ADDON_MANIFEST_PATH = "res://framework.addons.json"
const SDK_MANIFEST_PATH = "res://platform_sdks.json"
const LOCK_PATH = "res://framework.addons.lock.json"
const CLI_PROJECT_PATH = "res://src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj"
const AI_CONFIG_PATH = "res://framework.ai.json"
const GODOT_MCP_ADDON_ID = "godot_mcp"
const DISPLAY_NAME = "GameFramework"
const CORE_AUTOLOAD_NAME = "GameFrameworkRoot"
const CORE_AUTOLOAD_PATH = "res://src/GameFramework.Runtime.Core/Runtime/GameFrameworkRoot.cs"
const CORE_AUTOLOAD_SETTING = "autoload/GameFrameworkRoot"

const CATEGORY_DEFS = [
	["Core", "core"],
	["Project Default", "project_default"],
	["Optional", "optional"],
	["Platform SDK", "platform_optional"]
]

var main_panel = null
var status_label = null
var tabs = null
var preview_dialog = null
var confirm_dialog = null
var pending_install_id = ""
var pending_install_category = ""
var pending_ai_args = []
var pending_ai_label = ""
var is_installing = false
var addons = []
var installed = {}
var ai_config = {}
var ai_status = {}


func _enter_tree():
	_load_full_manager()


func _exit_tree():
	if main_panel != null:
		main_panel.queue_free()
		main_panel = null


func _has_main_screen():
	return true


func _make_visible(visible):
	if main_panel != null:
		main_panel.visible = visible


func _get_plugin_name():
	return DISPLAY_NAME


func _get_plugin_icon():
	var base_control = get_editor_interface().get_base_control()
	if base_control.has_theme_icon("MainScreen", "EditorIcons"):
		return base_control.get_theme_icon("MainScreen", "EditorIcons")
	return base_control.get_theme_icon("Node", "EditorIcons")


func _load_full_manager():
	_read_state()

	var next_panel = MarginContainer.new()
	next_panel.name = DISPLAY_NAME
	next_panel.set_anchors_preset(Control.PRESET_FULL_RECT)
	next_panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	next_panel.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_apply_outer_margin(next_panel)

	var root = VBoxContainer.new()
	root.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	root.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_theme_constant_override("separation", 8)
	next_panel.add_child(root)

	root.add_child(_create_header())

	status_label = Label.new()
	status_label.text = _state_summary_text()
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(status_label)
	root.add_child(status_label)

	preview_dialog = AcceptDialog.new()
	preview_dialog.title = "Install Preview"
	next_panel.add_child(preview_dialog)

	confirm_dialog = ConfirmationDialog.new()
	confirm_dialog.title = "Install"
	confirm_dialog.dialog_text = "No install selected."
	confirm_dialog.confirmed.connect(_on_install_confirmed)
	next_panel.add_child(confirm_dialog)

	root.add_child(_create_category_actions())

	tabs = TabContainer.new()
	tabs.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_child(tabs)

	if main_panel != null:
		main_panel.queue_free()

	main_panel = next_panel
	get_editor_interface().get_editor_main_screen().add_child(main_panel)
	main_panel.visible = false
	_rebuild_tabs()


func _create_header():
	var header = HBoxContainer.new()
	header.add_theme_constant_override("separation", 8)

	var title = Label.new()
	title.text = DISPLAY_NAME
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)

	var refresh_button = Button.new()
	refresh_button.text = "Refresh"
	refresh_button.tooltip_text = "Reload local manifests and lock file."
	refresh_button.pressed.connect(_refresh_full_manager)
	header.add_child(refresh_button)

	return header


func _create_category_actions():
	var panel = PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 8)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 8)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 6)
	margin.add_child(box)

	var hint = Label.new()
	hint.text = "Category actions"
	_make_muted(hint)
	box.add_child(hint)

	var buttons = HBoxContainer.new()
	buttons.add_theme_constant_override("separation", 6)
	box.add_child(buttons)

	for category_def in CATEGORY_DEFS:
		var button = Button.new()
		button.text = "Install " + str(category_def[0])
		button.tooltip_text = "Download, extract, lock, and enable installable entries in this category."
		button.disabled = is_installing
		button.pressed.connect(_request_install_category.bind(str(category_def[1]), str(category_def[0])))
		buttons.add_child(button)

	return panel


func _refresh_full_manager():
	_read_state()
	_rebuild_tabs()
	if status_label != null:
		status_label.text = "Manifests refreshed. " + _state_summary_text()


func _read_state():
	addons = []
	installed = {}
	_read_manifest(ADDON_MANIFEST_PATH)
	_read_manifest(SDK_MANIFEST_PATH)
	_read_lock()
	_read_ai_config()
	_read_ai_status()


func _read_manifest(path):
	if not FileAccess.file_exists(path):
		return

	var text = FileAccess.get_file_as_string(path)
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		push_warning(DISPLAY_NAME + " could not parse manifest: " + path)
		return

	for addon in parsed.get("addons", []):
		if typeof(addon) == TYPE_DICTIONARY:
			addons.append(addon)


func _read_lock():
	if not FileAccess.file_exists(LOCK_PATH):
		return

	var text = FileAccess.get_file_as_string(LOCK_PATH)
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		return

	for entry in parsed.get("installed", []):
		if typeof(entry) == TYPE_DICTIONARY:
			installed[entry.get("id", "")] = entry


func _read_ai_config():
	ai_config = _default_ai_config()
	if not FileAccess.file_exists(AI_CONFIG_PATH):
		return

	var text = FileAccess.get_file_as_string(AI_CONFIG_PATH)
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		push_warning(DISPLAY_NAME + " could not parse AI config: " + AI_CONFIG_PATH)
		return

	for key in parsed.keys():
		ai_config[key] = parsed[key]


func _default_ai_config():
	return {
		"id": "ccgs",
		"name": "CCGS Universal",
		"repository_url": "https://github.com/Kinzca/CCGS_Universal_Version.git",
		"reference": "main",
		"upstream_path": ".ccgs-upstream",
		"core_path": ".ccgs-core",
		"data_path": "ccgs-data",
		"generated_paths": [
			".ccgs-core/",
			".ccgs-upstream/",
			"ccgs-data/",
			".agents/",
			".claude/",
			"AGENTS.md",
			"CLAUDE.md",
			"GEMINI.md",
			".cursorrules"
		]
	}


func _read_ai_status():
	var core_path = _globalize_project_path(str(ai_config.get("core_path", ".ccgs-core")))
	var upstream_path = _globalize_project_path(str(ai_config.get("upstream_path", ".ccgs-upstream")))
	var data_path = _globalize_project_path(str(ai_config.get("data_path", "ccgs-data")))

	var missing_ignore = _missing_ai_ignore_patterns()
	ai_status = {
		"upstream_exists": DirAccess.dir_exists_absolute(upstream_path),
		"core_exists": DirAccess.dir_exists_absolute(core_path),
		"init_script_exists": FileAccess.file_exists(core_path.path_join("init.sh")),
		"data_exists": DirAccess.dir_exists_absolute(data_path),
		"claude_entry_exists": FileAccess.file_exists(ProjectSettings.globalize_path("res://CLAUDE.md")),
		"gemini_entry_exists": FileAccess.file_exists(ProjectSettings.globalize_path("res://GEMINI.md")),
		"cursor_entry_exists": FileAccess.file_exists(ProjectSettings.globalize_path("res://.cursorrules")),
		"codex_entry_exists": FileAccess.file_exists(ProjectSettings.globalize_path("res://AGENTS.md")),
		"agents_bridge_exists": DirAccess.dir_exists_absolute(ProjectSettings.globalize_path("res://.agents")),
		"godot_mcp_installed": installed.has(GODOT_MCP_ADDON_ID),
		"godot_mcp_files_exist": DirAccess.dir_exists_absolute(ProjectSettings.globalize_path("res://addons/godot_mcp")),
		"ignore_rules_complete": missing_ignore.size() == 0,
		"missing_ignore_patterns": missing_ignore
	}


func _rebuild_tabs():
	if tabs == null:
		return

	var selected_tab = tabs.current_tab
	for child in tabs.get_children():
		tabs.remove_child(child)
		child.queue_free()

	for category_def in CATEGORY_DEFS:
		_add_category_tab(str(category_def[0]), str(category_def[1]))
	_add_ai_tab()
	_add_installed_tab()
	_add_validation_tab()

	if tabs.get_tab_count() > 0:
		tabs.current_tab = min(max(selected_tab, 0), tabs.get_tab_count() - 1)


func _add_category_tab(title, category):
	var scroll = _create_scroll_tab(title)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 8)
	scroll.add_child(list)

	var category_addons = _get_category_addons(category)
	list.add_child(_create_category_summary(title, category, category_addons))

	if category_addons.size() == 0:
		var empty = Label.new()
		empty.text = "No entries."
		_make_muted(empty)
		list.add_child(empty)
	else:
		for addon in category_addons:
			list.add_child(_create_addon_row(addon))

	tabs.add_child(scroll)


func _create_category_summary(title, category, category_addons):
	var panel = PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 8)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 8)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 5)
	margin.add_child(box)

	var top = HBoxContainer.new()
	top.add_theme_constant_override("separation", 6)
	box.add_child(top)

	var label = Label.new()
	label.text = title
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(label)

	var category_action = Button.new()
	category_action.text = "Install Category"
	category_action.disabled = is_installing
	category_action.pressed.connect(_request_install_category.bind(category, title))
	top.add_child(category_action)

	var summary = Label.new()
	summary.text = _category_summary_text(category_addons)
	_make_muted(summary)
	box.add_child(summary)

	return panel


func _create_addon_row(addon):
	var panel = PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 7)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 7)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 4)
	margin.add_child(box)

	var top = HBoxContainer.new()
	top.add_theme_constant_override("separation", 6)
	box.add_child(top)

	var id = str(addon.get("id", ""))
	var name = Label.new()
	name.text = "%s  %s" % [str(addon.get("name", id)), _status_badge(addon)]
	name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(name)

	var action = Button.new()
	if _is_zip(addon):
		action.text = "Update" if installed.has(id) else "Install"
		action.tooltip_text = "Download, extract, update lock file, and enable plugin when required."
		action.disabled = is_installing
	else:
		action.text = "Manual"
		action.tooltip_text = "Show manual setup requirements."
	action.pressed.connect(_request_addon_action.bind(addon))
	top.add_child(action)

	var docs = Button.new()
	docs.text = "Docs"
	docs.disabled = str(addon.get("documentation_url", "")) == ""
	docs.pressed.connect(_open_docs.bind(str(addon.get("documentation_url", ""))))
	top.add_child(docs)

	var meta = Label.new()
	meta.text = _shorten("%s | %s | %s | %s" % [
		_short_version(addon),
		str(addon.get("kind", "")),
		str(addon.get("source_kind", "")),
		str(addon.get("target_path", ""))
	], 96)
	_make_muted(meta)
	box.add_child(meta)

	var description = str(addon.get("description", ""))
	if description != "":
		var desc = Label.new()
		desc.text = _shorten(description, 110)
		desc.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		box.add_child(desc)

	var manual = addon.get("manual_requirements", [])
	if typeof(manual) == TYPE_ARRAY and manual.size() > 0:
		var manual_label = Label.new()
		manual_label.text = _shorten("Manual: " + _join_array(manual, ", "), 120)
		manual_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_make_muted(manual_label)
		box.add_child(manual_label)

	return panel


func _add_ai_tab():
	var scroll = _create_scroll_tab("AI")

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 8)
	scroll.add_child(list)

	list.add_child(_create_info_panel(
		str(ai_config.get("name", "AI Framework")),
		"Source: %s | Reference: %s | Data: %s" % [
			str(ai_config.get("repository_url", "")),
			str(ai_config.get("reference", "")),
			str(ai_config.get("data_path", "ccgs-data"))
		]
	))

	list.add_child(_create_info_panel("Current setup state", _ai_status_text()))
	list.add_child(_create_info_panel("Next recommended action", _ai_next_step_text()))
	list.add_child(_create_ai_actions_panel())
	list.add_child(_create_info_panel("Ignored output", _ai_ignore_text()))

	tabs.add_child(scroll)


func _create_ai_actions_panel():
	var box = VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 6)

	var title = Label.new()
	title.text = "AI initialization workflow"
	box.add_child(title)

	var core_ready = bool(ai_status.get("init_script_exists", false))
	var data_ready = bool(ai_status.get("data_exists", false))
	var entry_ready = _any_ai_entry_exists()
	var godot_mcp_entry = _find_addon(GODOT_MCP_ADDON_ID)
	var godot_mcp_installable = godot_mcp_entry != null and _is_zip(godot_mcp_entry)
	var godot_mcp_installed = bool(ai_status.get("godot_mcp_installed", false))

	box.add_child(_create_ai_step_panel(
		"1. Install or update the AI framework",
		"Download or update the configured CCGSAI source, then copy .ccgs-core into this local project. This is the first required step.",
		"Complete" if core_ready else "Required first",
		[
			{
				"title": "Install / Update Core",
				"body": "Creates or refreshes .ccgs-upstream and .ccgs-core, then forces DATA_DIR to ccgs-data.",
				"button": "Install / Update",
				"args": ["ai-install-core"],
				"dialog_title": "Install or Update CCGSAI Core",
				"confirm": "This downloads or updates the configured AI framework source and refreshes the local .ccgs-core folder. Generated output is ignored by git.",
				"status": "Installing AI core",
				"enabled": true
			},
			{
				"title": "Check Current State",
				"body": "Runs validation without generating framework data or AI entry files.",
				"button": "Validate",
				"args": ["ai-validate"],
				"dialog_title": "Validate AI Setup",
				"confirm": "Run AI setup validation and show the command output in the status bar.",
				"status": "Validating AI setup",
				"enabled": true
			}
		]
	))

	box.add_child(_create_ai_step_panel(
		"2. Initialize the project data framework",
		"Create or repair the local ccgs-data directory skeleton. This is project-local user output and remains ignored by git.",
		"Complete" if data_ready else ("Ready" if core_ready else "Waiting for step 1"),
		[
			{
				"title": "Initialize ccgs-data",
				"body": "Runs .ccgs-core/init.sh with DATA_DIR=ccgs-data to prepare design, production, QA, and project-doc folders.",
				"button": "Initialize Data",
				"args": ["ai-verify-data"],
				"dialog_title": "Initialize ccgs-data",
				"confirm": "Run .ccgs-core/init.sh to create or repair the local ccgs-data skeleton. This output is local project state and is ignored by git.",
				"status": "Initializing ccgs-data",
				"enabled": core_ready
			}
		]
	))

	box.add_child(_create_ai_step_panel(
		"3. Generate the entry for the AI tool you use",
		"Choose only the tools used by this developer or generate all entries for a shared local workspace. These files are intentionally not committed.",
		"At least one entry exists" if entry_ready else ("Choose a tool" if data_ready else "Waiting for step 2"),
		[
			{
				"title": "Claude Code",
				"body": "Generates CLAUDE.md and the .claude bridge for Claude Code users.",
				"button": "Claude",
				"args": ["ai-gen-entry", "claude"],
				"dialog_title": "Generate Claude Entry",
				"confirm": "Generate CLAUDE.md and .claude bridge files for this local user. These files are ignored by git.",
				"status": "Generating Claude entry",
				"enabled": data_ready
			},
			{
				"title": "Gemini",
				"body": "Generates GEMINI.md with the universal AI bootstrap context.",
				"button": "Gemini",
				"args": ["ai-gen-entry", "gemini"],
				"dialog_title": "Generate Gemini Entry",
				"confirm": "Generate GEMINI.md for this local user. This file is ignored by git.",
				"status": "Generating Gemini entry",
				"enabled": data_ready
			},
			{
				"title": "Cursor",
				"body": "Generates .cursorrules for Cursor workspace guidance.",
				"button": "Cursor",
				"args": ["ai-gen-entry", "cursor"],
				"dialog_title": "Generate Cursor Entry",
				"confirm": "Generate .cursorrules for this local user. This file is ignored by git.",
				"status": "Generating Cursor entry",
				"enabled": data_ready
			},
			{
				"title": "Codex",
				"body": "Generates AGENTS.md and the .agents bridge for Codex users.",
				"button": "Codex",
				"args": ["ai-gen-entry", "codex"],
				"dialog_title": "Generate Codex Entry",
				"confirm": "Generate AGENTS.md and .agents bridge files for this local user. These files are ignored by git.",
				"status": "Generating Codex entry",
				"enabled": data_ready
			},
			{
				"title": "All supported entries",
				"body": "Generates Claude, Gemini, Cursor, and Codex entries in one pass.",
				"button": "Generate All",
				"args": ["ai-gen-entry", "all"],
				"dialog_title": "Generate All AI Entries",
				"confirm": "Generate local Claude, Gemini, Cursor, and Codex entry files. These files are user-specific and ignored by git.",
				"status": "Generating AI entries",
				"enabled": data_ready
			}
		]
	))

	box.add_child(_create_ai_step_panel(
		"4. Optional Codex local skill mapping",
		"This step is only for Codex users who want CCGS workflows exposed as local Codex Skills. It writes to the user's Codex home, not this repository.",
		"Optional",
		[
			{
				"title": "Codex Skills",
				"body": "Maps CCGS workflows into the current user's Codex skills directory. Restart Codex after running it.",
				"button": "Link Skills",
				"args": ["ai-link-codex-skills"],
				"dialog_title": "Link Codex Skills",
				"confirm": "Map CCGS workflows into the current user's Codex skills directory. This writes outside the project under the user's Codex home.",
				"status": "Linking Codex skills",
				"enabled": core_ready
			}
		]
	))

	box.add_child(_create_ai_step_panel(
		"5. Optional Godot MCP editor plugin",
		"Install the Godot MCP editor bridge so MCP-compatible AI clients can connect to this Godot project. AI client server configuration remains per-user outside this repository.",
		"Installed" if godot_mcp_installed else ("Ready" if godot_mcp_installable else "Source not configured"),
		[
			{
				"title": "Godot MCP",
				"body": "Downloads the pinned Godot MCP add-on into addons/godot_mcp and enables the godot_mcp editor plugin after install.",
				"button": "Update MCP" if godot_mcp_installed else "Install MCP",
				"addon_id": GODOT_MCP_ADDON_ID,
				"dialog_title": "Install Godot MCP",
				"confirm": "Install the pinned Godot MCP editor plugin into addons/godot_mcp and enable it in this Godot project. The AI client MCP server setup still needs to be configured per user.",
				"enabled": godot_mcp_installable
			}
		]
	))

	var note = Label.new()
	note.text = "Follow the steps from top to bottom. The repository stores only this initializer; AI workspaces and generated entry files are per-user local output."
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(note)
	box.add_child(note)

	return box


func _create_ai_step_panel(step_title, detail, state_text, actions):
	var panel = PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 7)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 7)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 5)
	margin.add_child(box)

	var header = HBoxContainer.new()
	header.add_theme_constant_override("separation", 6)
	box.add_child(header)

	var title = Label.new()
	title.text = step_title
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)

	var state = Label.new()
	state.text = state_text
	_make_muted(state)
	header.add_child(state)

	var body = Label.new()
	body.text = detail
	body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(body)
	box.add_child(body)

	for action in actions:
		box.add_child(_create_ai_action_row(action))

	return panel


func _create_ai_action_row(action):
	var row = HBoxContainer.new()
	row.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_theme_constant_override("separation", 8)

	var text_box = VBoxContainer.new()
	text_box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(text_box)

	var title = Label.new()
	title.text = str(action.get("title", "Action"))
	text_box.add_child(title)

	var body = Label.new()
	body.text = str(action.get("body", ""))
	body.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(body)
	text_box.add_child(body)

	if action.has("addon_id"):
		row.add_child(_create_ai_addon_button(
			str(action.get("button", "Install")),
			str(action.get("addon_id", "")),
			str(action.get("dialog_title", "Install Add-on")),
			str(action.get("confirm", "")),
			bool(action.get("enabled", true))
		))
	else:
		row.add_child(_create_ai_button(
			str(action.get("button", "Run")),
			action.get("args", []),
			str(action.get("dialog_title", "Run AI Action")),
			str(action.get("confirm", "")),
			str(action.get("status", "Running AI action")),
			bool(action.get("enabled", true))
		))

	return row


func _create_ai_addon_button(text, addon_id, title, confirm_text, enabled = true):
	var addon = _find_addon(addon_id)
	var installable = addon != null and _is_zip(addon)
	var button = Button.new()
	button.text = text
	button.tooltip_text = confirm_text if enabled and installable else "Configure an installable manifest source first. " + confirm_text
	button.disabled = is_installing or not enabled or not installable
	button.custom_minimum_size = Vector2(150, 0)
	button.pressed.connect(_request_ai_addon_action.bind(addon_id, title, confirm_text))
	return button


func _create_ai_button(text, command_args, title, confirm_text, label, enabled = true):
	var button = Button.new()
	button.text = text
	button.tooltip_text = confirm_text if enabled else "Complete the previous required step first. " + confirm_text
	button.disabled = is_installing or not enabled
	button.custom_minimum_size = Vector2(150, 0)
	button.pressed.connect(_request_ai_action.bind(command_args, title, confirm_text, label))
	return button


func _add_installed_tab():
	var scroll = _create_scroll_tab("Installed")

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 8)
	scroll.add_child(list)

	if installed.size() == 0:
		list.add_child(_create_info_panel("No installed entries recorded.", "The lock file is empty, so every manifest entry is currently treated as not installed."))
	else:
		for key in installed.keys():
			var entry = installed[key]
			list.add_child(_create_info_panel(
				str(entry.get("id", key)),
				_shorten("%s -> %s" % [str(entry.get("version", "")), str(entry.get("target_path", ""))], 120)
			))

	tabs.add_child(scroll)


func _add_validation_tab():
	var scroll = _create_scroll_tab("Validation")

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 8)
	scroll.add_child(list)

	var manual_count = 0
	for addon in addons:
		if str(addon.get("source_kind", "")) == "manual" and not installed.has(str(addon.get("id", ""))):
			manual_count += 1

	list.add_child(_create_info_panel(
		"Manifest summary",
		"%d entries loaded, %d installed, %d manual setup entries." % [addons.size(), installed.size(), manual_count]
	))

	list.add_child(_create_info_panel(
		"AI setup summary",
		_ai_status_text()
	))

	var core_autoload_status = _core_autoload_status_text()
	list.add_child(_create_info_panel(
		"Core Autoload",
		core_autoload_status
	))

	if manual_count > 0:
		list.add_child(_create_info_panel(
			"Manual setup required",
			"Manual entries are shown as configuration previews until an exact source URL or SDK adapter is added."
		))
	elif core_autoload_status.begins_with("Error:"):
		list.add_child(_create_info_panel(
			"Core setup required",
			"Fix the Core Autoload error before treating validation as ready."
		))
	else:
		list.add_child(_create_info_panel("Ready", "No manifest validation notices were found."))

	tabs.add_child(scroll)


func _create_scroll_tab(title):
	var scroll = ScrollContainer.new()
	scroll.name = title
	scroll.set_anchors_preset(Control.PRESET_FULL_RECT)
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	return scroll


func _create_info_panel(title, body):
	var panel = PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 7)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 7)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 4)
	margin.add_child(box)

	var title_label = Label.new()
	title_label.text = title
	box.add_child(title_label)

	var body_label = Label.new()
	body_label.text = body
	body_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(body_label)
	box.add_child(body_label)

	return panel


func _request_addon_action(addon):
	if not _is_zip(addon):
		_preview_addon_install(addon)
		return

	if is_installing:
		_set_status("Install is already running.")
		return

	var id = str(addon.get("id", ""))
	pending_install_id = id
	pending_install_category = ""

	var mode = "Update" if installed.has(id) else "Install"
	confirm_dialog.title = mode + " " + str(addon.get("name", id))
	confirm_dialog.dialog_text = _addon_install_confirm_text(addon, mode)
	confirm_dialog.popup_centered()


func _request_ai_action(command_args, title, confirm_text, label):
	if is_installing:
		_set_status("Install is already running.")
		return

	pending_install_id = ""
	pending_install_category = ""
	pending_ai_args = command_args.duplicate()
	pending_ai_label = label
	confirm_dialog.title = title
	confirm_dialog.dialog_text = confirm_text
	confirm_dialog.popup_centered()


func _request_ai_addon_action(addon_id, title, confirm_text):
	if is_installing:
		_set_status("Install is already running.")
		return

	var addon = _find_addon(addon_id)
	if addon == null:
		_set_status("AI add-on was not found in the manifest: " + addon_id)
		return

	if not _is_zip(addon):
		_preview_addon_install(addon)
		return

	pending_install_id = addon_id
	pending_install_category = ""
	pending_ai_args = []
	pending_ai_label = ""

	var mode = "Update" if installed.has(addon_id) else "Install"
	confirm_dialog.title = title
	confirm_dialog.dialog_text = confirm_text + "\n\n" + _addon_install_confirm_text(addon, mode)
	confirm_dialog.popup_centered()


func _request_install_category(category, title):
	if is_installing:
		_set_status("Install is already running.")
		return

	var installable = _get_installable_category_addons(category)
	if installable.size() == 0:
		_preview_category(category, title)
		return

	pending_install_id = ""
	pending_install_category = category
	confirm_dialog.title = "Install " + title
	confirm_dialog.dialog_text = _category_install_confirm_text(category, title)
	confirm_dialog.popup_centered()


func _on_install_confirmed():
	if pending_install_id != "":
		var addon_id = pending_install_id
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		_run_cli_install_addon(addon_id)
		return

	if pending_install_category != "":
		var category = pending_install_category
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		_run_cli_install_category(category)
		return

	if pending_ai_args.size() > 0:
		var command_args = pending_ai_args.duplicate()
		var label = pending_ai_label
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		_run_cli_ai(command_args, label)


func _run_cli_install_addon(addon_id):
	var addon = _find_addon(addon_id)
	var entries = []
	if addon != null:
		entries.append(addon)

	_run_cli_install(["install-addon", addon_id], "Installing " + addon_id, entries)


func _run_cli_install_category(category):
	var entries = _get_installable_category_addons(category)
	_run_cli_install(["install-category", category], "Installing category " + category, entries)


func _run_cli_install(command_args, label, installable_entries):
	if is_installing:
		_set_status("Install is already running.")
		return

	is_installing = true
	_rebuild_tabs()
	_set_status(label + "...")

	var output = []
	var args = PackedStringArray()
	args.append("run")
	args.append("--project")
	args.append(ProjectSettings.globalize_path(CLI_PROJECT_PATH))
	args.append("--")
	args.append(ProjectSettings.globalize_path("res://"))
	for value in command_args:
		args.append(str(value))

	var exit_code = OS.execute("dotnet", args, output, true)
	_read_state()

	var enabled_count = 0
	var core_autoload_changed = false
	if exit_code == 0:
		if _install_includes_core_boundary(command_args):
			core_autoload_changed = _ensure_core_autoload()
		enabled_count = _enable_installed_plugins(installable_entries)
		_refresh_editor_filesystem()

	is_installing = false
	_rebuild_tabs()

	var output_text = _shorten(_join_array(output, "\n").strip_edges(), 260)
	if exit_code == 0:
		var enabled_text = ""
		if enabled_count > 0:
			enabled_text = " Enabled %d plugin(s)." % enabled_count
		if core_autoload_changed:
			enabled_text += " Core Autoload ensured."
		_set_status(label + " complete." + enabled_text + " " + _state_summary_text())
	else:
		if output_text == "":
			output_text = "dotnet command failed with exit code " + str(exit_code) + "."
		_set_status(label + " failed. " + output_text)


func _run_cli_ai(command_args, label):
	if is_installing:
		_set_status("Install is already running.")
		return

	is_installing = true
	_rebuild_tabs()
	_set_status(label + "...")

	var output = []
	var args = PackedStringArray()
	args.append("run")
	args.append("--project")
	args.append(ProjectSettings.globalize_path(CLI_PROJECT_PATH))
	args.append("--")
	args.append(ProjectSettings.globalize_path("res://"))
	for value in command_args:
		args.append(str(value))

	var exit_code = OS.execute("dotnet", args, output, true)
	_read_state()

	if exit_code == 0:
		_refresh_editor_filesystem()

	is_installing = false
	_rebuild_tabs()

	var output_text = _shorten(_join_array(output, "\n").strip_edges(), 320)
	if exit_code == 0:
		_set_status(label + " complete. " + output_text)
	else:
		if output_text == "":
			output_text = "dotnet command failed with exit code " + str(exit_code) + "."
		_set_status(label + " failed. " + output_text)


func _enable_installed_plugins(entries):
	var enabled_count = 0
	for addon in entries:
		var id = str(addon.get("id", ""))
		if not installed.has(id):
			continue
		if not bool(addon.get("enable_plugin", false)):
			continue

		var plugin_name = str(addon.get("plugin_name", ""))
		if plugin_name == "":
			continue

		get_editor_interface().set_plugin_enabled(plugin_name, true)
		enabled_count += 1

	if enabled_count > 0:
		ProjectSettings.save()

	return enabled_count


func _install_includes_core_boundary(command_args):
	if command_args.size() < 2:
		return false
	return str(command_args[0]) == "install-category" and str(command_args[1]) == "core"


func _ensure_core_autoload():
	if not FileAccess.file_exists(CORE_AUTOLOAD_PATH):
		push_warning(DISPLAY_NAME + " cannot register " + CORE_AUTOLOAD_NAME + "; missing script: " + CORE_AUTOLOAD_PATH)
		return false

	if ProjectSettings.has_setting(CORE_AUTOLOAD_SETTING):
		var current = str(ProjectSettings.get_setting(CORE_AUTOLOAD_SETTING))
		if current == "*" + CORE_AUTOLOAD_PATH:
			return false
		remove_autoload_singleton(CORE_AUTOLOAD_NAME)

	add_autoload_singleton(CORE_AUTOLOAD_NAME, CORE_AUTOLOAD_PATH)
	ProjectSettings.save()
	return true


func _core_autoload_status_text():
	if not FileAccess.file_exists(CORE_AUTOLOAD_PATH):
		return "Error: %s script is missing at %s." % [CORE_AUTOLOAD_NAME, CORE_AUTOLOAD_PATH]

	if not ProjectSettings.has_setting(CORE_AUTOLOAD_SETTING):
		return "Error: %s is missing. Run Install Core or core-ensure-autoload." % [CORE_AUTOLOAD_NAME]

	var raw_value = str(ProjectSettings.get_setting(CORE_AUTOLOAD_SETTING))
	var enabled = raw_value.begins_with("*")
	var path = raw_value.substr(1) if enabled else raw_value
	if path != CORE_AUTOLOAD_PATH:
		return "Error: %s points to %s. Expected %s." % [CORE_AUTOLOAD_NAME, path, CORE_AUTOLOAD_PATH]

	if not enabled:
		return "Error: %s exists but is disabled. Expected enabled value *%s." % [CORE_AUTOLOAD_NAME, CORE_AUTOLOAD_PATH]

	return "Ready: %s is enabled at %s. Default UI/audio/input/camera/sample scene Autoloads are not required for this check." % [CORE_AUTOLOAD_NAME, CORE_AUTOLOAD_PATH]


func _refresh_editor_filesystem():
	var filesystem = get_editor_interface().get_resource_filesystem()
	if filesystem != null:
		filesystem.scan()


func _preview_addon_install(addon):
	var header = "Install preview" if _is_zip(addon) else "Manual setup preview"
	var lines = []
	lines.append("%s: %s" % [header, str(addon.get("name", addon.get("id", "")))])
	lines.append("Version: " + str(addon.get("version", "")))
	lines.append("Type: %s / %s" % [str(addon.get("kind", "")), str(addon.get("source_kind", ""))])
	lines.append("Target: " + str(addon.get("target_path", "")))

	if _is_zip(addon):
		lines.append("Source: " + str(addon.get("source_url", "")))
		lines.append("")
		lines.append("This entry can be installed with the C# CLI installer from the Install button.")
	else:
		var manual = addon.get("manual_requirements", [])
		lines.append("")
		lines.append("This entry is manual because the framework does not yet have a pinned downloadable package for it.")
		if typeof(manual) == TYPE_ARRAY and manual.size() > 0:
			lines.append("")
			lines.append("Required setup:")
			for requirement in manual:
				lines.append("- " + str(requirement))

	_show_preview(_join_array(lines, "\n"))


func _preview_core_install():
	_preview_category("core", "Core")


func _preview_category(category, title):
	var installable = []
	var manual = []
	var already_installed = []

	for addon in _get_category_addons(category):
		var line = "- %s [%s] -> %s" % [
			str(addon.get("name", addon.get("id", ""))),
			_short_version(addon),
			str(addon.get("target_path", ""))
		]
		if installed.has(str(addon.get("id", ""))):
			already_installed.append(line)
		elif _is_zip(addon):
			installable.append(line)
		else:
			manual.append(line)

	var lines = []
	lines.append(title + " preview")
	lines.append("")

	if installable.size() > 0:
		lines.append("Installable zip entries:")
		for line in installable:
			lines.append(line)
	else:
		lines.append("Installable zip entries: none")

	if manual.size() > 0:
		lines.append("")
		lines.append("Manual or SDK configuration entries:")
		for line in manual:
			lines.append(line)

	if already_installed.size() > 0:
		lines.append("")
		lines.append("Already installed:")
		for line in already_installed:
			lines.append(line)

	lines.append("")
	lines.append("This is a preview. Manual entries need a pinned source URL, SDK adapter, or account-specific configuration before one-click install is possible.")
	_show_preview(_join_array(lines, "\n"))


func _addon_install_confirm_text(addon, mode):
	var lines = []
	lines.append("%s: %s" % [mode, str(addon.get("name", addon.get("id", "")))])
	lines.append("Version: " + str(addon.get("version", "")))
	lines.append("Source: " + str(addon.get("source_url", "")))
	lines.append("Target: " + str(addon.get("target_path", "")))
	lines.append("Enable plugin: " + str(addon.get("enable_plugin", false)))
	lines.append("")
	lines.append("The installer will download the zip, safely extract it, replace the target directory, update framework.addons.lock.json, and enable the plugin when required.")
	lines.append("")
	lines.append("Existing files in the target directory may be overwritten.")
	return _join_array(lines, "\n")


func _category_install_confirm_text(category, title):
	var lines = []
	var installable = _get_installable_category_addons(category)
	var manual = _get_manual_category_addons(category)

	lines.append("Install " + title)
	lines.append("")
	lines.append("Installable zip entries:")
	for addon in installable:
		lines.append("- %s [%s] -> %s" % [
			str(addon.get("name", addon.get("id", ""))),
			_short_version(addon),
			str(addon.get("target_path", ""))
		])

	if manual.size() > 0:
		lines.append("")
		lines.append("Manual entries skipped:")
		for addon in manual:
			lines.append("- %s -> %s" % [
				str(addon.get("name", addon.get("id", ""))),
				str(addon.get("target_path", ""))
			])

	lines.append("")
	lines.append("The installer will process installable entries one by one. Existing target directories may be overwritten.")
	return _join_array(lines, "\n")


func _show_preview(text):
	if preview_dialog != null:
		preview_dialog.dialog_text = text
		preview_dialog.popup_centered()


func _open_docs(url):
	if url != "":
		OS.shell_open(url)


func _set_status(text):
	if status_label != null:
		status_label.text = text


func _get_category_addons(category):
	var result = []
	for addon in addons:
		if str(addon.get("category", "")) == category:
			result.append(addon)
	return result


func _find_addon(addon_id):
	for addon in addons:
		if str(addon.get("id", "")) == addon_id:
			return addon
	return null


func _get_installable_category_addons(category):
	var result = []
	for addon in _get_category_addons(category):
		if _is_zip(addon):
			result.append(addon)
	return result


func _get_manual_category_addons(category):
	var result = []
	for addon in _get_category_addons(category):
		if not _is_zip(addon):
			result.append(addon)
	return result


func _category_summary_text(category_addons):
	var zip_count = 0
	var manual_count = 0
	var installed_count = 0

	for addon in category_addons:
		if _is_zip(addon):
			zip_count += 1
		else:
			manual_count += 1

		if installed.has(str(addon.get("id", ""))):
			installed_count += 1

	return "%d entries | %d installable | %d manual | %d installed" % [
		category_addons.size(),
		zip_count,
		manual_count,
		installed_count
	]


func _ai_status_text():
	var lines = []
	lines.append("Upstream: " + _present_text(bool(ai_status.get("upstream_exists", false))) + " (" + str(ai_config.get("upstream_path", ".ccgs-upstream")) + ")")
	lines.append("Core: " + _present_text(bool(ai_status.get("core_exists", false))) + " (" + str(ai_config.get("core_path", ".ccgs-core")) + ")")
	lines.append("init.sh: " + _present_text(bool(ai_status.get("init_script_exists", false))))
	lines.append("Data: " + _present_text(bool(ai_status.get("data_exists", false))) + " (" + str(ai_config.get("data_path", "ccgs-data")) + ")")
	lines.append("Entries: " + _ai_entry_state_text())
	lines.append("Godot MCP plugin: " + _present_text(bool(ai_status.get("godot_mcp_installed", false))) + " (addons/godot_mcp)")
	lines.append("Ignore rules: " + ("complete" if bool(ai_status.get("ignore_rules_complete", false)) else "incomplete"))
	return _join_array(lines, "\n")


func _ai_next_step_text():
	if not bool(ai_status.get("ignore_rules_complete", false)):
		return "Fix .gitignore first so generated AI workspaces stay local to each user."
	if not bool(ai_status.get("init_script_exists", false)):
		return "Run step 1: Install / Update Core."
	if not bool(ai_status.get("data_exists", false)):
		return "Run step 2: Initialize Data."
	if not _any_ai_entry_exists():
		return "Run step 3: choose the entry for the AI tool you use."
	if not bool(ai_status.get("godot_mcp_installed", false)):
		return "AI initialization is ready. Run step 5 only if this project should expose a Godot MCP editor bridge."
	return "AI initialization is ready. Run Validate after changes, or use optional Codex skill mapping only if this user needs Codex Skills."


func _ai_entry_state_text():
	var entries = []
	entries.append("Claude " + _present_text(bool(ai_status.get("claude_entry_exists", false))))
	entries.append("Gemini " + _present_text(bool(ai_status.get("gemini_entry_exists", false))))
	entries.append("Cursor " + _present_text(bool(ai_status.get("cursor_entry_exists", false))))
	entries.append("Codex " + _present_text(bool(ai_status.get("codex_entry_exists", false))))
	if bool(ai_status.get("agents_bridge_exists", false)):
		entries.append(".agents present")
	return _join_array(entries, ", ")


func _any_ai_entry_exists():
	return (
		bool(ai_status.get("claude_entry_exists", false))
		or bool(ai_status.get("gemini_entry_exists", false))
		or bool(ai_status.get("cursor_entry_exists", false))
		or bool(ai_status.get("codex_entry_exists", false))
	)


func _ai_ignore_text():
	var generated_paths = ai_config.get("generated_paths", [])
	var missing = ai_status.get("missing_ignore_patterns", [])
	var lines = []
	lines.append("Generated paths are local user output and should not be committed.")
	lines.append("Configured: " + _join_array(generated_paths, ", "))
	if typeof(missing) == TYPE_ARRAY and missing.size() > 0:
		lines.append("Missing from .gitignore: " + _join_array(missing, ", "))
	else:
		lines.append(".gitignore covers every configured generated path.")
	return _join_array(lines, "\n")


func _missing_ai_ignore_patterns():
	var generated_paths = ai_config.get("generated_paths", [])
	var existing = {}
	if FileAccess.file_exists("res://.gitignore"):
		var text = FileAccess.get_file_as_string("res://.gitignore")
		for line in text.split("\n"):
			var trimmed = str(line).strip_edges()
			if trimmed == "" or trimmed.begins_with("#"):
				continue
			existing[trimmed] = true

	var missing = []
	if typeof(generated_paths) == TYPE_ARRAY:
		for path in generated_paths:
			var pattern = str(path).replace("\\", "/").strip_edges()
			if pattern != "" and not existing.has(pattern):
				missing.append(pattern)
	return missing


func _present_text(value):
	return "present" if value else "missing"


func _globalize_project_path(path):
	var normalized = str(path).replace("\\", "/")
	if normalized.begins_with("res://"):
		return ProjectSettings.globalize_path(normalized)
	return ProjectSettings.globalize_path("res://" + normalized)


func _state_summary_text():
	return "%d manifest entries loaded, %d installed in lock file." % [addons.size(), installed.size()]


func _status_badge(addon):
	if installed.has(str(addon.get("id", ""))):
		return "[Installed]"
	if _is_zip(addon):
		return "[Ready]"
	return "[Manual]"


func _is_zip(addon):
	return str(addon.get("source_kind", "")) == "zip"


func _short_version(addon):
	var version = str(addon.get("version", ""))
	if version == "":
		return "unknown"
	if version == "manual":
		return "manual"
	if version.length() > 12:
		return version.substr(0, 8)
	return version


func _shorten(value, max_chars):
	var text = str(value).replace("\n", " ").strip_edges()
	if text.length() <= max_chars:
		return text
	if max_chars <= 3:
		return text.substr(0, max_chars)
	return text.substr(0, max_chars - 3) + "..."


func _join_array(values, separator):
	var text = ""
	for value in values:
		if text != "":
			text += separator
		text += str(value)
	return text


func _apply_outer_margin(container):
	container.add_theme_constant_override("margin_left", 8)
	container.add_theme_constant_override("margin_top", 8)
	container.add_theme_constant_override("margin_right", 8)
	container.add_theme_constant_override("margin_bottom", 8)


func _make_muted(label):
	label.add_theme_color_override("font_color", Color(0.72, 0.72, 0.72))
