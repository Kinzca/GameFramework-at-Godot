@tool
extends EditorPlugin

const ADDON_MANIFEST_PATH = "res://framework.addons.json"
const SDK_MANIFEST_PATH = "res://platform_sdks.json"
const LOCK_PATH = "res://framework.addons.lock.json"
const CLI_PROJECT_PATH = "res://src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj"
const AI_CONFIG_PATH = "res://framework.ai.json"
const GODOT_MCP_ADDON_ID = "godot_mcp"
const GODOT_MCP_RUNTIME_AUTOLOAD_NAME = "MCPRuntime"
const GODOT_MCP_RUNTIME_AUTOLOAD_SETTING = "autoload/MCPRuntime"
const GODOT_MCP_RUNTIME_GATE_PATH = "res://addons/game_framework/runtime/mcp_runtime_release_gate.gd"
const GODOT_MCP_UNGATED_RUNTIME_PATH = "res://addons/godot_mcp/runtime/mcp_runtime.gd"
const DISPLAY_NAME = "GameFramework"
const PANEL_LANGUAGE_ZH = "zh"
const PANEL_LANGUAGE_EN = "en"
const DASHBOARD_TAB_NAME = "Dashboard"
const CORE_VALIDATION_TAB_NAME = "Core Validation"
const RUNTIME_DEBUG_TAB_NAME = "Runtime Debug"
const BUILD_EXPORT_TAB_NAME = "Build Export Preflight"
const LUBAN_TAB_NAME = "Luban Config"
const CORE_AUTOLOAD_NAME = "GameFrameworkRoot"
const CORE_AUTOLOAD_PATH = "res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
const CORE_AUTOLOAD_SETTING = "autoload/GameFrameworkRoot"
const RUNTIME_DEBUG_EVIDENCE_PATH = "res://ccgs-data/production/qa/evidence/gf-debugger-runtime-panel.md"
const RUNTIME_DEBUG_SECTION_IDS_PATH = "res://src/GameFramework.Runtime.Core/Runtime/RuntimeDebugPanelSectionIds.cs"
const RUNTIME_DEBUG_REPORT_PATH = "res://src/GameFramework.Runtime.Core/Runtime/RuntimeDebugPanelReport.cs"
const RUNTIME_DEBUG_DIAGNOSTICS_BUILDER_PATH = "res://src/GameFramework.Runtime.Core/Runtime/RuntimeDebugDiagnosticsPanelBuilder.cs"
const RUNTIME_DEBUG_SERVICE_BUILDER_PATH = "res://src/GameFramework.Runtime.Core/Runtime/RuntimeDebugServiceSectionBuilder.cs"
const RUNTIME_DEBUG_RELEASE_GATE_PATH = "res://src/GameFramework.Runtime.Core/Runtime/RuntimeDebugPanelReleaseGatePolicy.cs"
const RUNTIME_DEBUG_PROJECT_DEFAULT_SOURCE_PATH = "res://addons/game_framework_project_default/src/GameFramework.ProjectDefault/Runtime/ProjectDefaultRuntimeDebugPanelReportSource.cs"
const RUNTIME_DEBUG_PROJECT_DEFAULT_ADAPTER_PATH = "res://addons/game_framework_project_default/src/GameFramework.ProjectDefault/Runtime/ProjectDefaultRuntimeDebugPanelAdapter.cs"
const RUNTIME_DEBUG_PROJECT_DEFAULT_HOST_PATH = "res://addons/game_framework_project_default/src/GameFramework.ProjectDefault/Runtime/GodotRuntimeDebugPanelControlHost.cs"
const RUNTIME_DEBUG_TEST_REGISTRY_PATH = "res://tests/GameFrameworkManager.Tests/Program.cs"
const BUILD_EXPORT_MATRIX_PATH = "res://profiles/export-matrix-debug.json"
const BUILD_EXPORT_PRESETS_PATH = "res://export_presets.cfg"
const BUILD_EXPORT_BUILD_INFO_PATH = "res://addons/game_framework/generated/version/build-info.json"
const BUILD_EXPORT_RESOURCE_MANIFEST_PATH = "res://addons/game_framework/generated/resource/baseline-resource-manifest.json"
const BUILD_EXPORT_CLI_EVIDENCE_PATH = "res://ccgs-data/production/qa/evidence/gf-build-cli-commands.md"
const BUILD_EXPORT_REAL_EVIDENCE_PATH = "res://ccgs-data/production/qa/evidence/gf-build-real-export-artifacts.md"
const BUILD_EXPORT_CLOSURE_EVIDENCE_PATH = "res://ccgs-data/production/qa/evidence/gf-production-baseline-export-ci-gate-closure.md"
const BUILD_EXPORT_PROFILE_CONTRACT_EPIC_PATH = "res://ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md"
const BUILD_EXPORT_REAL_EXPORT_EPIC_PATH = "res://ccgs-data/production/epics/gf-build-real-export-artifact-ci-matrix/EPIC.md"
const BUILD_EXPORT_CLI_SERVICE_PATH = "res://src/GameFrameworkManager.Core/Services/BuildCliCommandService.cs"
const BUILD_EXPORT_PREFLIGHT_SERVICE_PATH = "res://src/GameFrameworkManager.Core/Services/BuildPreflightService.cs"
const BUILD_EXPORT_BOUNDARY_SERVICE_PATH = "res://src/GameFrameworkManager.Core/Services/BuildExportBoundaryService.cs"
const BUILD_EXPORT_ARTIFACT_VERIFIER_PATH = "res://src/GameFrameworkManager.Core/Services/BuildExportArtifactVerifier.cs"
const BUILD_EXPORT_TEST_REGISTRY_PATH = "res://tests/GameFrameworkManager.Tests/Program.cs"
const BUILD_EXPORT_HOSTED_WORKFLOW_PATH = "res://.github/workflows/export-artifacts.yml"
const BUILD_EXPORT_DEFAULT_PROFILE = "profiles/linux-debug.json"
const LUBAN_ROOT_PATH = "res://Luban"
const LUBAN_CONFIG_PATH = "res://Luban/Config"
const LUBAN_DEFINES_PATH = "res://Luban/Config/Defines"
const LUBAN_DATAS_PATH = "res://Luban/Config/Datas"
const LUBAN_GENERATE_SCRIPT_PATH = "res://Luban/gen_client_bin.sh"
const LUBAN_GENERATE_SCRIPT_WINDOWS_PATH = "res://Luban/gen_client_bin.bat"
const LUBAN_CHECK_SCRIPT_PATH = "res://Luban/Config/check.sh"
const LUBAN_CHECK_SCRIPT_WINDOWS_PATH = "res://Luban/Config/check.bat"
const LUBAN_DLL_PATH = "res://.godot/gfg_tools/luban/Luban.dll"
const LUBAN_GENERATED_CODE_PATH = "res://addons/game_framework/generated/config"
const LUBAN_GENERATED_BIN_PATH = "res://addons/game_framework/generated/config/bin"
const LUBAN_TABLES_ROOT_PATH = "res://addons/game_framework/generated/config/Tables.cs"
const LUBAN_RUNTIME_OPTIONS_PATH = "res://src/GameFramework.Runtime.Core/Runtime/ConfigGeneratedTablesLoadOptions.cs"
const LUBAN_RUNTIME_LOADER_PATH = "res://src/GameFramework.Runtime.Core/Runtime/GeneratedConfigTablesLoader.cs"
const LUBAN_CONFIG_SERVICE_PATH = "res://src/GameFramework.Runtime.Core/Runtime/ConfigService.cs"
const LUBAN_DEFAULT_STARTUP_READER_PATH = "res://addons/game_framework_project_default/src/GameFramework.ProjectDefault/Runtime/DefaultStartupSettingsReader.cs"

const CATEGORY_DEFS = [
	["Core", "core"],
	["Project Default", "project_default"],
	["Optional", "optional"],
	["Platform SDK", "platform_optional"]
]

var main_panel = null
var status_label = null
var header_refresh_button = null
var language_selector = null
var navigation_list = null
var navigation_buttons = {}
var current_tab_name = DASHBOARD_TAB_NAME
var tabs = null
var preview_dialog = null
var confirm_dialog = null
var pending_install_id = ""
var pending_install_category = ""
var pending_ai_args = []
var pending_ai_label = ""
var pending_luban_action = ""
var is_installing = false
var addons = []
var installed = {}
var ai_config = {}
var ai_status = {}
var core_validation_has_run = false
var core_validation_exit_code = -1
var core_validation_output = ""
var core_validation_summary = {}
var build_preflight_has_run = false
var build_preflight_exit_code = -1
var build_preflight_output = ""
var build_preflight_summary = {}
var luban_generation_has_run = false
var luban_generation_exit_code = -1
var luban_generation_output = ""
var luban_dry_run_has_run = false
var luban_dry_run_exit_code = -1
var luban_dry_run_output = ""
var panel_language = PANEL_LANGUAGE_ZH


func _enter_tree():
	_ensure_mcp_runtime_gate_autoload()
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
	preview_dialog.title = _ui_text("Preview", "预览 Preview")
	next_panel.add_child(preview_dialog)

	confirm_dialog = ConfirmationDialog.new()
	confirm_dialog.title = _ui_text("Install", "安装 Install")
	confirm_dialog.dialog_text = _ui_text("No install selected.", "未选择安装项。")
	confirm_dialog.confirmed.connect(_on_install_confirmed)
	next_panel.add_child(confirm_dialog)

	var workspace = HBoxContainer.new()
	workspace.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	workspace.size_flags_vertical = Control.SIZE_EXPAND_FILL
	workspace.add_theme_constant_override("separation", 10)
	root.add_child(workspace)

	workspace.add_child(_create_navigation_panel())

	tabs = TabContainer.new()
	tabs.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	tabs.tabs_visible = false
	workspace.add_child(tabs)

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

	language_selector = OptionButton.new()
	language_selector.tooltip_text = _ui_text("Panel language", "面板语言 / Panel language")
	language_selector.add_item("Chinese")
	language_selector.add_item("English")
	language_selector.select(1 if panel_language == PANEL_LANGUAGE_EN else 0)
	language_selector.item_selected.connect(_on_panel_language_selected)
	header.add_child(language_selector)

	var refresh_button = Button.new()
	header_refresh_button = refresh_button
	refresh_button.text = "Refresh"
	refresh_button.tooltip_text = _ui_text(
		"Reload local manifests and lock file.",
		"重新加载本机 manifest 和 lock file。"
	)
	refresh_button.pressed.connect(_refresh_full_manager)
	header.add_child(refresh_button)

	return header


func _on_panel_language_selected(index):
	panel_language = PANEL_LANGUAGE_EN if int(index) == 1 else PANEL_LANGUAGE_ZH
	_sync_header_language()
	_rebuild_tabs()
	if status_label != null:
		status_label.text = _ui_text("Language switched. ", "语言已切换。 ") + _state_summary_text()


func _sync_header_language():
	if language_selector != null:
		language_selector.tooltip_text = _ui_text("Panel language", "面板语言 / Panel language")
		language_selector.select(1 if panel_language == PANEL_LANGUAGE_EN else 0)
	if header_refresh_button != null:
		header_refresh_button.text = "Refresh"
		header_refresh_button.tooltip_text = _ui_text(
			"Reload local manifests and lock file.",
			"重新加载本机 manifest 和 lock file。"
		)
	if preview_dialog != null:
		preview_dialog.title = _ui_text("Preview", "预览 Preview")


func _create_navigation_panel():
	var panel = PanelContainer.new()
	panel.custom_minimum_size = Vector2(250, 0)
	panel.size_flags_vertical = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 8)
	margin.add_theme_constant_override("margin_top", 8)
	margin.add_theme_constant_override("margin_right", 8)
	margin.add_theme_constant_override("margin_bottom", 8)
	panel.add_child(margin)

	navigation_list = VBoxContainer.new()
	navigation_list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	navigation_list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	navigation_list.add_theme_constant_override("separation", 5)
	margin.add_child(navigation_list)

	return panel


func _navigation_defs():
	return [
		{"type": "group", "title": "Framework Console"},
		{"type": "tab", "label": "Dashboard", "tab": DASHBOARD_TAB_NAME, "detail": _ui_text("Overall status and next actions", "整体状态 / 下一步")},
		{"type": "tab", "label": "Core Validation", "tab": CORE_VALIDATION_TAB_NAME, "detail": _ui_text("Boot validation and CLI proof", "启动校验 / CLI 证据")},
		{"type": "tab", "label": "Runtime Debug", "tab": RUNTIME_DEBUG_TAB_NAME, "detail": _ui_text("Read-only runtime status", "只读运行时状态")},
		{"type": "tab", "label": "Build / Export", "tab": BUILD_EXPORT_TAB_NAME, "detail": _ui_text("Preflight and export matrix", "预检 / 导出矩阵")},
		{"type": "spacer"},
		{"type": "group", "title": "Data Pipeline"},
		{"type": "tab", "label": "Luban / Config", "tab": LUBAN_TAB_NAME, "detail": _ui_text("One-click table generation and output scan", "一键转表 / 产物监测")},
		{"type": "spacer"},
		{"type": "group", "title": "Add-ons"},
		{"type": "tab", "label": "Core Packages", "tab": "Core", "detail": _ui_text("Framework base packages", "框架基础插件")},
		{"type": "tab", "label": "Project Default", "tab": "Project Default", "detail": _ui_text("Default project middleware", "默认项目中间件")},
		{"type": "tab", "label": "Optional", "tab": "Optional", "detail": _ui_text("Optional capabilities", "可选能力")},
		{"type": "tab", "label": "Platform SDK", "tab": "Platform SDK", "detail": _ui_text("Platform integration boundary", "平台接入边界")},
		{"type": "tab", "label": "Installed Lock", "tab": "Installed", "detail": _ui_text("Local installed lock entries", "本地安装记录")},
		{"type": "spacer"},
		{"type": "group", "title": "Local Tools"},
		{"type": "tab", "label": "AI / CCGS", "tab": "AI", "detail": _ui_text("Local tool initialization", "本机工具初始化")}
	]


func _rebuild_navigation():
	if navigation_list == null:
		return

	for child in navigation_list.get_children():
		navigation_list.remove_child(child)
		child.queue_free()

	navigation_buttons = {}
	for item in _navigation_defs():
		var item_type = str(item.get("type", ""))
		if item_type == "group":
			navigation_list.add_child(_create_navigation_group_label(str(item.get("title", ""))))
		elif item_type == "tab":
			var button = _create_navigation_button(
				str(item.get("label", "")),
				str(item.get("tab", "")),
				str(item.get("detail", ""))
			)
			navigation_buttons[str(item.get("tab", ""))] = button
			navigation_list.add_child(button)
		elif item_type == "spacer":
			navigation_list.add_child(_create_navigation_spacer())

	var filler = Control.new()
	filler.size_flags_vertical = Control.SIZE_EXPAND_FILL
	navigation_list.add_child(filler)
	_sync_navigation_active()


func _create_navigation_group_label(title):
	var label = Label.new()
	label.text = title
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(label)
	return label


func _create_navigation_button(label, tab_name, detail):
	var button = Button.new()
	button.text = label
	button.toggle_mode = true
	button.focus_mode = Control.FOCUS_ALL
	button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	button.tooltip_text = detail
	button.custom_minimum_size = Vector2(0, 34)
	button.pressed.connect(_select_tab_by_name.bind(tab_name))
	return button


func _create_navigation_spacer():
	var spacer = Control.new()
	spacer.custom_minimum_size = Vector2(0, 8)
	return spacer


func _sync_navigation_active():
	if tabs == null:
		return

	var active_name = current_tab_name
	if tabs.get_tab_count() > 0 and tabs.current_tab >= 0 and tabs.current_tab < tabs.get_tab_count():
		var child = tabs.get_child(tabs.current_tab)
		if child != null:
			active_name = child.name
			current_tab_name = active_name

	for tab_name in navigation_buttons.keys():
		var button = navigation_buttons[tab_name]
		if button != null:
			button.button_pressed = str(tab_name) == active_name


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
	hint.text = _ui_text("Category actions", "分类操作 Category actions")
	_make_muted(hint)
	box.add_child(hint)

	var buttons = HBoxContainer.new()
	buttons.add_theme_constant_override("separation", 6)
	box.add_child(buttons)

	for category_def in CATEGORY_DEFS:
		var button = Button.new()
		button.text = "Install " + str(category_def[0])
		button.tooltip_text = _ui_text(
			"Download, extract, lock, and enable installable entries in this category.",
			"下载、解压、写入 lock file，并启用该分类内可自动安装的条目。"
		)
		button.disabled = is_installing
		button.pressed.connect(_request_install_category.bind(str(category_def[1]), str(category_def[0])))
		buttons.add_child(button)

	return panel


func _refresh_full_manager():
	_read_state()
	_rebuild_tabs()
	if status_label != null:
		status_label.text = _ui_text("Manifests refreshed. ", "manifest 已刷新。 ") + _state_summary_text()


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

	var selected_name = current_tab_name
	if tabs.get_tab_count() > 0 and tabs.current_tab >= 0 and tabs.current_tab < tabs.get_tab_count():
		var selected_child = tabs.get_child(tabs.current_tab)
		if selected_child != null:
			selected_name = selected_child.name

	for child in tabs.get_children():
		tabs.remove_child(child)
		child.queue_free()

	_add_dashboard_tab()
	_add_core_validation_tab()
	_add_luban_config_tab()
	for category_def in CATEGORY_DEFS:
		_add_category_tab(str(category_def[0]), str(category_def[1]))
	_add_installed_tab()
	_add_runtime_debug_tab()
	_add_build_export_tab()
	_add_ai_tab()

	_rebuild_navigation()
	if not _select_tab_by_name(selected_name):
		_select_tab_by_name(DASHBOARD_TAB_NAME)


