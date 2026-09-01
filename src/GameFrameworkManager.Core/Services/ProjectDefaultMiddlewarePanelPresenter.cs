using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Builds deterministic panel output for Project Default middleware installability.
/// </summary>
public static class ProjectDefaultMiddlewarePanelPresenter
{
    private static readonly string[] MiddlewareIds = ["fairygui", "sound_manager"];

    /// <summary>Creates a panel report from repository manifest, lock, local files, and project settings.</summary>
    public static ProjectDefaultMiddlewarePanelReport Present(string projectRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);

        var manifest = new ManifestService().Load(Path.Combine(projectRoot, "framework.addons.json"));
        var lockFile = new LockFileService().Load(Path.Combine(projectRoot, "framework.addons.lock.json"));
        var projectText = ReadProjectGodot(projectRoot);

        var rows = manifest.Addons
            .Where(addon => MiddlewareIds.Contains(addon.Id, StringComparer.OrdinalIgnoreCase))
            .OrderBy(addon => Array.IndexOf(MiddlewareIds, addon.Id.ToLowerInvariant()))
            .Select(addon => BuildRow(projectRoot, addon, lockFile, projectText))
            .ToList();

        return new ProjectDefaultMiddlewarePanelReport
        {
            OverallStatus = rows.All(row => row.CanInstallFromPanel)
                ? "ACTIONABLE"
                : rows.Any(row => row.CanInstallFromPanel)
                    ? "ACTIONABLE_WITH_MANUAL_BLOCKERS"
                    : "MANUAL_ONLY",
            CoreBootable = true,
            DefaultFlowBlocked = false,
            Rows = rows,
            Diagnostics = rows.SelectMany(row => row.Diagnostics).ToList(),
            DiagnosticCatalog = BuildFailureCatalog().ToList(),
            EvidenceBoundaries =
            [
                "CLI file installation: install-addon may download, stage, replace files, and write framework.addons.lock.json.",
                "Local file presence: target path and plugin.cfg are checked in this checkout and are not implied by manifest or lock alone.",
                "Godot editor plugin enablement: EditorInterface state requires editor context and is reported as NOT_ENABLED or NOT_RUN when unavailable.",
                "Project readiness: READY requires matching lock, target files, plugin.cfg, and editor enablement; partial states do not become READY."
            ],
            NextActions = rows.Select(row => $"{row.Id}: {row.NextAction}").ToList()
        };
    }

    private static ProjectDefaultMiddlewarePanelRow BuildRow(
        string projectRoot,
        AddonEntry addon,
        LockFile lockFile,
        string projectText)
    {
        var targetPath = PathSafety.ResolveInside(projectRoot, addon.TargetPath);
        var targetExists = Directory.Exists(targetPath) || File.Exists(targetPath);
        var pluginConfigPath = string.IsNullOrWhiteSpace(addon.TargetPath)
            ? ""
            : addon.TargetPath.TrimEnd('/', '\\') + "/plugin.cfg";
        var pluginConfigExists = !addon.EnablePlugin || File.Exists(Path.Combine(targetPath, "plugin.cfg"));
        var lockEntry = lockFile.Installed.FirstOrDefault(entry => entry.Id.Equals(addon.Id, StringComparison.OrdinalIgnoreCase));
        var lockState = GetLockState(addon, lockEntry, targetExists, pluginConfigExists);
        var localFilePresence = GetLocalFilePresence(addon, targetExists, pluginConfigExists);
        var editorEnablement = GetEditorEnablement(addon, projectText, pluginConfigPath);
        var canInstall = CanOfferInstall(addon);
        var installability = canInstall ? "INSTALL_PLAN_AVAILABLE" : "MANUAL_ONLY";
        var projectReadiness = GetProjectReadiness(canInstall, lockState, localFilePresence, editorEnablement);
        var manualBlocker = canInstall
            ? ""
            : BuildManualBlocker(pluginConfigPath, localFilePresence, editorEnablement);
        var installCommand = canInstall
            ? $"dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj -- \"<project-root>\" install-addon {addon.Id}"
            : "";
        var row = new ProjectDefaultMiddlewarePanelRow
        {
            Id = addon.Id,
            Name = addon.Name,
            Category = addon.Category,
            Kind = addon.Kind,
            SourceState = GetSourceState(addon),
            Installability = installability,
            LockState = lockState,
            LocalFilePresence = localFilePresence,
            EditorPluginEnablement = editorEnablement,
            ProjectReadiness = projectReadiness,
            TargetPath = addon.TargetPath,
            PluginConfigPath = pluginConfigPath,
            PluginName = addon.PluginName,
            CanInstallFromPanel = canInstall,
            InstallCommand = installCommand,
            ManualBlocker = manualBlocker,
            NextAction = BuildNextAction(canInstall, localFilePresence, editorEnablement),
            BlocksCoreBoot = false,
            BlocksDefaultFlow = false
        };

        row.Diagnostics.AddRange(BuildRowDiagnostics(addon, row, lockEntry is not null));
        return row;
    }

    private static bool CanOfferInstall(AddonEntry addon)
    {
        if (!addon.IsInstallable ||
            string.IsNullOrWhiteSpace(addon.Version) ||
            addon.Version.Equals("manual", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(addon.TargetPath) ||
            (addon.EnablePlugin && string.IsNullOrWhiteSpace(addon.PluginName)))
        {
            return false;
        }

        if (addon.SourceKind.Equals("local_directory", StringComparison.OrdinalIgnoreCase))
        {
            return !string.IsNullOrWhiteSpace(addon.SourcePath);
        }

        return addon.SourceKind.Equals("zip", StringComparison.OrdinalIgnoreCase) &&
               !addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetSourceState(AddonEntry addon)
    {
        if (addon.SourceKind.Equals("local_directory", StringComparison.OrdinalIgnoreCase))
        {
            return "LOCAL_DIRECTORY";
        }

        if (addon.SourceKind.Equals("zip", StringComparison.OrdinalIgnoreCase) && addon.IsInstallable)
        {
            return "PINNED_ZIP";
        }

        if (addon.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase))
        {
            return "BUILTIN";
        }

        return "MANUAL_ONLY";
    }

    private static string GetLockState(AddonEntry addon, LockEntry? lockEntry, bool targetExists, bool pluginConfigExists)
    {
        if (lockEntry is null)
        {
            return "ABSENT";
        }

        var drift = !lockEntry.Version.Equals(addon.Version, StringComparison.Ordinal)
                    || !lockEntry.SourceUrl.Equals(addon.SourceUrl, StringComparison.Ordinal)
                    || !lockEntry.TargetPath.Equals(addon.TargetPath, StringComparison.Ordinal)
                    || lockEntry.Enabled != addon.EnablePlugin
                    || !targetExists
                    || !pluginConfigExists;
        return drift ? "DRIFT" : "MATCHED";
    }

    private static string GetLocalFilePresence(AddonEntry addon, bool targetExists, bool pluginConfigExists)
    {
        if (!targetExists)
        {
            return "TARGET_MISSING";
        }

        if (addon.EnablePlugin && !pluginConfigExists)
        {
            return "PLUGIN_CFG_MISSING";
        }

        return "PRESENT";
    }

    private static string GetEditorEnablement(AddonEntry addon, string projectText, string pluginConfigPath)
    {
        if (!addon.EnablePlugin)
        {
            return "NOT_REQUIRED";
        }

        var enabledPath = "res://" + pluginConfigPath;
        return projectText.Contains(enabledPath, StringComparison.OrdinalIgnoreCase)
            ? "ENABLED"
            : "NOT_ENABLED";
    }

    private static string GetProjectReadiness(
        bool canInstall,
        string lockState,
        string localFilePresence,
        string editorEnablement)
    {
        if (lockState == "MATCHED" && localFilePresence == "PRESENT" && (editorEnablement == "ENABLED" || editorEnablement == "NOT_REQUIRED"))
        {
            return "READY";
        }

        if (!canInstall && localFilePresence == "PRESENT" && editorEnablement == "ENABLED")
        {
            return "LOCAL_PLUGIN_READY_MANUAL";
        }

        if (!canInstall && localFilePresence == "PRESENT")
        {
            return "LOCAL_PLUGIN_FILES_PRESENT";
        }

        return canInstall ? "FILES_INSTALLABLE_EDITOR_NOT_READY" : "MANUAL_ONLY";
    }

    private static string BuildManualBlocker(
        string pluginConfigPath,
        string localFilePresence,
        string editorEnablement)
    {
        if (localFilePresence == "PRESENT" && editorEnablement == "ENABLED")
        {
            return $"MANUAL_LOCAL: local plugin descriptor is present and enabled at {pluginConfigPath}; one-click install still requires a fixed zip source.";
        }

        if (localFilePresence == "PRESENT")
        {
            return $"MANUAL_LOCAL: local plugin descriptor is present at {pluginConfigPath}; enable it in Godot before runtime walkthrough.";
        }

        return $"MANUAL_ONLY: fixed zip source, standard addon layout, and final {pluginConfigPath} are not validated.";
    }

    private static string BuildNextAction(
        bool canInstall,
        string localFilePresence,
        string editorEnablement)
    {
        if (canInstall)
        {
            return "Run install-addon, then validate plugin.cfg and enable the plugin in the Godot editor panel.";
        }

        if (localFilePresence == "PRESENT" && editorEnablement == "ENABLED")
        {
            return "Run FairyGUI runtime walkthrough and keep one-click install blocked until a fixed zip source exists.";
        }

        if (localFilePresence == "PRESENT")
        {
            return "Enable the local plugin in the Godot editor, then run FairyGUI runtime walkthrough.";
        }

        return "Keep manual; package or provide a standard Godot addon payload before one-click install.";
    }

    private static List<ProjectDefaultMiddlewarePanelDiagnostic> BuildRowDiagnostics(
        AddonEntry addon,
        ProjectDefaultMiddlewarePanelRow row,
        bool hasLockEntry)
    {
        var diagnostics = new List<ProjectDefaultMiddlewarePanelDiagnostic>();
        if (!row.CanInstallFromPanel)
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.manual_only",
                addon.Id,
                "MANUAL_ONLY",
                "Manifest entry is manual or lacks a validated reproducible source.",
                "Do not expose one-click install. Package a reproducible local directory or pinned archive first.",
                blocksTooling: true));
        }

        if (!hasLockEntry)
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.lock_absent",
                addon.Id,
                "INFO",
                "No framework.addons.lock.json entry exists for this middleware.",
                "Run the install plan before treating the package as locally installed.",
                blocksTooling: row.CanInstallFromPanel));
        }

        if (row.LockState == "DRIFT")
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.lock_drift",
                addon.Id,
                "WARNING",
                "Lock metadata does not match manifest or local target state.",
                "Refresh install evidence, repair local target files, or remove stale lock state.",
                blocksTooling: true));
        }

        if (row.LocalFilePresence == "TARGET_MISSING")
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.target_missing",
                addon.Id,
                "WARNING",
                $"Target path is missing: {addon.TargetPath}.",
                row.CanInstallFromPanel ? "Run the install plan to create the target path." : "Install or package the middleware manually.",
                blocksTooling: row.CanInstallFromPanel));
        }
        else if (row.LocalFilePresence == "PLUGIN_CFG_MISSING")
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.plugin_cfg_missing",
                addon.Id,
                "ERROR",
                $"Expected plugin descriptor is missing: {row.PluginConfigPath}.",
                "Repair the package payload so plugin.cfg exists at the final addon root.",
                blocksTooling: true));
        }

        if (row.EditorPluginEnablement == "NOT_ENABLED")
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.plugin_not_enabled",
                addon.Id,
                "NOT_RUN",
                "Godot editor plugin enablement is not present in project.godot.",
                "Open the GameFramework panel in the editor and enable/validate the plugin after file install.",
                blocksTooling: true));
        }

        if (row.CanInstallFromPanel)
        {
            diagnostics.Add(Diagnostic(
                "gf.middleware.install_plan_available",
                addon.Id,
                "ACTIONABLE",
                "The reproducible source and plugin metadata are sufficient for a file-install plan.",
                row.InstallCommand,
                blocksTooling: false));
        }

        return diagnostics;
    }

    private static IEnumerable<ProjectDefaultMiddlewarePanelDiagnostic> BuildFailureCatalog()
    {
        yield return Diagnostic("gf.middleware.download_unavailable", "install-plan", "UNAVAILABLE", "Network or downloader is unavailable before download.", "Retry with network access or use an approved local file source.", blocksTooling: true);
        yield return Diagnostic("gf.middleware.download_failed", "install-plan", "FAIL", "Pinned archive download failed.", "Keep lock unchanged, preserve existing target, and retry after fixing source/network.", blocksTooling: true);
        yield return Diagnostic("gf.middleware.archive_subdir_mismatch", "install-plan", "FAIL", "Archive payload does not contain the declared archive_subdir.", "Correct archive_subdir or choose a package archive with the expected addon root.", blocksTooling: true);
        yield return Diagnostic("gf.middleware.rollback_required", "install-plan", "RECOVERY", "File replacement or lock update failed after staging.", "Restore previous target backup and avoid writing success lock evidence.", blocksTooling: true);
        yield return Diagnostic("gf.middleware.recovery_required", "install-plan", "RECOVERY", "Editor/plugin side effects could not be proven rolled back.", "Inspect project.godot enabled plugins, autoloads, and package-owned settings manually.", blocksTooling: true);
    }

    private static ProjectDefaultMiddlewarePanelDiagnostic Diagnostic(
        string code,
        string packageId,
        string severity,
        string message,
        string action,
        bool blocksTooling)
    {
        return new ProjectDefaultMiddlewarePanelDiagnostic
        {
            Code = code,
            SystemId = "GF-MANIFEST",
            PackageId = packageId,
            Severity = severity,
            Message = message,
            Action = action,
            BlocksCoreBoot = false,
            BlocksDefaultFlow = false,
            BlocksTooling = blocksTooling
        };
    }

    private static string ReadProjectGodot(string projectRoot)
    {
        var path = Path.Combine(projectRoot, "project.godot");
        return File.Exists(path) ? File.ReadAllText(path) : "";
    }
}
