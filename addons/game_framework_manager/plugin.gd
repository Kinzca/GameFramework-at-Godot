@tool
extends EditorPlugin

const ADDON_MANIFEST_PATH = "res://framework.addons.json"
const SDK_MANIFEST_PATH = "res://platform_sdks.json"
const LOCK_PATH = "res://framework.addons.lock.json"
const CLI_PROJECT_PATH = "res://src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj"

const CATEGORY_DEFS = [
	["Core", "core"],
	["Project Default", "project_default"],
	["Optional", "optional"],
	["Platform SDK", "platform_optional"]
]

var dock = null
var status_label = null
var tabs = null
var preview_dialog = null
var confirm_dialog = null
var pending_install_id = ""
var pending_install_category = ""
var is_installing = false
var addons = []
var installed = {}


func _enter_tree():
	dock = _create_entry_dock()
	add_control_to_dock(EditorPlugin.DOCK_SLOT_RIGHT_UL, dock)


func _exit_tree():
	if dock != null:
		remove_control_from_docks(dock)
		dock.queue_free()
		dock = null


func _create_entry_dock():
	var root = MarginContainer.new()
	root.name = "GameFramework Manager"
	_apply_outer_margin(root)

	var box = VBoxContainer.new()
	box.add_theme_constant_override("separation", 8)
	root.add_child(box)

	var title = Label.new()
	title.text = "GameFramework Manager"
	box.add_child(title)

	var message = Label.new()
	message.text = "Plugin entry loaded. Open the manager panel when you are ready."
	message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	box.add_child(message)

	var load_button = Button.new()
	load_button.text = "Load Full Manager"
	load_button.pressed.connect(_load_full_manager)
	box.add_child(load_button)

	status_label = Label.new()
	status_label.text = "Waiting for full manager load."
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(status_label)
	box.add_child(status_label)

	return root


func _load_full_manager():
	_read_state()

	var next_dock = MarginContainer.new()
	next_dock.name = "GameFramework Manager"
	_apply_outer_margin(next_dock)

	var root = VBoxContainer.new()
	root.add_theme_constant_override("separation", 8)
	next_dock.add_child(root)

	root.add_child(_create_header())

	status_label = Label.new()
	status_label.text = _state_summary_text()
	status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_make_muted(status_label)
	root.add_child(status_label)

	preview_dialog = AcceptDialog.new()
	preview_dialog.title = "Install Preview"
	next_dock.add_child(preview_dialog)

	confirm_dialog = ConfirmationDialog.new()
	confirm_dialog.title = "Install"
	confirm_dialog.dialog_text = "No install selected."
	confirm_dialog.confirmed.connect(_on_install_confirmed)
	next_dock.add_child(confirm_dialog)

	root.add_child(_create_category_actions())

	tabs = TabContainer.new()
	tabs.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	root.add_child(tabs)

	if dock != null:
		remove_control_from_docks(dock)
		dock.queue_free()

	dock = next_dock
	add_control_to_dock(EditorPlugin.DOCK_SLOT_RIGHT_UL, dock)
	_rebuild_tabs()


func _create_header():
	var header = HBoxContainer.new()
	header.add_theme_constant_override("separation", 8)

	var title = Label.new()
	title.text = "GameFramework Manager"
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


func _read_manifest(path):
	if not FileAccess.file_exists(path):
		return

	var text = FileAccess.get_file_as_string(path)
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		push_warning("GameFramework Manager could not parse manifest: " + path)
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


func _rebuild_tabs():
	if tabs == null:
		return

	for child in tabs.get_children():
		child.queue_free()

	for category_def in CATEGORY_DEFS:
		_add_category_tab(str(category_def[0]), str(category_def[1]))
	_add_installed_tab()
	_add_validation_tab()


func _add_category_tab(title, category):
	var scroll = ScrollContainer.new()
	scroll.name = title
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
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


func _add_installed_tab():
	var scroll = ScrollContainer.new()
	scroll.name = "Installed"
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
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
	var scroll = ScrollContainer.new()
	scroll.name = "Validation"
	scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL

	var list = VBoxContainer.new()
	list.size_flags_horizontal = Control.SIZE_EXPAND_FILL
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

	if manual_count > 0:
		list.add_child(_create_info_panel(
			"Manual setup required",
			"Manual entries are shown as configuration previews until an exact source URL or SDK adapter is added."
		))
	else:
		list.add_child(_create_info_panel("Ready", "No manifest validation notices were found."))

	tabs.add_child(scroll)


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
		_run_cli_install_addon(addon_id)
		return

	if pending_install_category != "":
		var category = pending_install_category
		pending_install_id = ""
		pending_install_category = ""
		_run_cli_install_category(category)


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
	if exit_code == 0:
		enabled_count = _enable_installed_plugins(installable_entries)
		_refresh_editor_filesystem()

	is_installing = false
	_rebuild_tabs()

	var output_text = _shorten(_join_array(output, "\n").strip_edges(), 260)
	if exit_code == 0:
		var enabled_text = ""
		if enabled_count > 0:
			enabled_text = " Enabled %d plugin(s)." % enabled_count
		_set_status(label + " complete." + enabled_text + " " + _state_summary_text())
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
