using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;
using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GameFrameworkAtGodot.Addons.GameFrameworkManager;

[Tool]
public partial class GameFrameworkManagerDock : Control
{
    private readonly ManifestService _manifestService = new();
    private readonly LockFileService _lockFileService = new();
    private readonly AddonInstaller _installer = new(new DownloadService(), new ArchiveService(), new LockFileService());
    private readonly CoreValidationService _coreValidationService = new();

    private TabContainer _tabs = default!;
    private Label _statusLabel = default!;
    private ConfirmationDialog _installPreviewDialog = default!;
    private AddonManifest _manifest = new();
    private LockFile _lockFile = new();
    private string _projectRoot = "";
    private string _lockPath = "";
    private AddonEntry? _pendingAddon;
    private string _pendingCategory = "";
    private bool _isInstalling;

    public override void _Ready()
    {
        Name = "GameFramework";
        _projectRoot = ProjectSettings.GlobalizePath("res://");
        _lockPath = Path.Combine(_projectRoot, "framework.addons.lock.json");
        BuildUi();
        RefreshFromPlugin();
    }

    public void RefreshFromPlugin()
    {
        try
        {
            LoadState();
            RebuildTabs();
            SetStatus("Manifests loaded.");
        }
        catch (Exception ex)
        {
            SetStatus($"Refresh failed: {ex.Message}");
        }
    }

    public void InstallCoreFromPlugin()
    {
        RequestInstallCategory("core");
    }

    public void ValidateFromPlugin()
    {
        RefreshFromPlugin();
        _tabs.CurrentTab = Math.Max(0, _tabs.GetTabCount() - 1);
    }

    private void BuildUi()
    {
        var root = new VBoxContainer
        {
            AnchorsPreset = (int)LayoutPreset.FullRect
        };
        AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);