func _add_dashboard_tab():
	var scroll = _create_scroll_tab(DASHBOARD_TAB_NAME)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 10)
	scroll.add_child(list)

	var snapshot = _dashboard_snapshot()
	list.add_child(_create_dashboard_header(snapshot))
	list.add_child(_create_dashboard_status_grid(snapshot))
	list.add_child(_create_dashboard_actions_panel())
	list.add_child(_create_dashboard_next_steps_panel(snapshot))

	tabs.add_child(scroll)


func _create_dashboard_header(snapshot):
	var status = str(snapshot.get("validation_status", "Unknown"))
	var detail = str(snapshot.get("validation_detail", "No dashboard status was calculated."))
	return _create_info_panel(
		_ui_text("Framework Dashboard", "Framework Dashboard 总览"),
		_ui_text(
			"%s\n%s\nThis dashboard is a local editor snapshot. Run Core Validation for command-line proof before release decisions.",
			"%s\n%s\n这里是本机 Editor snapshot。做发布判断前，请运行 Core Validation 获取 CLI 证据。"
		) % [
			status,
			detail
		]
	)


func _create_dashboard_status_grid(snapshot):
	var grid = GridContainer.new()
	grid.columns = 2
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)

	grid.add_child(_create_dashboard_status_tile(
		"Core Boot",
		str(snapshot.get("core_value", "Unknown")),
		str(snapshot.get("core_detail", "")),
		str(snapshot.get("core_kind", "info")),
		0
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Project Entry", "Project Entry 项目入口"),
		str(snapshot.get("project_value", "Unknown")),
		str(snapshot.get("project_detail", "")),
		str(snapshot.get("project_kind", "info")),
		0
	))
	grid.add_child(_create_dashboard_status_tile(
		"Godot / C#",
		str(snapshot.get("engine_value", "Unknown")),
		str(snapshot.get("engine_detail", "")),
		str(snapshot.get("engine_kind", "info")),
		0
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Add-ons", "Add-ons 插件"),
		str(snapshot.get("addons_value", "Unknown")),
		str(snapshot.get("addons_detail", "")),
		str(snapshot.get("addons_kind", "info")),
		0
	))
	grid.add_child(_create_dashboard_status_tile(
		"AI / CCGS",
		str(snapshot.get("ai_value", "Unknown")),
		str(snapshot.get("ai_detail", "")),
		str(snapshot.get("ai_kind", "info")),
		0
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Build / Export", "Build / Export 构建导出"),
		str(snapshot.get("build_value", "Unknown")),
		str(snapshot.get("build_detail", "")),
		str(snapshot.get("build_kind", "info")),
		0
	))

	return grid


func _create_dashboard_status_tile(title, value, detail, kind, minimum_width = 260):
	var panel = PanelContainer.new()
	panel.custom_minimum_size = Vector2(minimum_width, 112)
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL

	var margin = MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 10)
	margin.add_theme_constant_override("margin_top", 8)
	margin.add_theme_constant_override("margin_right", 10)
	margin.add_theme_constant_override("margin_bottom", 8)
	panel.add_child(margin)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 4)
	margin.add_child(box)

	var title_label = Label.new()
	title_label.text = title
	_make_muted(title_label)
	box.add_child(title_label)

	var value_label = Label.new()
	value_label.text = value
	value_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	value_label.add_theme_color_override("font_color", _dashboard_status_color(kind))
	box.add_child(value_label)

	var detail_label = Label.new()
	detail_label.text = detail
	detail_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(detail_label)
	box.add_child(detail_label)

	return panel


func _create_dashboard_actions_panel():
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

	var title = Label.new()
	title.text = _ui_text("Quick actions", "快捷操作 Quick actions")
	box.add_child(title)

	var actions = HFlowContainer.new()
	actions.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	actions.add_theme_constant_override("separation", 6)
	box.add_child(actions)

	var refresh = Button.new()
	refresh.text = "Refresh Snapshot"
	refresh.tooltip_text = _ui_text(
		"Reload manifests, lock file, AI state, and dashboard values.",
		"重新加载 manifest、lock file、AI 状态和 Dashboard 数值。"
	)
	refresh.disabled = is_installing
	refresh.pressed.connect(_refresh_full_manager)
	actions.add_child(refresh)

	var validation = Button.new()
	validation.text = "Open Core Validation"
	validation.tooltip_text = _ui_text(
		"Show the Core Validation module with CLI proof, section status, findings, and next actions.",
		"查看 Core Validation 模块，包括 CLI 证据、section 状态、finding 和下一步。"
	)
	validation.pressed.connect(_select_tab_by_name.bind(CORE_VALIDATION_TAB_NAME))
	actions.add_child(validation)

	var runtime_debug = Button.new()
	runtime_debug.text = "Open Runtime Debug"
	runtime_debug.tooltip_text = _ui_text(
		"Show GF-DEBUG read-only status, section coverage, evidence, and runtime capture boundaries.",
		"查看 GF-DEBUG 只读状态、section 覆盖、证据和 runtime capture 边界。"
	)
	runtime_debug.pressed.connect(_select_tab_by_name.bind(RUNTIME_DEBUG_TAB_NAME))
	actions.add_child(runtime_debug)

	var build_export = Button.new()
	build_export.text = "Open Build/Export"
	build_export.tooltip_text = _ui_text(
		"Show GF-BUILD profile, preflight, export matrix, artifact, and platform blocker status.",
		"查看 GF-BUILD profile、preflight、export matrix、artifact 和平台 blocker 状态。"
	)
	build_export.pressed.connect(_select_tab_by_name.bind(BUILD_EXPORT_TAB_NAME))
	actions.add_child(build_export)

	var core = Button.new()
	core.text = "Preview Core"
	core.tooltip_text = _ui_text(
		"Preview Core installable entries and current manual boundaries.",
		"预览 Core 可安装条目和当前 manual 边界。"
	)
	core.pressed.connect(_preview_core_install)
	actions.add_child(core)

	var platform = Button.new()
	platform.text = "Preview Platform SDK"
	platform.tooltip_text = _ui_text(
		"Preview platform SDK entries without writing local SDK paths.",
		"仅预览 Platform SDK 条目，不写入本机 SDK 路径。"
	)
	platform.pressed.connect(_preview_category.bind("platform_optional", "Platform SDK"))
	actions.add_child(platform)

	return panel


func _create_dashboard_next_steps_panel(snapshot):
	var lines = _dashboard_next_actions(snapshot)
	return _create_info_panel(_ui_text("Next actions", "下一步 Next actions"), _join_array(lines, "\n"))


func _dashboard_snapshot():
	var core_status = _core_autoload_status_text()
	var core_ready = core_status.begins_with("Ready:")
	var missing_locked_targets = _locked_target_missing_count()
	var manual_count = _manual_addon_count()
	var installable_count = _installable_addon_count()
	var declared_plugins = _declared_plugin_count()
	var enabled_plugins = _enabled_declared_plugin_count()
	var ai_ready = bool(ai_status.get("ignore_rules_complete", false)) and bool(ai_status.get("init_script_exists", false)) and bool(ai_status.get("data_exists", false))
	var build_snapshot = _build_export_snapshot()

	var validation_status = "Ready"
	var validation_detail = _ui_text("Core editor preflight is clean.", "Core editor preflight 当前干净。")
	if not core_ready:
		validation_status = "Blocked"
		validation_detail = _ui_text("Core Autoload is not ready.", "Core Autoload 尚未就绪。")
	elif missing_locked_targets > 0:
		validation_status = "Degraded"
		validation_detail = _ui_text(
			"%d installed lock target(s) are missing locally. Core boot is still allowed.",
			"本机缺失 %d 个 installed lock target；Core boot 仍允许继续。"
		) % missing_locked_targets
	elif not ai_ready:
		validation_status = "Attention"
		validation_detail = _ui_text(
			"Core is ready, but local AI/CCGS setup still needs attention.",
			"Core 已就绪，但本机 AI/CCGS setup 仍需要处理。"
		)

	return {
		"validation_status": validation_status,
		"validation_detail": validation_detail,
		"core_value": "Bootable" if core_ready else "Needs setup",
		"core_detail": _shorten(core_status, 140),
		"core_kind": "ok" if core_ready else "error",
		"project_value": _project_entry_value(),
		"project_detail": _ui_text("Main scene: %s", "Main scene：%s") % _project_main_scene_text(),
		"project_kind": "ok" if _project_main_scene_text() != "not configured" else "warning",
		"engine_value": _project_engine_value(),
		"engine_detail": "Assembly: %s" % str(ProjectSettings.get_setting("dotnet/project/assembly_name", "not configured")),
		"engine_kind": "ok",
		"addons_value": "%d/%d enabled" % [enabled_plugins, declared_plugins],
		"addons_detail": _ui_text(
			"%d manifest entries, %d installable, %d manual, %d lock target missing",
			"%d 个 manifest entry，%d 个 installable，%d 个 manual，%d 个 lock target missing"
		) % [
			addons.size(),
			installable_count,
			manual_count,
			missing_locked_targets
		],
		"addons_kind": "warning" if missing_locked_targets > 0 else "ok",
		"ai_value": "Ready" if ai_ready else "Needs setup",
		"ai_detail": _shorten(_ai_next_step_text(), 140),
		"ai_kind": "ok" if ai_ready else "warning",
		"build_value": str(build_snapshot.get("overall_value", "Unknown")),
		"build_detail": _shorten(str(build_snapshot.get("overall_detail", "")), 140),
		"build_kind": str(build_snapshot.get("overall_kind", "info"))
	}


func _dashboard_next_actions(snapshot):
	var lines = []
	if str(snapshot.get("core_kind", "")) == "error":
		lines.append(_ui_text("- Fix Core Autoload before using runtime modules.", "- 使用 runtime module 前，先修复 Core Autoload。"))
	if str(snapshot.get("addons_kind", "")) == "warning":
		lines.append(_ui_text("- Repair missing locked add-on targets or remove stale lock entries after confirmation.", "- 修复缺失的 locked add-on target，或确认后清理过期 lock entry。"))
	if str(snapshot.get("ai_kind", "")) == "warning":
		lines.append(_ui_text("- Complete AI / CCGS setup only for this local workspace; generated paths stay ignored.", "- 仅为当前本机 workspace 完成 AI / CCGS setup；generated path 保持 ignored。"))
	if str(snapshot.get("build_kind", "")) == "warning":
		lines.append(_ui_text("- Keep export work in preflight mode until profiles and export presets are both present.", "- 在 profile 和 export preset 都就绪前，导出工作保持在 preflight 模式。"))
	if str(snapshot.get("build_kind", "")) == "error":
		lines.append(_ui_text("- Open Build/Export Preflight and inspect required artifact or platform blocker rows before release decisions.", "- 发布判断前打开 Build/Export Preflight，检查 required artifact 或 platform blocker 行。"))
	if lines.size() == 0:
		lines.append(_ui_text("- Run Core Validation after changes to capture command-line proof.", "- 修改后运行 Core Validation，获取 command-line proof。"))
		lines.append(_ui_text("- Use module tabs for install details; Dashboard is read-only except preview and navigation actions.", "- 安装细节进入各模块页查看；Dashboard 除预览和跳转外保持 read-only。"))
	return lines


func _dashboard_status_color(kind):
	match kind:
		"ok":
			return Color(0.36, 0.84, 0.52)
		"warning":
			return Color(0.94, 0.72, 0.32)
		"error":
			return Color(0.96, 0.38, 0.38)
		_:
			return Color(0.72, 0.72, 0.72)


func _select_tab_by_name(tab_name):
	if tabs == null:
		return false
	var expected_name = str(tab_name)
	for index in range(tabs.get_tab_count()):
		var child = tabs.get_child(index)
		if child != null and str(child.name) == expected_name:
			tabs.current_tab = index
			current_tab_name = expected_name
			_sync_navigation_active()
			return true
	return false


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


func _add_runtime_debug_tab():
	var scroll = _create_scroll_tab(RUNTIME_DEBUG_TAB_NAME)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 10)
	scroll.add_child(list)

	var snapshot = _runtime_debug_snapshot()
	list.add_child(_create_runtime_debug_header(snapshot))
	list.add_child(_create_runtime_debug_status_grid(snapshot))
	list.add_child(_create_runtime_debug_actions_panel())
	list.add_child(_create_runtime_debug_entry_panel(snapshot))
	list.add_child(_create_runtime_debug_sections_panel(snapshot))
	list.add_child(_create_runtime_debug_evidence_panel(snapshot))
	list.add_child(_create_runtime_debug_limits_panel())

	tabs.add_child(scroll)


func _create_runtime_debug_header(snapshot):
	return _create_info_panel(
		_ui_text("Runtime Debug Read-only Status", "Runtime Debug 只读状态"),
		_ui_text(
			"%s\n%s\nLive service rows are produced by the runtime Project Default panel after Core boot; this editor tab is a read-only repository and local project status surface.",
			"%s\n%s\nLive service row 由 Core boot 后的 runtime Project Default panel 产生；当前 Editor tab 只展示仓库和本机项目状态。"
		) % [
			str(snapshot.get("overall_detail", "")),
			str(snapshot.get("live_capture_detail", ""))
		]
	)


func _create_runtime_debug_status_grid(snapshot):
	var grid = GridContainer.new()
	grid.columns = 2
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)

	grid.add_child(_create_dashboard_status_tile(
		"GF-DEBUG Model",
		str(snapshot.get("model_value", "Unknown")),
		str(snapshot.get("model_detail", "")),
		str(snapshot.get("model_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Runtime Entry", "Runtime Entry 入口"),
		str(snapshot.get("runtime_value", "Unknown")),
		str(snapshot.get("runtime_detail", "")),
		str(snapshot.get("runtime_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Read-only Policy", "Read-only Policy 只读策略"),
		str(snapshot.get("policy_value", "Unknown")),
		str(snapshot.get("policy_detail", "")),
		str(snapshot.get("policy_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Section Coverage", "Section Coverage 覆盖"),
		str(snapshot.get("coverage_value", "Unknown")),
		str(snapshot.get("coverage_detail", "")),
		str(snapshot.get("coverage_kind", "info"))
	))

	return grid


func _create_runtime_debug_actions_panel():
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

	var title = Label.new()
	title.text = _ui_text("Read-only actions", "只读操作 Read-only actions")
	box.add_child(title)

	var actions = HBoxContainer.new()
	actions.add_theme_constant_override("separation", 6)
	box.add_child(actions)

	var refresh = Button.new()
	refresh.text = "Refresh Snapshot"
	refresh.tooltip_text = _ui_text(
		"Reload local source, evidence, manifest, and project state without mutating runtime services.",
		"重新加载本机 source、evidence、manifest 和 project state，不修改 runtime service。"
	)
	refresh.disabled = is_installing
	refresh.pressed.connect(_refresh_full_manager)
	actions.add_child(refresh)

	var validation = Button.new()
	validation.text = "Open Core Validation"
	validation.tooltip_text = _ui_text(
		"Open command-line Core validation proof for bootability and non-blocking degraded findings.",
		"打开 Core Validation 的 command-line proof，查看 bootable 状态和非阻塞 degraded finding。"
	)
	validation.pressed.connect(_select_tab_by_name.bind(CORE_VALIDATION_TAB_NAME))
	actions.add_child(validation)

	var evidence = Button.new()
	evidence.text = "Preview Evidence"
	evidence.tooltip_text = _ui_text(
		"Preview the committed GF-DEBUG evidence document.",
		"预览已提交的 GF-DEBUG evidence 文档。"
	)
	evidence.pressed.connect(_preview_runtime_debug_evidence)
	actions.add_child(evidence)

	var path = Button.new()
	path.text = "Runtime Path"
	path.tooltip_text = _ui_text(
		"Preview the Project Default runtime report capture path used after Core boot.",
		"预览 Core boot 后 Project Default runtime report 的 capture path。"
	)
	path.pressed.connect(_preview_runtime_debug_runtime_path)
	actions.add_child(path)

	return panel


func _create_runtime_debug_entry_panel(snapshot):
	var lines = []
	lines.append(_ui_text("Core Autoload: ", "Core Autoload：") + _core_autoload_status_text())
	lines.append(_ui_text("Report model: ", "Report model：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_REPORT_PATH))
	lines.append("Section IDs: " + _runtime_debug_file_state_text(RUNTIME_DEBUG_SECTION_IDS_PATH))
	lines.append(_ui_text("Diagnostics builder: ", "Diagnostics builder：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_DIAGNOSTICS_BUILDER_PATH))
	lines.append(_ui_text("Service/module builder: ", "Service/module builder：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_SERVICE_BUILDER_PATH))
	lines.append(_ui_text("Project Default report source: ", "Project Default report source：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_PROJECT_DEFAULT_SOURCE_PATH))
	lines.append(_ui_text("Godot Control host: ", "Godot Control host：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_PROJECT_DEFAULT_HOST_PATH))
	lines.append(_ui_text("Release gate: ", "Release gate：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_RELEASE_GATE_PATH))
	lines.append(_ui_text("Registered runtime debug tests: %d", "已注册 Runtime Debug test：%d") % int(snapshot.get("test_count", 0)))
	return _create_info_panel(_ui_text("Runtime Debug Entry Points", "Runtime Debug 入口"), _join_array(lines, "\n"))


func _create_runtime_debug_sections_panel(snapshot):
	var core_sections = ["boot", "health", "diagnostics", "console", "services"]
	var module_sections = []
	var section_ids = snapshot.get("section_ids", [])
	if typeof(section_ids) == TYPE_ARRAY:
		for section_id in section_ids:
			var id = str(section_id)
			if not core_sections.has(id):
				module_sections.append(id)

	var body = []
	body.append(_ui_text("Core runtime status sections:", "Core runtime status sections："))
	body.append(_runtime_debug_section_lines(core_sections, snapshot))
	body.append("")
	body.append(_ui_text("Runtime module sections:", "Runtime module sections："))
	body.append(_runtime_debug_section_lines(module_sections, snapshot))

	var missing_expected = snapshot.get("missing_expected_sections", [])
	if typeof(missing_expected) == TYPE_ARRAY and missing_expected.size() > 0:
		body.append("")
		body.append(_ui_text("Missing expected sections: ", "缺失 expected sections：") + _join_array(missing_expected, ", "))

	return _create_info_panel(_ui_text("GF-DEBUG Sections", "GF-DEBUG Sections 列表"), _join_array(body, "\n"))


func _create_runtime_debug_evidence_panel(snapshot):
	var lines = []
	lines.append(_ui_text("Evidence: ", "Evidence：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_EVIDENCE_PATH))
	lines.append(_ui_text("Evidence path: ", "Evidence path：") + RUNTIME_DEBUG_EVIDENCE_PATH.replace("res://", ""))
	lines.append(_ui_text("Test registry: ", "Test registry：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_TEST_REGISTRY_PATH))
	lines.append(_ui_text("Registered Runtime Debug checks: %d", "已注册 Runtime Debug check：%d") % int(snapshot.get("test_count", 0)))
	lines.append(_ui_text("Release-disabled policy source: ", "Release-disabled policy source：") + _runtime_debug_file_state_text(RUNTIME_DEBUG_RELEASE_GATE_PATH))
	lines.append("Read-only audit source: RuntimeDebugPanelReleaseGatePolicy.AuditReadOnly")
	return _create_info_panel(_ui_text("Evidence And QA Hooks", "Evidence 与 QA Hooks"), _join_array(lines, "\n"))


func _create_runtime_debug_limits_panel():
	return _create_info_panel(
		_ui_text("Runtime Boundary", "Runtime 边界"),
		_join_array(_ui_lines([
			["- This editor module does not claim a live game runtime capture.", "- 当前 Editor 模块不声明 live game runtime capture。"],
			["- Live values for service lifecycle, diagnostics, console, profiler, and module rows come from ProjectDefaultRuntimeDebugPanelReportSource after Core boot.", "- service lifecycle、diagnostics、console、profiler 和 module row 的 live value 来自 Core boot 后的 ProjectDefaultRuntimeDebugPanelReportSource。"],
			["- V1 remains read-only: no registry mutation, no service replacement, no diagnostic clearing, no scene-tree scan.", "- V1 保持 read-only：不改 registry、不替换 service、不清理 diagnostic、不扫描 scene-tree。"],
			["- Release/export debug UI is disabled by default through RuntimeDebugPanelReleaseGatePolicy.", "- Release/export debug UI 默认由 RuntimeDebugPanelReleaseGatePolicy 禁用。"]
		]), "\n")
	)


func _preview_runtime_debug_evidence():
	if not FileAccess.file_exists(RUNTIME_DEBUG_EVIDENCE_PATH):
		_show_preview("Runtime Debug evidence file is missing: " + RUNTIME_DEBUG_EVIDENCE_PATH)
		return

	var text = FileAccess.get_file_as_string(RUNTIME_DEBUG_EVIDENCE_PATH)
	_show_preview(_shorten_multiline(text, 3600))


func _preview_runtime_debug_runtime_path():
	var lines = []
	lines.append("Runtime Debug read-only capture path")
	lines.append("")
	lines.append("1. GameFrameworkRoot boots FrameworkRootRuntime.")
	lines.append("2. ProjectDefaultRuntimeDebugPanelReportSource.FromContext(root.Context, root.CaptureRuntimeProbeSnapshot) captures a RuntimeDebugPanelReport.")
	lines.append("3. RuntimeDebugDiagnosticsPanelBuilder contributes boot / health / diagnostics / console.")
	lines.append("4. RuntimeDebugServiceSectionBuilder contributes services and runtime module sections.")
	lines.append("5. ProjectDefaultRuntimeDebugPanelAdapter opens, refreshes, or closes the read-only Godot Control host in editor/development mode.")
	lines.append("")
	lines.append("This GameFramework editor tab only reports source/evidence readiness and local project boundaries; it does not attach to a running game instance.")
	_show_preview(_join_array(lines, "\n"))


func _add_build_export_tab():
	var scroll = _create_scroll_tab(BUILD_EXPORT_TAB_NAME)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 10)
	scroll.add_child(list)

	var snapshot = _build_export_snapshot()
	list.add_child(_create_build_export_header(snapshot))
	list.add_child(_create_build_export_status_grid(snapshot))
	list.add_child(_create_build_export_actions_panel(snapshot))
	list.add_child(_create_build_export_stage_panel(snapshot))
	list.add_child(_create_build_export_matrix_panel(snapshot))
	list.add_child(_create_build_export_artifact_panel(snapshot))
	list.add_child(_create_build_export_evidence_panel(snapshot))
	if build_preflight_has_run:
		list.add_child(_create_build_export_cli_result_panel())
		list.add_child(_create_info_panel(_ui_text("Raw GF-BUILD Output", "Raw GF-BUILD Output 原始输出"), _shorten_multiline(build_preflight_output, 3600)))
	else:
		list.add_child(_create_info_panel(
			_ui_text("CLI Preflight Capture", "CLI Preflight Capture 记录"),
			_ui_text(
				"No gf-build-preflight run has been captured in this editor session. The snapshot above is file and evidence based; use Run Linux Preflight when you need fresh CLI exit-code proof.",
				"当前 Editor session 还没有捕获 gf-build-preflight 运行结果。上方 snapshot 基于文件和 evidence；需要新的 CLI exit-code proof 时运行 Run Linux Preflight。"
			)
		))
	list.add_child(_create_build_export_limits_panel())

	tabs.add_child(scroll)


func _create_build_export_header(snapshot):
	return _create_info_panel(
		_ui_text("Build / Export Preflight", "Build / Export 构建导出预检"),
		_ui_text(
			"%s\n%s\nThis module visualizes GF-BUILD tooling status; it does not run a real export from refresh and does not write machine-local SDK paths.",
			"%s\n%s\n此模块展示 GF-BUILD tooling 状态；Refresh 不运行真实导出，也不会写入本机 SDK 路径。"
		) % [
			str(snapshot.get("overall_value", "Unknown")),
			str(snapshot.get("overall_detail", "No Build/Export snapshot was calculated."))
		]
	)


func _create_build_export_status_grid(snapshot):
	var grid = GridContainer.new()
	grid.columns = 2
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)

	grid.add_child(_create_dashboard_status_tile(
		"GF-BUILD Surface",
		str(snapshot.get("surface_value", "Unknown")),
		str(snapshot.get("surface_detail", "")),
		str(snapshot.get("surface_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		"CLI Preflight",
		_build_preflight_status_value(),
		_build_preflight_status_detail(),
		_build_preflight_status_kind()
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Export Matrix", "Export Matrix 导出矩阵"),
		str(snapshot.get("matrix_value", "Unknown")),
		str(snapshot.get("matrix_detail", "")),
		str(snapshot.get("matrix_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		"Artifacts",
		"PASS %d / BLOCKED %d" % [int(snapshot.get("pass_count", 0)), int(snapshot.get("blocked_count", 0))],
		"MANUAL %d | NOT RUN %d" % [int(snapshot.get("manual_count", 0)), int(snapshot.get("not_run_count", 0))],
		str(snapshot.get("matrix_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		"Hosted CI",
		str(snapshot.get("hosted_ci_value", "Unknown")),
		str(snapshot.get("hosted_ci_detail", "")),
		str(snapshot.get("hosted_ci_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Release Boundary", "Release Boundary 发布边界"),
		str(snapshot.get("release_value", "Unknown")),
		str(snapshot.get("release_detail", "")),
		str(snapshot.get("release_kind", "info"))
	))

	return grid


func _create_build_export_actions_panel(snapshot):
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

	var title = Label.new()
	title.text = _ui_text("Preflight actions", "预检操作 Preflight actions")
	box.add_child(title)

	var note = Label.new()
	note.text = _ui_text(
		"Run Linux Preflight executes the shared C# gf-build-preflight command for profiles/linux-debug.json and writes deterministic GF-BUILD evidence. Matrix export is intentionally preview-only from this panel because it invokes real platform exports.",
		"Run Linux Preflight 会针对 profiles/linux-debug.json 执行共享 C# gf-build-preflight 命令，并写入确定性的 GF-BUILD evidence。Matrix export 会触发真实平台导出，因此此面板只做 preview。"
	)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(note)
	box.add_child(note)

	var actions = HBoxContainer.new()
	actions.add_theme_constant_override("separation", 6)
	box.add_child(actions)

	var refresh = Button.new()
	refresh.text = "Refresh Snapshot"
	refresh.tooltip_text = _ui_text(
		"Reload local GF-BUILD files, presets, artifacts, and evidence without running export commands.",
		"重新加载本机 GF-BUILD files、preset、artifact 和 evidence，不运行 export command。"
	)
	refresh.disabled = is_installing
	refresh.pressed.connect(_refresh_full_manager)
	actions.add_child(refresh)

	var run = Button.new()
	run.text = "Run Linux Preflight"
	run.tooltip_text = _ui_text(
		"Run gf-build-preflight --profile profiles/linux-debug.json through the shared C# CLI.",
		"通过共享 C# CLI 运行 gf-build-preflight --profile profiles/linux-debug.json。"
	)
	run.disabled = is_installing or not bool(snapshot.get("default_profile_exists", false))
	run.pressed.connect(_run_build_preflight_default)
	actions.add_child(run)

	var core = Button.new()
	core.text = "Open Core Validation"
	core.tooltip_text = _ui_text(
		"Open Core boot validation proof before export or release decisions.",
		"在 export 或 release 判断前查看 Core boot validation proof。"
	)
	core.pressed.connect(_select_tab_by_name.bind(CORE_VALIDATION_TAB_NAME))
	actions.add_child(core)

	var command = Button.new()
	command.text = "Matrix Command"
	command.tooltip_text = _ui_text(
		"Preview the real export matrix command without running it.",
		"仅预览真实 export matrix command，不执行。"
	)
	command.pressed.connect(_preview_build_export_matrix_command)
	actions.add_child(command)

	var evidence = Button.new()
	evidence.text = "Preview Evidence"
	evidence.tooltip_text = _ui_text(
		"Preview the current GF-BUILD artifact and gate evidence.",
		"预览当前 GF-BUILD artifact 和 gate evidence。"
	)
	evidence.pressed.connect(_preview_build_export_evidence)
	actions.add_child(evidence)

	return panel


func _create_build_export_stage_panel(snapshot):
	var lines = []
	lines.append(_ui_text("Profile validation: BuildProfileSchemaParser / BuildProfileValidator", "Profile validation：BuildProfileSchemaParser / BuildProfileValidator"))
	lines.append("Metadata: BuildInfoGenerator -> " + BUILD_EXPORT_BUILD_INFO_PATH.replace("res://", ""))
	lines.append("Resource manifest: ResourceManifestGenerator -> " + BUILD_EXPORT_RESOURCE_MANIFEST_PATH.replace("res://", ""))
	lines.append(_ui_text("Preflight: BuildPreflightService checks profile, build-info, toolchain, generated config, packages, Platform SDK ADR, release diagnostics.", "Preflight：BuildPreflightService 检查 profile、build-info、toolchain、generated config、package、Platform SDK ADR 和 release diagnostic。"))
	lines.append(_ui_text("Export boundary: BuildExportBoundaryService validates preset, generated artifacts, artifact path, Platform SDK and signing boundary.", "Export boundary：BuildExportBoundaryService 校验 preset、generated artifact、artifact path、Platform SDK 和 signing boundary。"))
	lines.append(_ui_text("Real export matrix: gf-build-export-matrix invokes Godot export per matrix entry; refresh never runs it.", "Real export matrix：gf-build-export-matrix 会按 matrix entry 调用 Godot export；Refresh 永远不会运行它。"))
	lines.append(_ui_text("Registered GF-BUILD tests: %d", "已注册 GF-BUILD test：%d") % int(snapshot.get("test_count", 0)))
	return _create_info_panel(_ui_text("GF-BUILD Stages", "GF-BUILD 阶段"), _join_array(lines, "\n"))


func _create_build_export_matrix_panel(snapshot):
	var box = VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 8)

	var title = Label.new()
	title.text = _ui_text("Export Matrix", "Export Matrix 导出矩阵")
	box.add_child(title)

	var entries = snapshot.get("entries", [])
	if typeof(entries) != TYPE_ARRAY or entries.size() == 0:
		var empty = Label.new()
		empty.text = _ui_text("No export matrix entries were loaded.", "没有加载到 export matrix entry。")
		_make_muted(empty)
		box.add_child(empty)
		return box

	for entry in entries:
		if typeof(entry) == TYPE_DICTIONARY:
			box.add_child(_create_build_export_matrix_row(entry))

	return box


func _create_build_export_matrix_row(entry):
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
	title.text = "%s  %s" % [str(entry.get("id", "unknown")), str(entry.get("target_platform", ""))]
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)

	var status = Label.new()
	status.text = str(entry.get("status", "Unknown"))
	status.add_theme_color_override("font_color", _dashboard_status_color(str(entry.get("status_kind", "info"))))
	header.add_child(status)

	var detail = Label.new()
	detail.text = "Profile: %s | Preset: %s | Artifact: %s | Hosted CI: %s" % [
		str(entry.get("profile_state", "")),
		str(entry.get("preset_state", "")),
		str(entry.get("artifact_state", "")),
		str(entry.get("hosted_ci_state", ""))
	]
	detail.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(detail)
	box.add_child(detail)

	var path = Label.new()
	path.text = _shorten("profile=%s | preset=%s | artifact=%s" % [
		str(entry.get("profile", "")),
		str(entry.get("preset", "")),
		str(entry.get("artifact", ""))
	], 180)
	path.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(path)
	box.add_child(path)

	return panel


func _create_build_export_artifact_panel(snapshot):
	var lines = []
	lines.append(_ui_text("PASS artifacts: %d", "PASS artifact：%d") % int(snapshot.get("pass_count", 0)))
	lines.append(_ui_text("BLOCKED artifacts: %d", "BLOCKED artifact：%d") % int(snapshot.get("blocked_count", 0)))
	lines.append(_ui_text("MANUAL handoff: %d", "MANUAL handoff：%d") % int(snapshot.get("manual_count", 0)))
	lines.append(_ui_text("NOT RUN / missing optional: %d", "NOT RUN / missing optional：%d") % int(snapshot.get("not_run_count", 0)))
	lines.append("Build-info: " + _build_export_file_state_text(BUILD_EXPORT_BUILD_INFO_PATH))
	lines.append("Resource manifest: " + _build_export_file_state_text(BUILD_EXPORT_RESOURCE_MANIFEST_PATH))
	lines.append("Export presets: " + _build_export_file_state_text(BUILD_EXPORT_PRESETS_PATH))
	lines.append("Export matrix: " + _build_export_file_state_text(BUILD_EXPORT_MATRIX_PATH))
	return _create_info_panel(_ui_text("Artifacts And Generated Metadata", "Artifact 与 Generated Metadata"), _join_array(lines, "\n"))


func _create_build_export_evidence_panel(snapshot):
	var lines = []
	lines.append(_ui_text("CLI command evidence: ", "CLI command evidence：") + _build_export_file_state_text(BUILD_EXPORT_CLI_EVIDENCE_PATH))
	lines.append(_ui_text("Real export artifact evidence: ", "Real export artifact evidence：") + _build_export_file_state_text(BUILD_EXPORT_REAL_EVIDENCE_PATH))
	lines.append(_ui_text("Production baseline closure evidence: ", "Production baseline closure evidence：") + _build_export_file_state_text(BUILD_EXPORT_CLOSURE_EVIDENCE_PATH))
	lines.append("Release profile Epic: " + _build_export_file_state_text(BUILD_EXPORT_PROFILE_CONTRACT_EPIC_PATH))
	lines.append("Real export Epic: " + _build_export_file_state_text(BUILD_EXPORT_REAL_EXPORT_EPIC_PATH))
	lines.append("CLI service: " + _build_export_file_state_text(BUILD_EXPORT_CLI_SERVICE_PATH))
	lines.append("Preflight service: " + _build_export_file_state_text(BUILD_EXPORT_PREFLIGHT_SERVICE_PATH))
	lines.append("Artifact verifier: " + _build_export_file_state_text(BUILD_EXPORT_ARTIFACT_VERIFIER_PATH))
	lines.append("Hosted CI workflow: " + _build_export_file_state_text(BUILD_EXPORT_HOSTED_WORKFLOW_PATH))
	return _create_info_panel(_ui_text("Evidence And Tooling Sources", "Evidence 与 Tooling Sources"), _join_array(lines, "\n"))


func _create_build_export_cli_result_panel():
	var summary = build_preflight_summary
	var lines = []
	lines.append("Command: %s" % str(summary.get("command", "unknown")))
	lines.append("Stage: %s" % str(summary.get("stage", "unknown")))
	lines.append("Status: %s" % str(summary.get("status", "Unknown")))
	lines.append("Exit Code: %s" % str(summary.get("exit_code", build_preflight_exit_code)))
	lines.append("Profile Id: %s" % str(summary.get("profile_id", "")))
	lines.append("Target Platform: %s" % str(summary.get("target_platform", "")))
	lines.append("Summary: %s" % str(summary.get("summary", "")))
	var issues = summary.get("issues", [])
	if typeof(issues) == TYPE_ARRAY and issues.size() > 0:
		lines.append("Issues:")
		var count = min(issues.size(), 10)
		for index in range(count):
			lines.append("- " + str(issues[index]))
		if issues.size() > count:
			lines.append("- %d more issue(s) available in Raw GF-BUILD Output." % (issues.size() - count))
	else:
		lines.append("Issues: none")
	return _create_info_panel(_ui_text("Latest CLI Preflight Result", "最新 CLI Preflight Result"), _join_array(lines, "\n"))


func _create_build_export_limits_panel():
	return _create_info_panel(
		_ui_text("Build / Export Boundary", "Build / Export 边界"),
		_join_array(_ui_lines([
			["- Refresh is read-only: it parses profiles, presets, artifacts, evidence, and source files only.", "- Refresh 是 read-only：只解析 profile、preset、artifact、evidence 和 source file。"],
			["- Run Linux Preflight writes deterministic GF-BUILD evidence through the existing CLI; it does not invoke Godot export.", "- Run Linux Preflight 通过现有 CLI 写入确定性 GF-BUILD evidence；不会调用 Godot export。"],
			["- Real export matrix is not run automatically because it invokes Godot export and platform toolchains.", "- Real export matrix 不会自动运行，因为它会调用 Godot export 和平台 toolchain。"],
			["- Android remains blocked until local Godot Android export settings and Java SDK path are valid on this machine or CI closes the blocker.", "- Android 会保持 BLOCKED，直到本机 Godot Android export setting 与 Java SDK path 有效，或 CI 关闭该 blocker。"],
			["- iOS remains manual handoff without Apple Team, provisioning, signing, notarization, and store submission setup.", "- iOS 在缺少 Apple Team、provisioning、signing、notarization 和 store submission setup 时保持 manual handoff。"],
			["- SDK, hot update, CDN upload, signing secrets, and store submission are outside this module.", "- SDK、hot update、CDN upload、signing secret 和 store submission 不属于此模块。"]
		]), "\n")
	)


func _preview_build_export_matrix_command():
	var lines = []
	lines.append(_ui_text("GF-BUILD real export matrix command", "GF-BUILD real export matrix command"))
	lines.append("")
	lines.append("dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . gf-build-export-matrix \\")
	lines.append("  --matrix profiles/export-matrix-debug.json \\")
	lines.append("  --godot-bin <Godot 4.7 .NET executable> \\")
	lines.append("  --evidence ccgs-data/production/qa/evidence/gf-build-real-export-artifacts.md")
	lines.append("")
	lines.append(_ui_text(
		"This command is intentionally preview-only in the editor panel. It can run real Godot exports and can fail on machine-local export template, Android JDK, signing, or platform SDK setup.",
		"此命令在 Editor panel 中故意只做 preview。它会运行真实 Godot export，可能因本机 export template、Android JDK、signing 或 platform SDK setup 失败。"
	))
	_show_preview(_join_array(lines, "\n"))


func _preview_build_export_evidence():
	var lines = []
	for path in [BUILD_EXPORT_REAL_EVIDENCE_PATH, BUILD_EXPORT_CLOSURE_EVIDENCE_PATH, BUILD_EXPORT_CLI_EVIDENCE_PATH]:
		lines.append("=== " + path.replace("res://", "") + " ===")
		if FileAccess.file_exists(path):
			lines.append(_shorten_multiline(FileAccess.get_file_as_string(path), 1400))
		else:
			lines.append("Missing")
		lines.append("")
	_show_preview(_shorten_multiline(_join_array(lines, "\n"), 4200))


func _add_luban_config_tab():
	var scroll = _create_scroll_tab(LUBAN_TAB_NAME)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 10)
	scroll.add_child(list)

	var snapshot = _luban_snapshot()
	list.add_child(_create_luban_header(snapshot))
	list.add_child(_create_luban_status_grid(snapshot))
	list.add_child(_create_luban_actions_panel(snapshot))
	list.add_child(_create_luban_source_panel(snapshot))
	list.add_child(_create_luban_generated_tables_panel(snapshot))
	list.add_child(_create_luban_runtime_panel(snapshot))
	list.add_child(_create_luban_latest_output_panel())
	list.add_child(_create_luban_boundary_panel())

	tabs.add_child(scroll)


func _create_luban_header(snapshot):
	return _create_info_panel(
		_ui_text("Luban / Config Workbench", "Luban / Config 转表工作台"),
		_ui_text(
			"%s\n%s\nThis module is a local table-generation workbench: Refresh scans files, Generate Tables invokes the project script, and runtime wiring remains a separate status layer.",
			"%s\n%s\n此模块是本机 table-generation workbench：Refresh 只扫描文件，Generate Tables 调用项目脚本，runtime wiring 是独立状态层。"
		) % [
			str(snapshot.get("overall_value", "Unknown")),
			str(snapshot.get("overall_detail", "No Luban snapshot was calculated."))
		]
	)


func _create_luban_status_grid(snapshot):
	var grid = GridContainer.new()
	grid.columns = 2
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)

	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Toolchain", "Toolchain 工具链"),
		str(snapshot.get("toolchain_value", "Unknown")),
		str(snapshot.get("toolchain_detail", "")),
		str(snapshot.get("toolchain_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("One-click Scripts", "One-click Scripts 一键脚本"),
		str(snapshot.get("scripts_value", "Unknown")),
		str(snapshot.get("scripts_detail", "")),
		str(snapshot.get("scripts_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Source Tables", "Source Tables 源表"),
		_ui_text("%d workbook(s)", "%d 个 workbook") % int(snapshot.get("source_count", 0)),
		_ui_text("%d define file(s) under Luban/Config.", "Luban/Config 下 %d 个 define file。") % int(snapshot.get("define_count", 0)),
		str(snapshot.get("source_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Generated Outputs", "Generated Outputs 生成产物"),
		"%d bytes / %d C#" % [int(snapshot.get("byte_count", 0)), int(snapshot.get("code_count", 0))],
		_ui_text("Dynamic scan of addons/game_framework/generated/config.", "动态扫描 addons/game_framework/generated/config。"),
		str(snapshot.get("generated_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Runtime Wiring", "Runtime Wiring 运行时接线"),
		_ui_text("%d wired / %d declared", "%d wired / %d declared") % [int(snapshot.get("wired_count", 0)), int(snapshot.get("runtime_declared_count", 0))],
		"Generated-only %d | missing bytes %d." % [
			int(snapshot.get("generated_only_count", 0)),
			int(snapshot.get("missing_byte_count", 0))
		],
		str(snapshot.get("runtime_kind", "info"))
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Latest Generate", "Latest Generate 最近转表"),
		_luban_generation_status_value(),
		_luban_generation_status_detail(),
		_luban_generation_status_kind()
	))

	return grid


func _create_luban_actions_panel(snapshot):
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

	var title = Label.new()
	title.text = _ui_text("Table generation actions", "转表操作 Table generation")
	box.add_child(title)

	var note = Label.new()
	note.text = _ui_text(
		"Generate Tables runs the repository script for this OS. It may update generated C# and .bytes files under addons/game_framework/generated/config; it does not edit source workbooks or machine-local SDK paths.",
		"Generate Tables 会运行当前 OS 对应的仓库脚本，可能更新 addons/game_framework/generated/config 下的 generated C# 和 .bytes；不会编辑源 workbook，也不会写本机 SDK 路径。"
	)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(note)
	box.add_child(note)

	var actions = HBoxContainer.new()
	actions.add_theme_constant_override("separation", 6)
	box.add_child(actions)

	var refresh = Button.new()
	refresh.text = "Refresh Snapshot"
	refresh.tooltip_text = _ui_text(
		"Rescan Luban source workbooks, generated outputs, and runtime table declarations without running the generator.",
		"重新扫描 Luban source workbook、generated output 和 runtime table declaration，不运行 generator。"
	)
	refresh.disabled = is_installing
	refresh.pressed.connect(_refresh_full_manager)
	actions.add_child(refresh)

	var generate = Button.new()
	generate.text = "Generate Tables"
	generate.tooltip_text = _ui_text(
		"Run Luban/gen_client_bin.sh on macOS/Linux or Luban/gen_client_bin.bat on Windows.",
		"macOS/Linux 运行 Luban/gen_client_bin.sh；Windows 运行 Luban/gen_client_bin.bat。"
	)
	generate.disabled = is_installing or not _luban_can_run_generate(snapshot)
	generate.pressed.connect(_request_luban_generate)
	actions.add_child(generate)

	var dry_run = Button.new()
	dry_run.text = "Dry Run Paths"
	dry_run.tooltip_text = _ui_text(
		"Run the script --print-paths branch to confirm output directories without writing generated files.",
		"运行脚本的 --print-paths 分支，只确认输出目录，不写 generated file。"
	)
	dry_run.disabled = is_installing or not _luban_can_run_generate(snapshot)
	dry_run.pressed.connect(_run_luban_print_paths)
	actions.add_child(dry_run)

	var command = Button.new()
	command.text = "Preview Command"
	command.tooltip_text = _ui_text(
		"Show the platform-specific generation command without running it.",
		"仅显示当前平台的 generation command，不执行。"
	)
	command.pressed.connect(_preview_luban_command)
	actions.add_child(command)

	var runtime_debug = Button.new()
	runtime_debug.text = "Open Runtime Debug"
	runtime_debug.tooltip_text = _ui_text(
		"Open the read-only GF-DEBUG module for live ConfigService state when a runtime report is available.",
		"当 runtime report 可用时，打开只读 GF-DEBUG 模块查看 ConfigService live 状态。"
	)
	runtime_debug.pressed.connect(_select_tab_by_name.bind(RUNTIME_DEBUG_TAB_NAME))
	actions.add_child(runtime_debug)

	return panel


func _create_luban_source_panel(snapshot):
	var lines = []
	lines.append(_ui_text("Config root: ", "Config root：") + _luban_file_state_text(LUBAN_CONFIG_PATH))
	lines.append(_ui_text("Luban tool: ", "Luban tool：") + _luban_file_state_text(LUBAN_DLL_PATH))
	lines.append(_ui_text("macOS/Linux script: ", "macOS/Linux script：") + _luban_file_state_text(LUBAN_GENERATE_SCRIPT_PATH))
	lines.append(_ui_text("Windows script: ", "Windows script：") + _luban_file_state_text(LUBAN_GENERATE_SCRIPT_WINDOWS_PATH))
	lines.append(_ui_text("Check scripts: sh %s | bat %s", "Check scripts：sh %s | bat %s") % [
		_present_text(FileAccess.file_exists(LUBAN_CHECK_SCRIPT_PATH)),
		_present_text(FileAccess.file_exists(LUBAN_CHECK_SCRIPT_WINDOWS_PATH))
	])
	lines.append("")
	lines.append(_ui_text("Source workbooks:", "Source workbooks 源表："))
	lines.append(_luban_file_list_text(
		snapshot.get("source_files", []),
		14,
		_ui_text("No source workbooks were found under Luban/Config/Datas.", "Luban/Config/Datas 下没有找到 source workbook。")
	))
	lines.append("")
	lines.append(_ui_text("Define files:", "Define files 定义文件："))
	lines.append(_luban_file_list_text(
		snapshot.get("define_files", []),
		8,
		_ui_text("No define files were found under Luban/Config/Defines.", "Luban/Config/Defines 下没有找到 define file。")
	))
	return _create_info_panel(_ui_text("Source And Toolchain", "Source 与 Toolchain"), _join_array(lines, "\n"))


func _create_luban_generated_tables_panel(snapshot):
	var box = VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 8)

	var title = Label.new()
	title.text = _ui_text("Generated Table Map", "Generated Table Map 生成表映射")
	box.add_child(title)

	var entries = snapshot.get("entries", [])
	if typeof(entries) != TYPE_ARRAY or entries.size() == 0:
		var empty = Label.new()
		empty.text = _ui_text("No generated bytes or runtime table declarations were found.", "没有找到 generated bytes 或 runtime table declaration。")
		_make_muted(empty)
		box.add_child(empty)
		return box

	for entry in entries:
		if typeof(entry) == TYPE_DICTIONARY:
			box.add_child(_create_luban_table_row(entry))

	return box


func _create_luban_table_row(entry):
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
	title.text = str(entry.get("table_key", "unknown"))
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)

	var status = Label.new()
	status.text = str(entry.get("status", "Unknown"))
	status.add_theme_color_override("font_color", _dashboard_status_color(str(entry.get("status_kind", "info"))))
	header.add_child(status)

	var type_label = Label.new()
	type_label.text = _shorten(_ui_text("Type: %s | Category: %s | Required for Core Boot: %s", "Type：%s | Category：%s | Required for Core Boot：%s") % [
		str(entry.get("type_name", "unknown")),
		str(entry.get("category", "Generated")),
		str(entry.get("required_for_core_boot", "false"))
	], 180)
	type_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(type_label)
	box.add_child(type_label)

	var states = Label.new()
	states.text = _ui_text("bytes=%s | Tables.cs=%s | runtime definition=%s | loader switch=%s", "bytes=%s | Tables.cs=%s | runtime definition=%s | loader switch=%s") % [
		str(entry.get("bytes_state", "")),
		str(entry.get("tables_root_state", "")),
		str(entry.get("runtime_definition_state", "")),
		str(entry.get("loader_state", ""))
	]
	states.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(states)
	box.add_child(states)

	return panel


func _create_luban_runtime_panel(snapshot):
	var lines = []
	lines.append(_ui_text("Runtime options: ", "Runtime options：") + _luban_file_state_text(LUBAN_RUNTIME_OPTIONS_PATH))
	lines.append(_ui_text("Runtime loader: ", "Runtime loader：") + _luban_file_state_text(LUBAN_RUNTIME_LOADER_PATH))
	lines.append(_ui_text("Config service: ", "Config service：") + _luban_file_state_text(LUBAN_CONFIG_SERVICE_PATH))
	lines.append(_ui_text("Default startup reader: ", "Default startup reader：") + _luban_file_state_text(LUBAN_DEFAULT_STARTUP_READER_PATH))
	lines.append("Tables.cs root: " + _luban_file_state_text(LUBAN_TABLES_ROOT_PATH))
	lines.append("")
	lines.append(_ui_text("Runtime declared tables: %d", "Runtime declared tables：%d") % int(snapshot.get("runtime_declared_count", 0)))
	lines.append(_ui_text("Loader switch tables: %d", "Loader switch tables：%d") % int(snapshot.get("loader_declared_count", 0)))
	lines.append(_ui_text("Generated root tables: %d", "Generated root tables：%d") % int(snapshot.get("tables_root_count", 0)))
	lines.append(_ui_text("Generated-only tables: %d", "Generated-only tables：%d") % int(snapshot.get("generated_only_count", 0)))
	lines.append("")
	lines.append(_ui_text(
		"Runtime state is not inferred from file presence. Use Runtime Debug after boot to confirm ConfigService.IsLoaded and table count.",
		"Runtime state 不从文件存在性推断。Core boot 后请用 Runtime Debug 确认 ConfigService.IsLoaded 和 table count。"
	))
	return _create_info_panel(_ui_text("Runtime Consumption Boundary", "Runtime Consumption Boundary 运行时消费边界"), _join_array(lines, "\n"))


func _create_luban_latest_output_panel():
	var lines = []
	if luban_generation_has_run:
		lines.append("Generate Tables: exit %d" % luban_generation_exit_code)
		lines.append(_shorten_multiline_with_tail(luban_generation_output, 2400) if luban_generation_output != "" else _ui_text("No process output.", "没有 process output。"))
	else:
		lines.append(_ui_text("Generate Tables: NOT RUN in this editor session.", "Generate Tables：当前 Editor session 尚未运行。"))

	if luban_dry_run_has_run:
		lines.append("")
		lines.append("Dry Run Paths: exit %d" % luban_dry_run_exit_code)
		lines.append(_shorten_multiline_with_tail(luban_dry_run_output, 1200) if luban_dry_run_output != "" else _ui_text("No process output.", "没有 process output。"))
	return _create_info_panel(_ui_text("Latest Luban Command Output", "Latest Luban Command Output 最近输出"), _join_array(lines, "\n"))


func _create_luban_boundary_panel():
	return _create_info_panel(
		_ui_text("Luban Module Boundary", "Luban Module Boundary 模块边界"),
		_join_array(_ui_lines([
			["- Refresh is read-only and scans source workbooks, generated files, and runtime declarations.", "- Refresh 是 read-only，只扫描 source workbook、generated file 和 runtime declaration。"],
			["- Generate Tables may rewrite generated C# and .bytes files under addons/game_framework/generated/config.", "- Generate Tables 可能重写 addons/game_framework/generated/config 下的 generated C# 和 .bytes。"],
			["- New source workbooks are visible in Source Tables immediately; new runtime table keys become visible after generation creates .bytes or Tables.cs references.", "- 新增 source workbook 会立刻出现在 Source Tables；新的 runtime table key 要在生成出 .bytes 或 Tables.cs 引用后才进入映射。"],
			["- Generated Only means the table exists as generated output but has not been wired into ConfigGeneratedTablesLoadOptions and GeneratedConfigTablesLoader.", "- Generated Only 表示表已经有 generated output，但尚未接入 ConfigGeneratedTablesLoadOptions 和 GeneratedConfigTablesLoader。"],
			["- Runtime Loaded is not claimed by this panel unless a runtime/debug report proves ConfigService loaded the table.", "- 除非 runtime/debug report 证明 ConfigService 已加载该表，否则此面板不声明 Runtime Loaded。"],
			["- The module does not edit Excel workbooks, install SDKs, run hot update, or write machine-local paths.", "- 此模块不编辑 Excel workbook、不安装 SDK、不运行 hot update，也不写本机路径。"]
		]), "\n")
	)


func _request_luban_generate():
	if is_installing:
		_set_status(_ui_text("Another GameFramework command is already running.", "另一个 GameFramework command 正在运行。"))
		return

	pending_install_id = ""
	pending_install_category = ""
	pending_ai_args = []
	pending_ai_label = ""
	pending_luban_action = "generate"
	confirm_dialog.title = _ui_text("Generate Luban Tables", "生成 Luban Tables")
	confirm_dialog.dialog_text = _luban_generate_confirm_text()
	confirm_dialog.popup_centered()


func _run_luban_generate():
	if is_installing:
		_set_status(_ui_text("Another GameFramework command is already running.", "另一个 GameFramework command 正在运行。"))
		return

	is_installing = true
	_rebuild_tabs()
	_select_tab_by_name(LUBAN_TAB_NAME)
	_set_status(_ui_text("Generating Luban tables...", "正在生成 Luban tables..."))

	var result = _execute_luban_script([])
	luban_generation_has_run = true
	luban_generation_exit_code = int(result.get("exit_code", -1))
	luban_generation_output = str(result.get("output", ""))

	if luban_generation_exit_code == 0:
		_refresh_editor_filesystem()

	is_installing = false
	_rebuild_tabs()
	_select_tab_by_name(LUBAN_TAB_NAME)

	if luban_generation_exit_code == 0:
		_set_status(_ui_text("Luban table generation complete. ", "Luban 转表完成。 ") + _luban_generation_result_summary())
	else:
		_set_status(_ui_text("Luban table generation failed. Exit code: %d. %s", "Luban 转表失败。Exit code：%d。%s") % [
			luban_generation_exit_code,
			_shorten_tail(luban_generation_output, 220)
		])
		_show_luban_failure_preview("Generate Tables", result)


func _run_luban_print_paths():
	if is_installing:
		_set_status(_ui_text("Another GameFramework command is already running.", "另一个 GameFramework command 正在运行。"))
		return

	is_installing = true
	_rebuild_tabs()
	_select_tab_by_name(LUBAN_TAB_NAME)
	_set_status(_ui_text("Reading Luban output paths...", "正在读取 Luban output path..."))

	var result = _execute_luban_script(["--print-paths"])
	luban_dry_run_has_run = true
	luban_dry_run_exit_code = int(result.get("exit_code", -1))
	luban_dry_run_output = str(result.get("output", ""))

	is_installing = false
	_rebuild_tabs()
	_select_tab_by_name(LUBAN_TAB_NAME)

	if luban_dry_run_exit_code == 0:
		_set_status(_ui_text("Luban dry-run paths loaded.", "Luban dry-run path 已加载。"))
		_show_preview(_ui_text("Luban dry-run paths\n\nCommand: %s\n\n%s", "Luban dry-run paths\n\nCommand：%s\n\n%s") % [
			str(result.get("command", "")),
			luban_dry_run_output
		])
	else:
		_set_status(_ui_text("Luban dry-run failed. Exit code: %d. %s", "Luban dry-run 失败。Exit code：%d。%s") % [
			luban_dry_run_exit_code,
			_shorten_tail(luban_dry_run_output, 220)
		])
		_show_luban_failure_preview("Dry Run Paths", result)


func _preview_luban_command():
	var lines = []
	lines.append(_ui_text("Luban generation command", "Luban generation command"))
	lines.append("")
	if OS.get_name() == "Windows":
		lines.append("cmd.exe /C Luban\\gen_client_bin.bat")
		lines.append("cmd.exe /C Luban\\gen_client_bin.bat --print-paths")
	else:
		lines.append("bash Luban/gen_client_bin.sh")
		lines.append("bash Luban/gen_client_bin.sh --print-paths")
	lines.append("")
	lines.append(_ui_text("Output code path: addons/game_framework/generated/config", "Output code path：addons/game_framework/generated/config"))
	lines.append(_ui_text("Output data path: addons/game_framework/generated/config/bin", "Output data path：addons/game_framework/generated/config/bin"))
	lines.append("")
	lines.append(_ui_text(
		"The command uses repository-relative paths. A different computer still needs dotnet and the committed Luban tool files available locally.",
		"该命令使用 repository-relative path。换电脑后仍需要本机具备 dotnet，并且仓库内已提交的 Luban tool file 可用。"
	))
	_show_preview(_join_array(lines, "\n"))


func _execute_luban_script(extra_args):
	var output = []
	var args = PackedStringArray()
	var command = ""
	if OS.get_name() == "Windows":
		command = "cmd.exe"
		args.append("/C")
		args.append(ProjectSettings.globalize_path(LUBAN_GENERATE_SCRIPT_WINDOWS_PATH))
	else:
		command = "bash"
		args.append(ProjectSettings.globalize_path(LUBAN_GENERATE_SCRIPT_PATH))

	for value in extra_args:
		args.append(str(value))

	var exit_code = OS.execute(command, args, output, true)
	return {
		"exit_code": exit_code,
		"output": _join_array(output, "\n").strip_edges(),
		"command": command + " " + _join_array(args, " ")
	}


func _show_luban_failure_preview(label, result):
	var lines = []
	lines.append("%s failed" % label)
	lines.append("Exit Code: %d" % int(result.get("exit_code", -1)))
	lines.append("Command: %s" % str(result.get("command", "")))
	lines.append("")
	lines.append("Output:")
	lines.append(str(result.get("output", "")))
	_show_preview(_shorten_multiline_with_tail(_join_array(lines, "\n"), 8000))


func _luban_snapshot():
	var source_files = _collect_project_files(LUBAN_DATAS_PATH, ["xlsx"])
	var define_files = _collect_project_files(LUBAN_DEFINES_PATH, ["xml"])
	var code_files = _collect_project_files(LUBAN_GENERATED_CODE_PATH, ["cs"])
	var byte_files = _collect_project_files(LUBAN_GENERATED_BIN_PATH, ["bytes"])
	var runtime_defs = _luban_runtime_table_definitions()
	var loader_defs = _luban_loader_table_definitions()
	var tables_root_keys = _luban_tables_root_keys()

	var runtime_map = {}
	for definition in runtime_defs:
		if typeof(definition) == TYPE_DICTIONARY:
			runtime_map[str(definition.get("table_key", ""))] = definition

	var loader_map = {}
	for definition in loader_defs:
		if typeof(definition) == TYPE_DICTIONARY:
			loader_map[str(definition.get("table_key", ""))] = definition

	var tables_root_map = {}
	for key in tables_root_keys:
		tables_root_map[str(key)] = true

	var byte_map = {}
	for file_path in byte_files:
		var key = str(file_path).get_file().get_basename()
		if key != "":
			byte_map[key] = file_path

	var all_keys = {}
	for key in runtime_map.keys():
		all_keys[str(key)] = true
	for key in loader_map.keys():
		all_keys[str(key)] = true
	for key in tables_root_map.keys():
		all_keys[str(key)] = true
	for key in byte_map.keys():
		all_keys[str(key)] = true

	var sorted_keys = all_keys.keys()
	sorted_keys.sort()

	var entries = []
	var wired_count = 0
	var generated_only_count = 0
	var missing_required_count = 0
	var missing_optional_count = 0
	var missing_byte_count = 0
	for key in sorted_keys:
		var entry = _luban_table_entry(str(key), runtime_map, loader_map, tables_root_map, byte_map)
		entries.append(entry)
		match str(entry.get("status", "")):
			"Runtime Wired":
				wired_count += 1
			"Generated Only":
				generated_only_count += 1
			"Missing Bytes":
				missing_byte_count += 1
				if str(entry.get("required_for_core_boot", "false")) == "true":
					missing_required_count += 1
				else:
					missing_optional_count += 1

	var tool_exists = FileAccess.file_exists(LUBAN_DLL_PATH)
	var mac_script_exists = FileAccess.file_exists(LUBAN_GENERATE_SCRIPT_PATH)
	var windows_script_exists = FileAccess.file_exists(LUBAN_GENERATE_SCRIPT_WINDOWS_PATH)
	var config_exists = DirAccess.dir_exists_absolute(ProjectSettings.globalize_path(LUBAN_CONFIG_PATH))
	var generated_root_exists = DirAccess.dir_exists_absolute(ProjectSettings.globalize_path(LUBAN_GENERATED_CODE_PATH))
	var generated_bin_exists = DirAccess.dir_exists_absolute(ProjectSettings.globalize_path(LUBAN_GENERATED_BIN_PATH))

	var toolchain_value = "Ready" if tool_exists and config_exists else "Blocked"
	var toolchain_detail = _ui_text("Luban.dll and Config root are present.", "Luban.dll 和 Config root 已存在。") if toolchain_value == "Ready" else _ui_text("Luban.dll or Config root is missing.", "Luban.dll 或 Config root 缺失。")
	var toolchain_kind = "ok" if toolchain_value == "Ready" else "error"

	var scripts_value = "Mac/Win ready" if mac_script_exists and windows_script_exists else "Incomplete"
	var scripts_detail = _ui_text("gen_client_bin.sh and gen_client_bin.bat are present.", "gen_client_bin.sh 和 gen_client_bin.bat 已存在。") if scripts_value == "Mac/Win ready" else _ui_text("One-click generation script is missing for at least one OS.", "至少有一个 OS 缺少一键生成脚本。")
	var scripts_kind = "ok" if scripts_value == "Mac/Win ready" else "error"

	var source_kind = "ok" if source_files.size() > 0 and define_files.size() > 0 else "warning"
	var generated_kind = "ok" if byte_files.size() > 0 and code_files.size() > 0 and generated_root_exists and generated_bin_exists else "warning"
	var runtime_kind = "ok"
	if missing_required_count > 0:
		runtime_kind = "error"
	elif generated_only_count > 0 or missing_optional_count > 0:
		runtime_kind = "warning"

	var overall_value = "Ready"
	var overall_kind = "ok"
	var overall_detail = _ui_text("Source workbooks, generated outputs, and runtime wiring are aligned.", "Source workbook、generated output 和 runtime wiring 当前对齐。")
	if not tool_exists or not config_exists or not mac_script_exists or not windows_script_exists:
		overall_value = "Blocked"
		overall_kind = "error"
		overall_detail = _ui_text("Luban toolchain or one-click scripts are incomplete.", "Luban toolchain 或一键脚本不完整。")
	elif missing_required_count > 0:
		overall_value = "Blocked"
		overall_kind = "error"
		overall_detail = _ui_text("%d required runtime table(s) are missing generated bytes.", "%d 个 required runtime table 缺少 generated bytes。") % missing_required_count
	elif generated_only_count > 0 or missing_optional_count > 0:
		overall_value = "Degraded"
		overall_kind = "warning"
		overall_detail = _ui_text(
			"%d generated-only table(s), %d optional runtime table(s) missing bytes.",
			"%d 个 generated-only table，%d 个 optional runtime table 缺少 bytes。"
		) % [
			generated_only_count,
			missing_optional_count
		]
	elif byte_files.size() == 0:
		overall_value = "Not Generated"
		overall_kind = "warning"
		overall_detail = _ui_text("No generated .bytes files were found.", "没有找到 generated .bytes file。")

	return {
		"overall_value": overall_value,
		"overall_detail": overall_detail,
		"overall_kind": overall_kind,
		"toolchain_value": toolchain_value,
		"toolchain_detail": toolchain_detail,
		"toolchain_kind": toolchain_kind,
		"scripts_value": scripts_value,
		"scripts_detail": scripts_detail,
		"scripts_kind": scripts_kind,
		"source_kind": source_kind,
		"generated_kind": generated_kind,
		"runtime_kind": runtime_kind,
		"source_files": source_files,
		"define_files": define_files,
		"entries": entries,
		"source_count": source_files.size(),
		"define_count": define_files.size(),
		"code_count": code_files.size(),
		"byte_count": byte_files.size(),
		"runtime_declared_count": runtime_defs.size(),
		"loader_declared_count": loader_defs.size(),
		"tables_root_count": tables_root_keys.size(),
		"wired_count": wired_count,
		"generated_only_count": generated_only_count,
		"missing_required_count": missing_required_count,
		"missing_optional_count": missing_optional_count,
		"missing_byte_count": missing_byte_count,
		"tool_exists": tool_exists,
		"mac_script_exists": mac_script_exists,
		"windows_script_exists": windows_script_exists
	}


func _luban_table_entry(table_key, runtime_map, loader_map, tables_root_map, byte_map):
	var runtime_definition = runtime_map.get(table_key, {})
	var loader_definition = loader_map.get(table_key, {})
	var runtime_declared = typeof(runtime_definition) == TYPE_DICTIONARY and runtime_definition.size() > 0
	var loader_declared = typeof(loader_definition) == TYPE_DICTIONARY and loader_definition.size() > 0
	var tables_root_declared = tables_root_map.has(table_key)
	var bytes_present = byte_map.has(table_key)
	var required_for_core_boot = bool(runtime_definition.get("required_for_core_boot", false)) if runtime_declared else false
	var type_name = str(runtime_definition.get("type_name", ""))
	if type_name == "" and loader_declared:
		type_name = str(loader_definition.get("type_name", ""))
	if type_name == "":
		type_name = "not declared"

	var status = "Generated Only"
	var status_kind = "warning"
	if runtime_declared and loader_declared and bytes_present:
		status = "Runtime Wired"
		status_kind = "ok"
	elif runtime_declared and not bytes_present:
		status = "Missing Bytes"
		status_kind = "error" if required_for_core_boot else "warning"
	elif bytes_present and not runtime_declared:
		status = "Generated Only"
		status_kind = "warning"
	elif runtime_declared and not loader_declared:
		status = "Runtime Definition Only"
		status_kind = "warning"
	elif tables_root_declared and bytes_present:
		status = "Generated"
		status_kind = "warning"

	return {
		"table_key": table_key,
		"type_name": type_name,
		"category": str(runtime_definition.get("category", "Generated")) if runtime_declared else "Generated",
		"required_for_core_boot": "true" if required_for_core_boot else "false",
		"status": status,
		"status_kind": status_kind,
		"bytes_state": "present" if bytes_present else "missing",
		"tables_root_state": "declared" if tables_root_declared else "not declared",
		"runtime_definition_state": "declared" if runtime_declared else "not wired to runtime",
		"loader_state": "declared" if loader_declared else "not wired to loader"
	}


func _luban_runtime_table_definitions():
	if not FileAccess.file_exists(LUBAN_RUNTIME_OPTIONS_PATH):
		return []

	var text = FileAccess.get_file_as_string(LUBAN_RUNTIME_OPTIONS_PATH)
	var regex = RegEx.new()
	if regex.compile("Table\\(\"([^\"]+)\",\\s*\"([^\"]+)\",\\s*FrameworkPackageCategory\\.([A-Za-z0-9_]+),\\s*requiredForCoreBoot:\\s*(true|false)\\)") != OK:
		return []

	var definitions = []
	for result in regex.search_all(text):
		definitions.append({
			"table_key": result.get_string(1),
			"type_name": result.get_string(2),
			"category": result.get_string(3),
			"required_for_core_boot": result.get_string(4) == "true"
		})
	return definitions


func _luban_loader_table_definitions():
	if not FileAccess.file_exists(LUBAN_RUNTIME_LOADER_PATH):
		return []

	var text = FileAccess.get_file_as_string(LUBAN_RUNTIME_LOADER_PATH)
	var regex = RegEx.new()
	if regex.compile("\"([^\"]+)\"\\s*=>\\s*new\\s+([^\\(]+)\\(") != OK:
		return []

	var definitions = []
	var seen = {}
	for result in regex.search_all(text):
		var key = result.get_string(1)
		if seen.has(key):
			continue
		seen[key] = true
		definitions.append({
			"table_key": key,
			"type_name": result.get_string(2).strip_edges()
		})
	return definitions


func _luban_tables_root_keys():
	if not FileAccess.file_exists(LUBAN_TABLES_ROOT_PATH):
		return []

	var text = FileAccess.get_file_as_string(LUBAN_TABLES_ROOT_PATH)
	var regex = RegEx.new()
	if regex.compile("loader\\(\"([^\"]+)\"\\)") != OK:
		return []

	var keys = []
	var seen = {}
	for result in regex.search_all(text):
		var key = result.get_string(1)
		if seen.has(key):
			continue
		seen[key] = true
		keys.append(key)
	keys.sort()
	return keys


func _collect_project_files(root_path, extensions):
	var result = []
	var absolute_path = ProjectSettings.globalize_path(root_path)
	_collect_project_files_recursive(root_path, absolute_path, extensions, result)
	result.sort()
	return result


func _collect_project_files_recursive(res_path, absolute_path, extensions, result):
	if not DirAccess.dir_exists_absolute(absolute_path):
		return

	var dir = DirAccess.open(absolute_path)
	if dir == null:
		return

	dir.list_dir_begin()
	var file_name = dir.get_next()
	while file_name != "":
		if file_name != "." and file_name != "..":
			var child_res_path = res_path.path_join(file_name)
			var child_absolute_path = absolute_path.path_join(file_name)
			if dir.current_is_dir():
				_collect_project_files_recursive(child_res_path, child_absolute_path, extensions, result)
			else:
				var extension = file_name.get_extension().to_lower()
				if extensions.has(extension):
					result.append(child_res_path)
		file_name = dir.get_next()
	dir.list_dir_end()


func _luban_can_run_generate(snapshot):
	var tool_exists = bool(snapshot.get("tool_exists", false))
	if OS.get_name() == "Windows":
		return tool_exists and bool(snapshot.get("windows_script_exists", false))
	return tool_exists and bool(snapshot.get("mac_script_exists", false))


func _luban_generate_confirm_text():
	var lines = []
	lines.append(_ui_text("Generate Luban Tables", "生成 Luban Tables"))
	lines.append("")
	if OS.get_name() == "Windows":
		lines.append("Command: cmd.exe /C Luban\\gen_client_bin.bat")
	else:
		lines.append("Command: bash Luban/gen_client_bin.sh")
	lines.append("")
	lines.append(_ui_text("This may rewrite generated C# and .bytes files:", "此操作可能重写 generated C# 和 .bytes file："))
	lines.append("- addons/game_framework/generated/config")
	lines.append("- addons/game_framework/generated/config/bin")
	lines.append("")
	lines.append(_ui_text(
		"Source workbooks under Luban/Config/Datas are not edited by this action.",
		"此操作不会编辑 Luban/Config/Datas 下的 source workbook。"
	))
	return _join_array(lines, "\n")


func _luban_generation_result_summary():
	var snapshot = _luban_snapshot()
	return _ui_text(
		"%d generated byte file(s), %d runtime wired table(s), %d generated-only table(s).",
		"%d 个 generated byte file，%d 个 runtime wired table，%d 个 generated-only table。"
	) % [
		int(snapshot.get("byte_count", 0)),
		int(snapshot.get("wired_count", 0)),
		int(snapshot.get("generated_only_count", 0))
	]


func _luban_generation_status_value():
	if not luban_generation_has_run:
		return "NOT RUN"
	return "PASS" if luban_generation_exit_code == 0 else "FAILED"


func _luban_generation_status_detail():
	if not luban_generation_has_run:
		return _ui_text("No table generation command has run in this editor session.", "当前 Editor session 尚未运行 table generation command。")
	if luban_generation_exit_code == 0:
		return _luban_generation_result_summary()
	return _shorten(luban_generation_output, 150)


func _luban_generation_status_kind():
	if not luban_generation_has_run:
		return "warning"
	return "ok" if luban_generation_exit_code == 0 else "error"


func _luban_file_state_text(path):
	var res_path = _repo_to_res_path(path)
	if FileAccess.file_exists(res_path):
		return "present " + _build_export_file_size_text(res_path)
	if DirAccess.dir_exists_absolute(ProjectSettings.globalize_path(res_path)):
		return "present"
	return "missing at " + res_path


func _luban_file_list_text(files, limit, empty_text):
	if typeof(files) != TYPE_ARRAY or files.size() == 0:
		return empty_text

	var lines = []
	var count = min(files.size(), limit)
	for index in range(count):
		lines.append("- " + str(files[index]).replace("res://", ""))
	if files.size() > count:
		lines.append("- %d more file(s) hidden." % (files.size() - count))
	return _join_array(lines, "\n")


func _add_core_validation_tab():
	var scroll = _create_scroll_tab(CORE_VALIDATION_TAB_NAME)

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	list.size_flags_vertical = Control.SIZE_EXPAND_FILL
	list.add_theme_constant_override("separation", 10)
	scroll.add_child(list)

	var summary = _core_validation_active_summary()
	list.add_child(_create_core_validation_header(summary))
	list.add_child(_create_core_validation_status_grid(summary))
	list.add_child(_create_core_validation_actions_panel())
	list.add_child(_create_core_validation_local_snapshot_panel())

	if core_validation_has_run:
		list.add_child(_create_core_validation_sections_panel(summary))
		list.add_child(_create_core_validation_list_panel(_ui_text("Next Actions", "下一步 Next Actions"), summary.get("next_actions", []), _ui_text("No action required.", "无需处理。")))
		list.add_child(_create_core_validation_list_panel(_ui_text("Limits", "边界 Limits"), summary.get("limits", []), _ui_text("No explicit limits were reported.", "没有报告明确边界。")))
		list.add_child(_create_info_panel(_ui_text("Raw CLI Output", "Raw CLI Output 原始输出"), _core_validation_raw_output_text()))
	else:
		list.add_child(_create_info_panel(
			_ui_text("CLI report", "CLI report 报告"),
			_ui_text(
				"No core-validate run has been captured in this editor session. Use Run Core Validation to load the shared C# CoreValidationService report through the CLI.",
				"当前 Editor session 还没有捕获 core-validate 运行结果。使用 Run Core Validation 通过 CLI 加载共享 C# CoreValidationService report。"
			)
		))
		list.add_child(_create_core_validation_list_panel(_ui_text("Suggested Next Actions", "建议下一步"), summary.get("next_actions", []), _ui_text("Run Core Validation after local changes.", "本机修改后运行 Core Validation。")))
		list.add_child(_create_core_validation_list_panel(_ui_text("Limits", "边界 Limits"), summary.get("limits", []), _ui_text("Local snapshot only; command-line validation has not run.", "仅本机 snapshot；尚未运行 command-line validation。")))

	tabs.add_child(scroll)


func _create_core_validation_header(summary):
	var source = _ui_text("CLI proof captured in this editor session.", "当前 Editor session 已捕获 CLI proof。") if core_validation_has_run else _ui_text("Local editor snapshot only; CLI proof has not run in this editor session.", "仅本机 Editor snapshot；当前 session 尚未运行 CLI proof。")
	return _create_info_panel(
		_ui_text("Core Validation", "Core Validation 核心验证"),
		_ui_text(
			"%s\nOverall Status: %s | Core Bootable: %s | Exit Code: %s\nFindings: %s\nExit code policy: 0 when Runtime Core is bootable; 1 when a finding blocks Runtime Core boot.",
			"%s\nOverall Status：%s | Core Bootable：%s | Exit Code：%s\nFindings：%s\nExit code policy：Runtime Core bootable 时为 0；finding 阻塞 Runtime Core boot 时为 1。"
		) % [
			source,
			str(summary.get("overall_status", "Unknown")),
			str(summary.get("core_bootable", "unknown")),
			str(summary.get("exit_code", "not run")),
			str(summary.get("findings", "not run"))
		]
	)


func _create_core_validation_status_grid(summary):
	var grid = GridContainer.new()
	grid.columns = 2
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", 8)
	grid.add_theme_constant_override("v_separation", 8)

	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Overall Status", "Overall Status 总体状态"),
		str(summary.get("overall_status", "Unknown")),
		_ui_text("Shared Core validation status from CLI output.", "来自 CLI output 的共享 Core validation 状态。") if core_validation_has_run else _ui_text("Not command-line validated in this editor session.", "当前 Editor session 尚未 command-line validated。"),
		_core_validation_overall_kind(summary)
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Core Bootable", "Core Bootable 可启动"),
		str(summary.get("core_bootable", "unknown")),
		_ui_text("Runtime Core boot gate. Non-blocking local drift can still be degraded.", "Runtime Core boot gate；非阻塞本机 drift 仍可能显示 Degraded。"),
		_core_validation_bootable_kind(summary)
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Exit Code", "Exit Code 退出码"),
		str(summary.get("exit_code", "not run")),
		_ui_text("0 means bootable; non-zero means a Core boot blocker or CLI failure.", "0 表示 bootable；非 0 表示 Core boot blocker 或 CLI failure。"),
		_core_validation_exit_kind(summary)
	))
	grid.add_child(_create_dashboard_status_tile(
		_ui_text("Findings", "Findings 问题"),
		str(summary.get("findings", "not run")),
		_ui_text("Blocking and non-blocking findings remain visible in sections below.", "blocking 与 non-blocking finding 会继续显示在下方 section。"),
		_core_validation_findings_kind(summary)
	))

	return grid


func _create_core_validation_actions_panel():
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

	var title = Label.new()
	title.text = _ui_text("Validation actions", "验证操作 Validation actions")
	box.add_child(title)

	var note = Label.new()
	note.text = _ui_text(
		"Run Core Validation executes dotnet core-validate against the project root. It reads manifests, lock state, project settings text, diagnostics, and AI tooling status; it does not install packages or write local AI state.",
		"Run Core Validation 会针对项目根目录执行 dotnet core-validate。它读取 manifest、lock state、project settings text、diagnostics 和 AI tooling status；不会安装 package，也不会写本机 AI state。"
	)
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(note)
	box.add_child(note)

	var actions = HBoxContainer.new()
	actions.add_theme_constant_override("separation", 6)
	box.add_child(actions)

	var run = Button.new()
	run.text = "Run Core Validation"
	run.tooltip_text = _ui_text(
		"Run the shared C# core-validate command and render its deterministic section report.",
		"运行共享 C# core-validate command，并渲染确定性的 section report。"
	)
	run.disabled = is_installing
	run.pressed.connect(_run_core_validation)
	actions.add_child(run)

	var refresh = Button.new()
	refresh.text = "Refresh Snapshot"
	refresh.tooltip_text = _ui_text(
		"Reload manifests, lock file, AI state, and local editor snapshot without running the CLI.",
		"重新加载 manifest、lock file、AI state 和本机 Editor snapshot，不运行 CLI。"
	)
	refresh.disabled = is_installing
	refresh.pressed.connect(_refresh_full_manager)
	actions.add_child(refresh)

	var core = Button.new()
	core.text = "Preview Core"
	core.tooltip_text = _ui_text(
		"Preview Core installable entries and manual boundaries without changing files.",
		"预览 Core installable entry 和 manual boundary，不修改文件。"
	)
	core.pressed.connect(_preview_core_install)
	actions.add_child(core)

	var installed_button = Button.new()
	installed_button.text = "Open Installed"
	installed_button.tooltip_text = _ui_text(
		"Inspect entries recorded in framework.addons.lock.json.",
		"查看 framework.addons.lock.json 中记录的 entry。"
	)
	installed_button.pressed.connect(_select_tab_by_name.bind("Installed"))
	actions.add_child(installed_button)

	return panel


func _create_core_validation_local_snapshot_panel():
	var lines = []
	lines.append(_ui_text("Core Autoload: ", "Core Autoload：") + _core_autoload_status_text())
	lines.append(_ui_text("Main scene: ", "Main scene：") + _project_main_scene_text())
	lines.append(_ui_text("Manifest: %d entries, %d installable, %d manual, %d installed lock entries.", "Manifest：%d 个 entry，%d 个 installable，%d 个 manual，%d 个 installed lock entry。") % [
		addons.size(),
		_installable_addon_count(),
		_manual_addon_count(),
		installed.size()
	])
	lines.append(_ui_text("Locked target missing: %d", "Locked target missing：%d") % _locked_target_missing_count())
	lines.append("AI / CCGS: " + _ai_next_step_text())
	lines.append(_ui_text(
		"Boundary: this snapshot is editor-local. Only the Run Core Validation action records CLI exit-code proof.",
		"Boundary：此 snapshot 是 editor-local；只有 Run Core Validation 会记录 CLI exit-code proof。"
	))
	return _create_info_panel(_ui_text("Local Snapshot", "Local Snapshot 本机快照"), _join_array(lines, "\n"))


func _create_core_validation_sections_panel(summary):
	var box = VBoxContainer.new()
	box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	box.add_theme_constant_override("separation", 8)

	var title = Label.new()
	title.text = _ui_text("Validation Sections", "Validation Sections 验证分区")
	box.add_child(title)

	var sections = summary.get("sections", [])
	if typeof(sections) != TYPE_ARRAY or sections.size() == 0:
		var empty = Label.new()
		empty.text = _ui_text("No sections were parsed from the latest CLI output.", "没有从最新 CLI output 解析到 section。")
		_make_muted(empty)
		box.add_child(empty)
		return box

	for section in sections:
		if typeof(section) == TYPE_DICTIONARY:
			box.add_child(_create_core_validation_section_panel(section))

	return box


func _create_core_validation_section_panel(section):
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
	title.text = str(section.get("name", "Unknown Section"))
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header.add_child(title)

	var status = Label.new()
	status.text = str(section.get("status", "Unknown"))
	status.add_theme_color_override("font_color", _dashboard_status_color(_core_validation_status_text_kind(status.text)))
	header.add_child(status)

	var meta = Label.new()
	meta.text = str(section.get("meta", ""))
	meta.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(meta)
	box.add_child(meta)

	var summary = Label.new()
	summary.text = _ui_text("Summary: ", "Summary：") + str(section.get("summary", ""))
	summary.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(summary)
	box.add_child(summary)

	var findings = section.get("findings", [])
	if typeof(findings) == TYPE_ARRAY and findings.size() > 0:
		var count = min(findings.size(), 8)
		for index in range(count):
			if typeof(findings[index]) == TYPE_DICTIONARY:
				box.add_child(_create_core_validation_finding_label(findings[index]))
		if findings.size() > count:
			var more = Label.new()
			more.text = _ui_text("%d more finding(s) hidden in the raw CLI output below.", "还有 %d 个 finding 隐藏在下方 raw CLI output 中。") % (findings.size() - count)
			_make_muted(more)
			box.add_child(more)
	else:
		var empty = Label.new()
		empty.text = _ui_text("No findings in this section.", "此 section 没有 finding。")
		_make_muted(empty)
		box.add_child(empty)

	return panel


func _create_core_validation_finding_label(finding):
	var label = Label.new()
	label.text = _format_core_validation_finding(finding)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.add_theme_color_override("font_color", _dashboard_status_color(_core_validation_finding_kind(finding)))
	return label


func _create_core_validation_list_panel(title, values, empty_text):
	var lines = []
	var seen = {}
	if typeof(values) == TYPE_ARRAY:
		for value in values:
			var text = str(value).strip_edges()
			if text != "" and not seen.has(text):
				seen[text] = true
				lines.append("- " + text)

	if lines.size() == 0:
		lines.append(empty_text)
	elif lines.size() > 10:
		var hidden_count = lines.size() - 10
		lines = lines.slice(0, 10)
		lines.append(_ui_text("- %d more item(s) available in Raw CLI Output.", "- 还有 %d 个 item 可在 Raw CLI Output 中查看。") % hidden_count)

	return _create_info_panel(title, _join_array(lines, "\n"))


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
	pending_luban_action = ""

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
	pending_luban_action = ""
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
	pending_luban_action = ""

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
	pending_luban_action = ""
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
		pending_luban_action = ""
		_run_cli_install_addon(addon_id)
		return

	if pending_install_category != "":
		var category = pending_install_category
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		pending_luban_action = ""
		_run_cli_install_category(category)
		return

	if pending_ai_args.size() > 0:
		var command_args = pending_ai_args.duplicate()
		var label = pending_ai_label
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		pending_luban_action = ""
		_run_cli_ai(command_args, label)
		return

	if pending_luban_action != "":
		var action = pending_luban_action
		pending_install_id = ""
		pending_install_category = ""
		pending_ai_args = []
		pending_ai_label = ""
		pending_luban_action = ""
		if action == "generate":
			_run_luban_generate()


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


func _run_core_validation():
	if is_installing:
		_set_status(_ui_text("Another GameFramework command is already running.", "另一个 GameFramework command 正在运行。"))
		return

	is_installing = true
	_rebuild_tabs()
	_select_tab_by_name(CORE_VALIDATION_TAB_NAME)
	_set_status(_ui_text("Running Core Validation...", "正在运行 Core Validation..."))

	var output = []
	var args = PackedStringArray()
	args.append("run")
	args.append("--project")
	args.append(ProjectSettings.globalize_path(CLI_PROJECT_PATH))
	args.append("--")
	args.append(ProjectSettings.globalize_path("res://"))
	args.append("core-validate")
	args.append("--godot-bin")
	args.append(OS.get_executable_path())

	var exit_code = OS.execute("dotnet", args, output, true)
	_read_state()

	core_validation_has_run = true
	core_validation_exit_code = exit_code
	core_validation_output = _join_array(output, "\n").strip_edges()
	if core_validation_output == "" and exit_code != 0:
		core_validation_output = "dotnet command failed with exit code " + str(exit_code) + "."
	core_validation_summary = _parse_core_validation_output(core_validation_output, exit_code)

	is_installing = false
	_rebuild_tabs()
	_select_tab_by_name(CORE_VALIDATION_TAB_NAME)

	var overall = str(core_validation_summary.get("overall_status", "Unknown"))
	var bootable = str(core_validation_summary.get("core_bootable", "unknown"))
	var findings = str(core_validation_summary.get("findings", "unknown"))
	if exit_code == 0:
		_set_status(_ui_text("Core Validation complete. Overall Status: %s. Core Bootable: %s. Findings: %s.", "Core Validation 完成。Overall Status：%s。Core Bootable：%s。Findings：%s。") % [overall, bootable, findings])
	else:
		_set_status(_ui_text("Core Validation failed. Exit code: %d. Overall Status: %s. Core Bootable: %s. %s", "Core Validation 失败。Exit code：%d。Overall Status：%s。Core Bootable：%s。%s") % [
			exit_code,
			overall,
			bootable,
			_shorten(core_validation_output, 220)
		])


func _run_build_preflight_default():
	if is_installing:
		_set_status(_ui_text("Another GameFramework command is already running.", "另一个 GameFramework command 正在运行。"))
		return

	is_installing = true
	_rebuild_tabs()
	_select_tab_by_name(BUILD_EXPORT_TAB_NAME)
	_set_status(_ui_text("Running GF-BUILD preflight for ", "正在运行 GF-BUILD preflight：") + BUILD_EXPORT_DEFAULT_PROFILE + "...")

	var output = []
	var args = PackedStringArray()
	args.append("run")
	args.append("--project")
	args.append(ProjectSettings.globalize_path(CLI_PROJECT_PATH))
	args.append("--")
	args.append(ProjectSettings.globalize_path("res://"))
	args.append("gf-build-preflight")
	args.append("--profile")
	args.append(BUILD_EXPORT_DEFAULT_PROFILE)

	var exit_code = OS.execute("dotnet", args, output, true)
	_read_state()

	build_preflight_has_run = true
	build_preflight_exit_code = exit_code
	build_preflight_output = _join_array(output, "\n").strip_edges()
	if build_preflight_output == "" and exit_code != 0:
		build_preflight_output = "dotnet command failed with exit code " + str(exit_code) + "."
	build_preflight_summary = _parse_build_cli_output(build_preflight_output, exit_code)

	is_installing = false
	_rebuild_tabs()
	_select_tab_by_name(BUILD_EXPORT_TAB_NAME)

	var status = str(build_preflight_summary.get("status", "Unknown"))
	var profile = str(build_preflight_summary.get("profile_id", ""))
	if exit_code == 0:
		_set_status(_ui_text("GF-BUILD preflight complete. Status: %s. Profile: %s.", "GF-BUILD preflight 完成。Status：%s。Profile：%s。") % [status, profile])
	else:
		_set_status(_ui_text("GF-BUILD preflight returned exit code %d. Status: %s. %s", "GF-BUILD preflight 返回 exit code %d。Status：%s。%s") % [
			exit_code,
			status,
			_shorten(build_preflight_output, 220)
		])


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
		_ensure_mcp_runtime_gate_autoload()
		ProjectSettings.save()

	return enabled_count


func _ensure_mcp_runtime_gate_autoload():
	if not FileAccess.file_exists(GODOT_MCP_RUNTIME_GATE_PATH):
		push_warning(DISPLAY_NAME + " cannot register the MCP runtime release gate; missing script: " + GODOT_MCP_RUNTIME_GATE_PATH)
		return false

	if ProjectSettings.has_setting(GODOT_MCP_RUNTIME_AUTOLOAD_SETTING):
		var current = str(ProjectSettings.get_setting(GODOT_MCP_RUNTIME_AUTOLOAD_SETTING, ""))
		var current_path = current.lstrip("*")
		if current_path == GODOT_MCP_RUNTIME_GATE_PATH:
			return false
		if current_path != GODOT_MCP_UNGATED_RUNTIME_PATH:
			push_warning(DISPLAY_NAME + " left the user-owned MCPRuntime Autoload unchanged: " + current_path)
			return false
		remove_autoload_singleton(GODOT_MCP_RUNTIME_AUTOLOAD_NAME)

	add_autoload_singleton(GODOT_MCP_RUNTIME_AUTOLOAD_NAME, GODOT_MCP_RUNTIME_GATE_PATH)
	ProjectSettings.save()
	return true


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


func _locked_target_missing_count():
	var missing = 0
	for key in installed.keys():
		var entry = installed[key]
		if typeof(entry) != TYPE_DICTIONARY:
			continue
		var target_path = str(entry.get("target_path", ""))
		if target_path != "" and not _target_exists(target_path):
			missing += 1
	return missing


func _manual_addon_count():
	var count = 0
	for addon in addons:
		if not _is_zip(addon):
			count += 1
	return count


func _installable_addon_count():
	var count = 0
	for addon in addons:
		if _is_zip(addon):
			count += 1
	return count


func _declared_plugin_count():
	var count = 0
	for addon in addons:
		if bool(addon.get("enable_plugin", false)) and str(addon.get("target_path", "")) != "":
			count += 1
	return count


func _enabled_declared_plugin_count():
	var enabled_paths = _enabled_plugin_path_map()
	var count = 0
	for addon in addons:
		var plugin_path = _plugin_config_path(addon)
		if plugin_path != "" and enabled_paths.has(plugin_path):
			count += 1
	return count


func _enabled_plugin_path_map():
	var result = {}
	var enabled = ProjectSettings.get_setting("editor_plugins/enabled", PackedStringArray())
	for path in enabled:
		result[str(path)] = true
	return result


func _plugin_config_path(addon):
	if not bool(addon.get("enable_plugin", false)):
		return ""
	var target_path = _strip_trailing_slashes(str(addon.get("target_path", "")).replace("\\", "/").strip_edges())
	if target_path == "":
		return ""
	return "res://" + target_path + "/plugin.cfg"


func _target_exists(target_path):
	var normalized = str(target_path).replace("\\", "/").strip_edges()
	if normalized == "":
		return false
	var res_path = normalized if normalized.begins_with("res://") else "res://" + normalized
	var absolute_path = ProjectSettings.globalize_path(res_path)
	return FileAccess.file_exists(res_path) or DirAccess.dir_exists_absolute(absolute_path)


func _strip_trailing_slashes(value):
	var text = str(value)
	while text.ends_with("/") and text.length() > 0:
		text = text.substr(0, text.length() - 1)
	return text


func _project_entry_value():
	if ProjectSettings.has_setting(CORE_AUTOLOAD_SETTING):
		return "Autoload + Scene"
	return "Scene only"


func _project_main_scene_text():
	var scene = str(ProjectSettings.get_setting("application/run/main_scene", ""))
	return scene if scene != "" else "not configured"


func _project_engine_value():
	var features = ProjectSettings.get_setting("application/config/features", PackedStringArray())
	var values = []
	for feature in features:
		values.append(str(feature))
	return _join_array(values, ", ") if values.size() > 0 else "not configured"


func _build_export_dashboard_detail(export_matrix_present, export_presets_present):
	var details = []
	details.append("export_presets.cfg " + _present_text(export_presets_present))
	details.append("export matrix " + _present_text(export_matrix_present))
	if export_matrix_present:
		details.append("targets: linux, windows, macos, android, ios")
	return _join_array(details, " | ")


func _build_export_snapshot():
	var entries = _build_export_matrix_entries()
	var presets = _build_export_preset_map()
	var test_count = _build_export_registered_test_count()
	var service_present = (
		FileAccess.file_exists(BUILD_EXPORT_CLI_SERVICE_PATH)
		and FileAccess.file_exists(BUILD_EXPORT_PREFLIGHT_SERVICE_PATH)
		and FileAccess.file_exists(BUILD_EXPORT_BOUNDARY_SERVICE_PATH)
		and FileAccess.file_exists(BUILD_EXPORT_ARTIFACT_VERIFIER_PATH)
	)
	var matrix_present = FileAccess.file_exists(BUILD_EXPORT_MATRIX_PATH)
	var presets_present = FileAccess.file_exists(BUILD_EXPORT_PRESETS_PATH)
	var build_info_present = FileAccess.file_exists(BUILD_EXPORT_BUILD_INFO_PATH)
	var manifest_present = FileAccess.file_exists(BUILD_EXPORT_RESOURCE_MANIFEST_PATH)
	var hosted_workflow_present = FileAccess.file_exists(BUILD_EXPORT_HOSTED_WORKFLOW_PATH)
	var pass_count = 0
	var blocked_count = 0
	var manual_count = 0
	var not_run_count = 0
	var hosted_required_count = 0
	var default_profile_exists = FileAccess.file_exists(_repo_to_res_path(BUILD_EXPORT_DEFAULT_PROFILE))

	for entry in entries:
		if typeof(entry) != TYPE_DICTIONARY:
			continue
		_build_export_enrich_matrix_entry(entry, presets)
		match str(entry.get("status", "")):
			"PASS":
				pass_count += 1
			"BLOCKED":
				blocked_count += 1
			"MANUAL":
				manual_count += 1
			_:
				not_run_count += 1
		if bool(entry.get("hosted_ci_required", false)):
			hosted_required_count += 1

	var surface_value = "Ready" if service_present and matrix_present and presets_present else "Incomplete"
	var surface_detail = "CLI, preflight, export boundary, artifact verifier, matrix, and presets are present." if surface_value == "Ready" else "One or more GF-BUILD source/config files are missing."
	var surface_kind = "ok" if surface_value == "Ready" else "error"

	var matrix_value = "%d target(s)" % entries.size()
	var matrix_detail = "PASS %d | BLOCKED %d | MANUAL %d | NOT RUN %d" % [
		pass_count,
		blocked_count,
		manual_count,
		not_run_count
	]
	var matrix_kind = "error" if blocked_count > 0 else ("warning" if manual_count > 0 or not_run_count > 0 else "ok")

	var release_value = "Not release-ready"
	var release_detail = "Required Android artifact or hosted release evidence is not clean."
	var release_kind = "error"
	if blocked_count == 0 and manual_count > 0:
		release_value = "With handoff"
		release_detail = "Required artifacts are present, but manual handoff remains."
		release_kind = "warning"
	elif blocked_count == 0 and manual_count == 0 and entries.size() > 0:
		release_value = "Preflight clean"
		release_detail = "Local matrix snapshot has no blocked or manual rows."
		release_kind = "ok"

	var hosted_ci_value = "DEFERRED"
	var hosted_ci_detail = "Matrix marks hostedCiRequired=false for current local-first baseline."
	var hosted_ci_kind = "warning"
	if hosted_required_count > 0 and not hosted_workflow_present:
		hosted_ci_value = "BLOCKED"
		hosted_ci_detail = "Hosted CI is required by matrix but workflow file is missing."
		hosted_ci_kind = "error"
	elif hosted_required_count > 0 and hosted_workflow_present:
		hosted_ci_value = "NOT RUN"
		hosted_ci_detail = "Workflow file exists, but this editor snapshot has no hosted run id or artifact proof."
		hosted_ci_kind = "warning"

	var overall_value = release_value
	var overall_detail = "%s %s | %s | Build-info %s | Resource manifest %s | Hosted CI %s" % [
		matrix_detail,
		"" if entries.size() > 0 else "| matrix empty",
		surface_detail,
		_present_text(build_info_present),
		_present_text(manifest_present),
		hosted_ci_value
	]
	var overall_kind = release_kind
	if not service_present or not matrix_present or not presets_present:
		overall_value = "Incomplete"
		overall_kind = "error"

	return {
		"overall_value": overall_value,
		"overall_detail": overall_detail.strip_edges(),
		"overall_kind": overall_kind,
		"surface_value": surface_value,
		"surface_detail": surface_detail,
		"surface_kind": surface_kind,
		"matrix_value": matrix_value,
		"matrix_detail": matrix_detail,
		"matrix_kind": matrix_kind,
		"release_value": release_value,
		"release_detail": release_detail,
		"release_kind": release_kind,
		"hosted_ci_value": hosted_ci_value,
		"hosted_ci_detail": hosted_ci_detail,
		"hosted_ci_kind": hosted_ci_kind,
		"entries": entries,
		"pass_count": pass_count,
		"blocked_count": blocked_count,
		"manual_count": manual_count,
		"not_run_count": not_run_count,
		"test_count": test_count,
		"default_profile_exists": default_profile_exists
	}


func _build_export_matrix_entries():
	if not FileAccess.file_exists(BUILD_EXPORT_MATRIX_PATH):
		return []

	var parsed = JSON.parse_string(FileAccess.get_file_as_string(BUILD_EXPORT_MATRIX_PATH))
	if typeof(parsed) != TYPE_DICTIONARY:
		return []

	var entries = []
	var raw_entries = parsed.get("entries", [])
	if typeof(raw_entries) != TYPE_ARRAY:
		return entries

	for raw_entry in raw_entries:
		if typeof(raw_entry) != TYPE_DICTIONARY:
			continue
		entries.append({
			"id": str(raw_entry.get("id", "")),
			"profile": str(raw_entry.get("profile", "")),
			"preset": str(raw_entry.get("preset", "")),
			"artifact": str(raw_entry.get("artifact", "")),
			"target_platform": str(raw_entry.get("targetPlatform", "")),
			"runner": str(raw_entry.get("runner", "")),
			"hosted_ci_required": bool(raw_entry.get("hostedCiRequired", false)),
			"artifact_required": bool(raw_entry.get("artifactRequired", false)),
			"allow_manual_handoff": bool(raw_entry.get("allowManualHandoff", false))
		})

	return entries


func _build_export_enrich_matrix_entry(entry, presets):
	var profile_path = str(entry.get("profile", ""))
	var preset_name = str(entry.get("preset", ""))
	var artifact_path = str(entry.get("artifact", ""))
	var profile_exists = FileAccess.file_exists(_repo_to_res_path(profile_path))
	var preset_exists = presets.has(preset_name)
	var artifact_exists = FileAccess.file_exists(_repo_to_res_path(artifact_path))
	var artifact_required = bool(entry.get("artifact_required", false))
	var allow_manual = bool(entry.get("allow_manual_handoff", false))

	var status = "NOT RUN"
	var kind = "warning"
	if not profile_exists or not preset_exists:
		status = "BLOCKED"
		kind = "error"
	elif artifact_exists:
		status = "PASS"
		kind = "ok"
	elif artifact_required:
		status = "BLOCKED"
		kind = "error"
	elif allow_manual:
		status = "MANUAL"
		kind = "warning"

	entry["status"] = status
	entry["status_kind"] = kind
	entry["profile_state"] = "present" if profile_exists else "missing"
	entry["preset_state"] = "present" if preset_exists else "missing"
	entry["artifact_state"] = _build_export_artifact_state_text(artifact_path, artifact_exists, artifact_required, allow_manual)
	entry["hosted_ci_state"] = _build_export_hosted_ci_state_text(bool(entry.get("hosted_ci_required", false)))


func _build_export_preset_map():
	var presets = {}
	if not FileAccess.file_exists(BUILD_EXPORT_PRESETS_PATH):
		return presets

	var config = ConfigFile.new()
	var error = config.load(BUILD_EXPORT_PRESETS_PATH)
	if error != OK:
		return presets

	for section in config.get_sections():
		var name = str(section)
		if not name.begins_with("preset.") or name.ends_with(".options"):
			continue
		var preset_name = str(config.get_value(section, "name", ""))
		if preset_name == "":
			continue
		presets[preset_name] = {
			"platform": str(config.get_value(section, "platform", "")),
			"export_path": str(config.get_value(section, "export_path", ""))
		}

	return presets


func _build_export_artifact_state_text(path, exists, required, allow_manual):
	if exists:
		return "present " + _build_export_file_size_text(path)
	if required:
		return "missing required artifact"
	if allow_manual:
		return "manual handoff allowed"
	return "not run"


func _build_export_hosted_ci_state_text(required):
	if not required:
		return "DEFERRED"
	if FileAccess.file_exists(BUILD_EXPORT_HOSTED_WORKFLOW_PATH):
		return "NOT RUN"
	return "BLOCKED"


func _build_export_file_state_text(path):
	if FileAccess.file_exists(path):
		return "present " + _build_export_file_size_text(path)
	return "missing at " + path


func _build_export_file_size_text(path):
	var res_path = _repo_to_res_path(path)
	if not FileAccess.file_exists(res_path):
		return ""
	var file = FileAccess.open(res_path, FileAccess.READ)
	if file == null:
		return ""
	var bytes = file.get_length()
	if bytes >= 1024 * 1024:
		return "(%.1f MB)" % (float(bytes) / float(1024 * 1024))
	if bytes >= 1024:
		return "(%.1f KB)" % (float(bytes) / 1024.0)
	return "(%d B)" % bytes


func _build_export_registered_test_count():
	if not FileAccess.file_exists(BUILD_EXPORT_TEST_REGISTRY_PATH):
		return 0

	var text = FileAccess.get_file_as_string(BUILD_EXPORT_TEST_REGISTRY_PATH)
	var count = 0
	for raw_line in text.split("\n"):
		var line = str(raw_line)
		if line.find("\"Build ") >= 0 or line.find("\"S4-FIX-02 build preflight") >= 0:
			count += 1
	return count


func _build_preflight_status_value():
	if not build_preflight_has_run:
		return "NOT RUN"
	return str(build_preflight_summary.get("status", "Unknown"))


func _build_preflight_status_detail():
	if not build_preflight_has_run:
		return "No gf-build-preflight command has run in this editor session."
	return "Exit %s | %s | %s" % [
		str(build_preflight_summary.get("exit_code", build_preflight_exit_code)),
		str(build_preflight_summary.get("profile_id", "")),
		str(build_preflight_summary.get("summary", ""))
	]


func _build_preflight_status_kind():
	if not build_preflight_has_run:
		return "warning"
	var status = str(build_preflight_summary.get("status", "")).to_lower()
	if status == "success":
		return "ok"
	if status == "warning" or status == "manualrequired":
		return "warning"
	return "error"


func _repo_to_res_path(path):
	var value = str(path)
	if value.begins_with("res://"):
		return value
	return "res://" + value


func _parse_build_cli_output(text, exit_code):
	var summary = {
		"command": "unknown",
		"stage": "unknown",
		"status": "Unknown",
		"exit_code": exit_code,
		"summary": "",
		"profile_id": "",
		"target_platform": "",
		"issues": []
	}
	var in_issues = false
	var issues = []
	for raw_line in text.split("\n"):
		var line = str(raw_line).strip_edges()
		if line == "":
			continue
		if line == "Issues:":
			in_issues = true
			continue
		if in_issues and line.begins_with("- "):
			issues.append(line.substr(2).strip_edges())
			continue
		if line.find(":") < 0:
			continue
		var separator = line.find(":")
		var key = line.substr(0, separator).strip_edges().to_lower().replace(" ", "_")
		var value = line.substr(separator + 1).strip_edges()
		match key:
			"command":
				summary["command"] = value
			"stage":
				summary["stage"] = value
			"status":
				summary["status"] = value
			"exit_code":
				summary["exit_code"] = value
			"summary":
				summary["summary"] = value
			"profile_id":
				summary["profile_id"] = value
			"target_platform":
				summary["target_platform"] = value
	summary["issues"] = issues
	return summary


func _runtime_debug_snapshot():
	var section_ids = _runtime_debug_source_section_ids()
	var expected_sections = _runtime_debug_expected_section_ids()
	var missing_expected = []
	for expected in expected_sections:
		if not section_ids.has(expected):
			missing_expected.append(expected)

	var model_present = (
		FileAccess.file_exists(RUNTIME_DEBUG_REPORT_PATH)
		and FileAccess.file_exists(RUNTIME_DEBUG_SECTION_IDS_PATH)
		and FileAccess.file_exists(RUNTIME_DEBUG_DIAGNOSTICS_BUILDER_PATH)
		and FileAccess.file_exists(RUNTIME_DEBUG_SERVICE_BUILDER_PATH)
	)
	var project_default_present = (
		FileAccess.file_exists(RUNTIME_DEBUG_PROJECT_DEFAULT_SOURCE_PATH)
		and FileAccess.file_exists(RUNTIME_DEBUG_PROJECT_DEFAULT_ADAPTER_PATH)
		and FileAccess.file_exists(RUNTIME_DEBUG_PROJECT_DEFAULT_HOST_PATH)
	)
	var release_gate_present = FileAccess.file_exists(RUNTIME_DEBUG_RELEASE_GATE_PATH)
	var evidence_present = FileAccess.file_exists(RUNTIME_DEBUG_EVIDENCE_PATH)
	var test_count = _runtime_debug_registered_test_count()
	var core_ready = _core_autoload_status_text().begins_with("Ready:")
	var coverage_count = section_ids.size()
	var expected_count = expected_sections.size()

	var model_value = "Present" if model_present else "Missing"
	var model_detail = "Report, section id, diagnostics, and service builders are present." if model_present else "One or more GF-DEBUG model/builder files are missing."
	var runtime_value = "Runtime-ready" if core_ready and project_default_present else ("Waiting for Core" if project_default_present else "Adapter missing")
	var runtime_detail = "Project Default report source and Godot Control host are present." if project_default_present else "Project Default runtime debug adapter files are incomplete."
	var policy_value = "Read-only gated" if release_gate_present and evidence_present else "Needs evidence"
	var policy_detail = "Release gate and evidence are present." if release_gate_present and evidence_present else "Release gate or GF-DEBUG evidence is missing."
	var coverage_value = "%d/%d sections" % [coverage_count, expected_count]
	var coverage_detail = "Every expected section id is present." if missing_expected.size() == 0 else "Missing: " + _join_array(missing_expected, ", ")

	var overall_detail = "GF-DEBUG source surface is ready for local development inspection."
	if not model_present:
		overall_detail = "GF-DEBUG read model source is incomplete."
	elif not project_default_present:
		overall_detail = "GF-DEBUG runtime display adapter source is incomplete."
	elif not core_ready:
		overall_detail = "GF-DEBUG source is present, but Core Autoload is not ready."
	elif missing_expected.size() > 0:
		overall_detail = "GF-DEBUG source is present, but expected section id coverage is partial."

	return {
		"overall_detail": overall_detail,
		"live_capture_detail": "Live runtime capture status: not attached from this editor control panel.",
		"model_value": model_value,
		"model_detail": model_detail,
		"model_kind": "ok" if model_present else "error",
		"runtime_value": runtime_value,
		"runtime_detail": runtime_detail,
		"runtime_kind": "ok" if core_ready and project_default_present else ("warning" if project_default_present else "error"),
		"policy_value": policy_value,
		"policy_detail": policy_detail,
		"policy_kind": "ok" if release_gate_present and evidence_present else "warning",
		"coverage_value": coverage_value,
		"coverage_detail": coverage_detail,
		"coverage_kind": "ok" if missing_expected.size() == 0 and coverage_count >= expected_count else "warning",
		"section_ids": section_ids,
		"expected_sections": expected_sections,
		"missing_expected_sections": missing_expected,
		"test_count": test_count
	}


func _runtime_debug_source_section_ids():
	if not FileAccess.file_exists(RUNTIME_DEBUG_SECTION_IDS_PATH):
		return []

	var text = FileAccess.get_file_as_string(RUNTIME_DEBUG_SECTION_IDS_PATH)
	var ids = []
	for raw_line in text.split("\n"):
		var line = str(raw_line).strip_edges()
		if not line.begins_with("public const string "):
			continue
		var equals_index = line.find("=")
		if equals_index < 0:
			continue
		var first_quote = line.find("\"", equals_index)
		var second_quote = line.find("\"", first_quote + 1)
		if first_quote >= 0 and second_quote > first_quote:
			ids.append(line.substr(first_quote + 1, second_quote - first_quote - 1))

	return ids


func _runtime_debug_expected_section_ids():
	return [
		"boot",
		"health",
		"diagnostics",
		"console",
		"services",
		"procedure",
		"scene",
		"resource",
		"config",
		"settings",
		"save",
		"entity",
		"ui",
		"localization",
		"audio",
		"input",
		"camera",
		"timer",
		"profiler",
		"pool",
		"version",
		"build",
		"network"
	]


func _runtime_debug_section_lines(section_ids, snapshot):
	var available = {}
	var parsed_sections = snapshot.get("section_ids", [])
	if typeof(parsed_sections) == TYPE_ARRAY:
		for section_id in parsed_sections:
			available[str(section_id)] = true

	var lines = []
	if typeof(section_ids) == TYPE_ARRAY:
		for section_id in section_ids:
			var id = str(section_id)
			var state = "present" if available.has(id) else "missing"
			lines.append("- %s: %s | %s" % [id, state, _runtime_debug_section_role(id)])

	if lines.size() == 0:
		lines.append("- none")

	return _join_array(lines, "\n")


func _runtime_debug_section_role(section_id):
	match str(section_id):
		"boot":
			return "root lifecycle and runtime probe state"
		"health":
			return "FrameworkHealthReport aggregate"
		"diagnostics":
			return "recent and blocking diagnostic records"
		"console":
			return "console-style recent diagnostics mirror"
		"services":
			return "service registry descriptors and lifecycle"
		"procedure":
			return "ProcedureService state"
		"scene":
			return "SceneService state"
		"resource":
			return "ResourceService boundary state"
		"config":
			return "ConfigService load state"
		"settings":
			return "SettingsService state"
		"save":
			return "SaveService slot/provider state"
		"entity":
			return "EntityService and ActorService lifecycle"
		"ui":
			return "UI/UIForm adapter state"
		"localization":
			return "LocalizationService state"
		"audio":
			return "Audio adapter state"
		"input":
			return "Input adapter state"
		"camera":
			return "Camera adapter state"
		"timer":
			return "TimerService clock state"
		"profiler":
			return "FPS, memory, GC, and thread counters"
		"pool":
			return "ObjectPool state"
		"version":
			return "Version and build info state"
		"build":
			return "build/release policy boundary"
		"network":
			return "network/download/realtime fallback boundary"
		_:
			return "runtime debug section"


func _runtime_debug_file_state_text(path):
	return "present" if FileAccess.file_exists(path) else "missing"


func _runtime_debug_registered_test_count():
	if not FileAccess.file_exists(RUNTIME_DEBUG_TEST_REGISTRY_PATH):
		return 0

	var count = 0
	var text = FileAccess.get_file_as_string(RUNTIME_DEBUG_TEST_REGISTRY_PATH)
	for raw_line in text.split("\n"):
		var line = str(raw_line)
		if line.find("Runtime debug") >= 0:
			count += 1
	return count


func _core_validation_active_summary():
	if core_validation_has_run:
		if core_validation_summary.size() == 0:
			core_validation_summary = _parse_core_validation_output(core_validation_output, core_validation_exit_code)
		return core_validation_summary

	var snapshot = _dashboard_snapshot()
	var core_ready = str(snapshot.get("core_kind", "")) == "ok"
	return {
		"overall_status": "Not run",
		"core_bootable": "local yes" if core_ready else "local no",
		"exit_code": "not run",
		"exit_code_value": core_validation_exit_code,
		"findings": "not run",
		"sections": [],
		"next_actions": _dashboard_next_actions(snapshot),
		"limits": [
			"Local snapshot only; command-line CoreValidationService proof has not run in this editor session.",
			"Snapshot refresh does not launch Godot, run GdUnit, install packages, enable plugins, mutate ProjectSettings, or write local AI state."
		]
	}


func _core_validation_overall_kind(summary):
	if not core_validation_has_run:
		return "info"
	return _core_validation_status_text_kind(str(summary.get("overall_status", "Unknown")))


func _core_validation_bootable_kind(summary):
	var bootable = str(summary.get("core_bootable", "unknown")).to_lower()
	if bootable.find("yes") >= 0:
		return "ok"
	if bootable.find("no") >= 0:
		return "error"
	return "info"


func _core_validation_exit_kind(_summary):
	if not core_validation_has_run:
		return "info"
	return "ok" if core_validation_exit_code == 0 else "error"


func _core_validation_findings_kind(summary):
	if not core_validation_has_run:
		return "info"
	if core_validation_exit_code != 0:
		return "error"
	return _core_validation_status_text_kind(str(summary.get("overall_status", "Unknown")))


func _core_validation_status_text_kind(status):
	var text = str(status).to_lower()
	if text.find("failed") >= 0 or text.find("blocked") >= 0:
		return "error"
	if text.find("degraded") >= 0 or text.find("warning") >= 0 or text.find("attention") >= 0:
		return "warning"
	if text.find("healthy") >= 0 or text.find("ready") >= 0 or text.find("passed") >= 0:
		return "ok"
	return "info"


func _core_validation_raw_output_text():
	if core_validation_output.strip_edges() == "":
		return "No CLI output was captured."
	return _shorten_multiline(core_validation_output, 3600)


func _parse_core_validation_output(text, exit_code):
	var result = {
		"overall_status": "Unknown",
		"core_bootable": "unknown",
		"exit_code": str(exit_code),
		"exit_code_value": exit_code,
		"findings": "unknown",
		"sections": [],
		"next_actions": [],
		"limits": []
	}

	var current_section = null
	var current_finding = null
	var collect_mode = ""

	for raw_line in str(text).split("\n"):
		var line = str(raw_line).strip_edges()
		if line == "":
			continue
		if line == "Core Validation Report":
			continue
		if line.begins_with("Overall Status:"):
			result["overall_status"] = _line_after_colon(line)
			continue
		if line.begins_with("Core Bootable:"):
			result["core_bootable"] = _line_after_colon(line)
			continue
		if line.begins_with("Exit Code:"):
			result["exit_code"] = _line_after_colon(line)
			continue
		if line.begins_with("Findings:"):
			result["findings"] = _line_after_colon(line)
			continue

		if line.begins_with("["):
			var section = _parse_core_validation_section_line(line)
			if section.size() > 0:
				result["sections"].append(section)
				current_section = section
				current_finding = null
				collect_mode = ""
			continue

		if line == "Next Actions:":
			current_section = null
			current_finding = null
			collect_mode = "next_actions"
			continue

		if line.begins_with("Limits:"):
			current_section = null
			current_finding = null
			collect_mode = "limits"
			var limit = _line_after_prefix(line, "Limits:")
			if limit != "":
				result["limits"].append(limit)
			continue

		if collect_mode != "":
			var collected = line.substr(2).strip_edges() if line.begins_with("- ") else line
			if collected != "":
				result[collect_mode].append(collected)
			continue

		if current_section != null:
			if line.begins_with("Summary:"):
				current_section["summary"] = _line_after_colon(line)
				continue

			var finding = _parse_core_validation_finding_line(line)
			if finding.size() > 0:
				current_section["findings"].append(finding)
				current_finding = finding
				continue

			if current_finding != null:
				if line.begins_with("Message:"):
					current_finding["message"] = _line_after_prefix(line, "Message:")
				elif line.begins_with("Action:"):
					current_finding["action"] = _line_after_prefix(line, "Action:")
				elif line.begins_with("Context:"):
					current_finding["context"] = _line_after_prefix(line, "Context:")

	if result["limits"].size() == 0:
		result["limits"].append("CLI validation does not launch the Godot editor, enable plugins, run GdUnit, or prove editor panel visual state.")

	return result


func _parse_core_validation_section_line(line):
	var close_index = line.find("]")
	if not line.begins_with("[") or close_index <= 1:
		return {}

	var name = line.substr(1, close_index - 1).strip_edges()
	var meta = line.substr(close_index + 1).strip_edges()
	return {
		"name": name,
		"meta": meta,
		"status": _core_validation_meta_value(meta, "Status"),
		"summary": "",
		"findings": []
	}


func _parse_core_validation_finding_line(line):
	var colon_index = line.find(":")
	if colon_index <= 0:
		return {}

	var severity = line.substr(0, colon_index).strip_edges()
	if severity != "Error" and severity != "Warning" and severity != "Info":
		return {}

	var rest = line.substr(colon_index + 1).strip_edges()
	var marker = "BlocksCoreBoot="
	var marker_index = rest.find(marker)
	var id_part = rest
	var blocks_core_boot = "unknown"
	if marker_index >= 0:
		id_part = rest.substr(0, marker_index).strip_edges()
		blocks_core_boot = rest.substr(marker_index + marker.length()).strip_edges()
		var space_index = blocks_core_boot.find(" ")
		if space_index >= 0:
			blocks_core_boot = blocks_core_boot.substr(0, space_index).strip_edges()

	var finding_id = id_part
	var system_id = ""
	var open_index = id_part.find("(")
	var close_index = id_part.find(")")
	if open_index >= 0 and close_index > open_index:
		finding_id = id_part.substr(0, open_index).strip_edges()
		system_id = id_part.substr(open_index + 1, close_index - open_index - 1).strip_edges()

	return {
		"severity": severity,
		"id": finding_id,
		"system_id": system_id,
		"blocks_core_boot": blocks_core_boot,
		"message": "",
		"action": "",
		"context": ""
	}


func _core_validation_meta_value(meta, key):
	for raw_part in str(meta).split(";"):
		var part = str(raw_part).strip_edges()
		var equals_index = part.find("=")
		if equals_index <= 0:
			continue
		var meta_key = part.substr(0, equals_index).strip_edges()
		if meta_key == key:
			return part.substr(equals_index + 1).strip_edges()
	return "Unknown"


func _line_after_colon(line):
	var colon_index = str(line).find(":")
	if colon_index < 0:
		return str(line).strip_edges()
	return str(line).substr(colon_index + 1).strip_edges()


func _line_after_prefix(line, prefix):
	var text = str(line)
	if not text.begins_with(prefix):
		return text.strip_edges()
	return text.substr(str(prefix).length()).strip_edges()


func _format_core_validation_finding(finding):
	var severity = str(finding.get("severity", "Info"))
	var blocks = str(finding.get("blocks_core_boot", "unknown")).to_lower()
	var blocking = "BLOCKING" if blocks == "yes" or blocks == "true" else "NON-BLOCKING"
	var id = str(finding.get("id", "unknown"))
	var system_id = str(finding.get("system_id", ""))

	var lines = []
	var first_line = "%s %s: %s" % [blocking, severity, id]
	if system_id != "":
		first_line += " (" + system_id + ")"
	lines.append(first_line)

	var message = str(finding.get("message", "")).strip_edges()
	if message != "":
		lines.append("Message: " + message)

	var action = str(finding.get("action", "")).strip_edges()
	if action != "":
		lines.append("Action: " + action)

	var context = str(finding.get("context", "")).strip_edges()
	if context != "":
		lines.append("Context: " + _shorten(context, 220))

	return _join_array(lines, "\n")


func _core_validation_finding_kind(finding):
	var severity = str(finding.get("severity", "Info"))
	var blocks = str(finding.get("blocks_core_boot", "unknown")).to_lower()
	if blocks == "yes" or blocks == "true":
		return "error" if severity == "Error" else "warning"
	if severity == "Error" or severity == "Warning":
		return "warning"
	return "info"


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


func _ui_text(english_text, chinese_text):
	return str(chinese_text) if panel_language == PANEL_LANGUAGE_ZH else str(english_text)


func _ui_lines(pairs):
	var lines = []
	for pair in pairs:
		if typeof(pair) == TYPE_ARRAY and pair.size() >= 2:
			lines.append(_ui_text(str(pair[0]), str(pair[1])))
	return lines


func _globalize_project_path(path):
	var normalized = str(path).replace("\\", "/")
	if normalized.begins_with("res://"):
		return ProjectSettings.globalize_path(normalized)
	return ProjectSettings.globalize_path("res://" + normalized)


func _state_summary_text():
	if not ClassDB.class_exists("CSharpScript"):
		return _ui_text(
			"Blocked: this project requires Godot 4.7 .NET. The current Standard editor cannot load C# scripts.",
			"已阻断：本项目需要 Godot 4.7 .NET，当前 Standard 编辑器无法加载 C# 脚本。"
		)
	return _ui_text(
		"%d manifest entries loaded, %d installed in lock file.",
		"已加载 %d 个 manifest entry，lock file 中有 %d 个 installed entry。"
	) % [addons.size(), installed.size()]


func _status_badge(addon):
	if installed.has(str(addon.get("id", ""))):
		return "[Installed]"
	if _is_zip(addon):
		return "[Ready]"
	return "[Manual]"


func _is_zip(addon):
	var source_kind = str(addon.get("source_kind", ""))
	return source_kind == "zip" or source_kind == "archive"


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


func _shorten_tail(value, max_chars):
	var text = str(value).replace("\n", " ").strip_edges()
	if text.length() <= max_chars:
		return text
	if max_chars <= 3:
		return text.substr(text.length() - max_chars, max_chars)
	return "..." + text.substr(text.length() - max_chars + 3, max_chars - 3)


func _shorten_multiline(value, max_chars):
	var text = str(value).strip_edges()
	if text.length() <= max_chars:
		return text
	if max_chars <= 24:
		return text.substr(0, max_chars)
	return text.substr(0, max_chars - 24) + "\n... output truncated ..."


func _shorten_multiline_with_tail(value, max_chars):
	var text = str(value).strip_edges()
	if text.length() <= max_chars:
		return text
	if max_chars <= 64:
		return text.substr(text.length() - max_chars, max_chars)
	var marker = "\n... output truncated; showing tail ...\n"
	var available = max_chars - marker.length()
	var head_chars = int(available * 0.45)
	var tail_chars = available - head_chars
	return text.substr(0, head_chars) + marker + text.substr(text.length() - tail_chars, tail_chars)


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