        var title = new Label
        {
            Text = "GameFramework",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        header.AddChild(title);

        header.AddChild(MakeButton("Refresh", RefreshFromPlugin));
        header.AddChild(MakeButton("Install Core", InstallCoreFromPlugin));
        header.AddChild(MakeButton("Validate", ValidateFromPlugin));

        _statusLabel = new Label
        {
            Text = "Ready",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        root.AddChild(_statusLabel);

        _tabs = new TabContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        root.AddChild(_tabs);

        _installPreviewDialog = new ConfirmationDialog
        {
            Title = "Install Preview",
            DialogText = "No install selected."
        };
        _installPreviewDialog.Confirmed += OnInstallPreviewConfirmed;
        AddChild(_installPreviewDialog);
    }

    private Button MakeButton(string text, Action action)
    {
        var button = new Button { Text = text };
        button.Pressed += action;
        return button;
    }

    private void LoadState()
    {
        _manifest = _manifestService.LoadCombined(
            Path.Combine(_projectRoot, "framework.addons.json"),
            Path.Combine(_projectRoot, "platform_sdks.json"));
        _lockFile = _lockFileService.Load(_lockPath);
    }

    private void RebuildTabs()
    {
        foreach (var child in _tabs.GetChildren())
        {
            child.QueueFree();
        }

        AddCategoryTab("Core", "core");
        AddCategoryTab("Project Default", "project_default");
        AddCategoryTab("Optional", "optional");
        AddCategoryTab("Platform SDK", "platform_optional");
        AddInstalledTab();
        AddValidationTab();
    }

    private void AddCategoryTab(string title, string category)
    {
        var container = MakeScrollList(title);
        var list = (VBoxContainer)((ScrollContainer)container).GetChild(0);
        var entries = _manifest.Addons
            .Where(addon => addon.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
            .OrderBy(addon => addon.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (entries.Count == 0)
        {
            list.AddChild(new Label { Text = "No entries." });
        }

        foreach (var addon in entries)
        {
            list.AddChild(MakeAddonRow(addon));
        }

        _tabs.AddChild(container);
    }

    private ScrollContainer MakeScrollList(string name)
    {
        var scroll = new ScrollContainer
        {
            Name = name,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        var list = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        scroll.AddChild(list);
        return scroll;
    }

    private Control MakeAddonRow(AddonEntry addon)
    {
        var panel = new PanelContainer();
        var box = new VBoxContainer();
        panel.AddChild(box);

        var title = new HBoxContainer();
        box.AddChild(title);

        var installed = _lockFileService.IsInstalled(_lockFile, addon.Id);
        var name = new Label
        {
            Text = $"{addon.Name}  [{addon.Version}]  {(installed ? "Installed" : "Not installed")}",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        title.AddChild(name);

        var install = new Button { Text = installed ? "Update" : "Install", Disabled = !addon.IsInstallable || _isInstalling };
        install.Pressed += () => RequestInstallEntry(addon);
        title.AddChild(install);

        if (installed)
        {
            var uninstall = new Button { Text = "Uninstall", Disabled = _isInstalling };
            uninstall.Pressed += () => UninstallEntry(addon);
            title.AddChild(uninstall);
        }

        var docs = new Button { Text = "Open Docs", Disabled = string.IsNullOrWhiteSpace(addon.DocumentationUrl) };
        docs.Pressed += () => OS.ShellOpen(addon.DocumentationUrl);
        title.AddChild(docs);

        box.AddChild(new Label
        {
            Text = $"{addon.Kind} | {addon.SourceKind} | {addon.TargetPath}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        if (!string.IsNullOrWhiteSpace(addon.Description))
        {
            box.AddChild(new Label { Text = addon.Description, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        if (addon.ManualRequirements.Count > 0)
        {
            box.AddChild(new Label
            {
                Text = "Manual: " + string.Join(", ", addon.ManualRequirements),
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }

        return panel;
    }

    private void AddInstalledTab()
    {
        var container = MakeScrollList("Installed");
        var list = (VBoxContainer)((ScrollContainer)container).GetChild(0);

        foreach (var entry in _lockFile.Installed.OrderBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase))
        {
            list.AddChild(new Label
            {
                Text = $"{entry.Id} [{entry.Version}] -> {entry.TargetPath}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }

        if (_lockFile.Installed.Count == 0)
        {
            list.AddChild(new Label { Text = "No installed entries recorded." });
        }

        _tabs.AddChild(container);
    }

    private void AddValidationTab()
    {
        var container = MakeScrollList("Validation");
        var list = (VBoxContainer)((ScrollContainer)container).GetChild(0);
        var report = _coreValidationService.ValidateProject(_projectRoot, _manifest, _lockFile);
        var panelReport = CoreValidationPanelPresenter.Present(report);

        list.AddChild(new Label
        {
            Text = "Core Validation Report",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });

        foreach (var row in panelReport.SummaryRows)
        {
            list.AddChild(new Label
            {
                Text = $"{row.Label}: {row.Value}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
        }

        foreach (var section in panelReport.Sections)
        {
            var panel = new PanelContainer();
            var box = new VBoxContainer();
            panel.AddChild(box);

            box.AddChild(new Label
            {
                Text = $"[{section.Name}] Status={section.Status}; Findings={section.FindingCount}; Errors={section.ErrorCount}; Warnings={section.WarningCount}; Info={section.InfoCount}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            box.AddChild(new Label
            {
                Text = "Summary: " + section.Summary,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });

            foreach (var finding in section.Findings)
            {
                box.AddChild(new Label
                {
                    Text = $"{finding.BlockingLabel} {finding.Severity}: {finding.Id} ({finding.SystemId}) - {finding.Message} Action: {finding.Action}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                });
            }

            list.AddChild(panel);
        }

        list.AddChild(new Label { Text = "Next Actions:", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        foreach (var action in panelReport.NextActions)
        {
            list.AddChild(new Label { Text = "- " + action, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        list.AddChild(new Label { Text = "Limits:", AutowrapMode = TextServer.AutowrapMode.WordSmart });
        foreach (var limit in panelReport.Limits)
        {
            list.AddChild(new Label { Text = "- " + limit, AutowrapMode = TextServer.AutowrapMode.WordSmart });
        }

        _tabs.AddChild(container);
    }

    private async Task InstallCategoryAsync(string category)
    {
        if (_isInstalling)
        {
            SetStatus("Install is already running.");
            return;
        }

        _isInstalling = true;
        var entries = _manifest.Addons
            .Where(addon => addon.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
            .ToList();

        try
        {
            foreach (var addon in entries)
            {
                await RunInstallEntryAsync(addon);
            }
        }
        finally
        {
            _isInstalling = false;
            RefreshFromPlugin();
        }
    }

    private async Task InstallEntryAsync(AddonEntry addon)
    {
        if (_isInstalling)
        {
            SetStatus("Install is already running.");
            return;
        }

        _isInstalling = true;
        try
        {
            await RunInstallEntryAsync(addon);
        }
        finally
        {
            _isInstalling = false;
            RefreshFromPlugin();
        }
    }

    private async Task RunInstallEntryAsync(AddonEntry addon)
    {
        try
        {
            foreach (var dependency in AddonDependencyResolver.ResolveInstallOrder(_manifest, [addon]))
            {
                SetStatus($"Installing {dependency.Name}...");
                var result = await _installer.InstallAsync(_projectRoot, dependency, _lockFile, _lockPath);
                if (dependency.EnablePlugin)
                {
                    EnablePlugin(dependency);
                }
                ApplyProjectSettings(dependency.ProjectSettings);
                SetStatus(result.Message);
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Install failed for {addon.Name}: {ex.Message}");
        }
    }

    private void UninstallEntry(AddonEntry addon)
    {
        if (_isInstalling)
        {
            return;
        }

        try
        {
            var result = _installer.Uninstall(_projectRoot, addon, _lockFile, _lockPath);
            ApplyProjectSettings(addon.UninstallProjectSettings);
            SetStatus(result.Message);
        }
        catch (Exception ex)
        {
            SetStatus($"Uninstall failed for {addon.Name}: {ex.Message}");
        }
        finally
        {
            RefreshFromPlugin();
        }
    }

    private static void ApplyProjectSettings(IReadOnlyDictionary<string, bool> settings)
    {
        foreach (var (key, value) in settings)
        {
            ProjectSettings.SetSetting(key, value);
        }
        if (settings.Count > 0)
        {
            ProjectSettings.Save();
        }
    }

    private void RequestInstallEntry(AddonEntry addon)
    {
        if (_isInstalling)
        {
            SetStatus("Install is already running.");
            return;
        }

        _pendingAddon = addon;
        _pendingCategory = "";
        var mode = _lockFileService.IsInstalled(_lockFile, addon.Id) ? "Update" : "Install";
        _installPreviewDialog.Title = $"{mode} {addon.Name}";
        _installPreviewDialog.DialogText =
            $"{mode}: {addon.Name}\n" +
            $"Version: {addon.Version}\n" +
            $"Source: {addon.SourceUrl}\n" +
            $"Target: {addon.TargetPath}\n" +
            $"Enable plugin: {addon.EnablePlugin}\n\n" +
            "This operation may overwrite the existing target directory.";
        _installPreviewDialog.PopupCentered();
    }

    private void RequestInstallCategory(string category)
    {
        if (_isInstalling)
        {
            SetStatus("Install is already running.");
            return;
        }

        var entries = _manifest.Addons
            .Where(addon => addon.Category.Equals(category, StringComparison.OrdinalIgnoreCase) && addon.IsInstallable)
            .OrderBy(addon => addon.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        _pendingAddon = null;
        _pendingCategory = category;
        _installPreviewDialog.Title = $"Install {category}";
        _installPreviewDialog.DialogText =
            $"Install {entries.Count} entries from category '{category}':\n\n" +
            string.Join("\n", entries.Select(addon => $"- {addon.Name} [{addon.Version}] -> {addon.TargetPath}")) +
            "\n\nThis operation may overwrite existing target directories.";
        _installPreviewDialog.PopupCentered();
    }

    private async void OnInstallPreviewConfirmed()
    {
        if (_pendingAddon is not null)
        {
            await InstallEntryAsync(_pendingAddon);
            _pendingAddon = null;
            return;
        }

        if (!string.IsNullOrWhiteSpace(_pendingCategory))
        {
            var category = _pendingCategory;
            _pendingCategory = "";
            await InstallCategoryAsync(category);
        }
    }

    private void EnablePlugin(AddonEntry addon)
    {
        if (string.IsNullOrWhiteSpace(addon.PluginName))
        {
            return;
        }

        try
        {
            var editorInterface = Engine.GetSingleton("EditorInterface");
            editorInterface.Call("set_plugin_enabled", addon.PluginName, true);
            ProjectSettings.Save();
        }
        catch (Exception ex)
        {
            SetStatus($"Installed {addon.Name}, but enabling plugin failed: {ex.Message}");
        }
    }

    private void SetStatus(string message)
    {
        if (_statusLabel is not null)
        {
            _statusLabel.Text = message;
        }
    }
}
