namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Project Default middleware installability row for the GameFramework panel.
/// </summary>
public sealed class ProjectDefaultMiddlewarePanelRow
{
    /// <summary>Manifest package id.</summary>
    public string Id { get; set; } = "";

    /// <summary>Manifest display name.</summary>
    public string Name { get; set; } = "";

    /// <summary>Manifest package category.</summary>
    public string Category { get; set; } = "";

    /// <summary>Manifest package kind.</summary>
    public string Kind { get; set; } = "";

    /// <summary>Manifest source state, for example PINNED_ZIP or MANUAL_ONLY.</summary>
    public string SourceState { get; set; } = "";

    /// <summary>Panel installability state.</summary>
    public string Installability { get; set; } = "";

    /// <summary>Lock state for this checkout.</summary>
    public string LockState { get; set; } = "";

    /// <summary>Local target and descriptor state.</summary>
    public string LocalFilePresence { get; set; } = "";

    /// <summary>Editor plugin enablement state.</summary>
    public string EditorPluginEnablement { get; set; } = "";

    /// <summary>Aggregated project-readiness state.</summary>
    public string ProjectReadiness { get; set; } = "";

    /// <summary>Manifest target path.</summary>
    public string TargetPath { get; set; } = "";

    /// <summary>Expected plugin.cfg path relative to the project root.</summary>
    public string PluginConfigPath { get; set; } = "";

    /// <summary>Godot plugin name used in editor enablement.</summary>
    public string PluginName { get; set; } = "";

    /// <summary>Whether the panel may offer one-click file installation for this row.</summary>
    public bool CanInstallFromPanel { get; set; }

    /// <summary>Executable CLI file-install command when a pinned install plan exists.</summary>
    public string InstallCommand { get; set; } = "";

    /// <summary>Manual blocker when automatic install must not be offered.</summary>
    public string ManualBlocker { get; set; } = "";

    /// <summary>Next action displayed to the user.</summary>
    public string NextAction { get; set; } = "";

    /// <summary>Whether this middleware issue blocks Runtime Core boot.</summary>
    public bool BlocksCoreBoot { get; set; }

    /// <summary>Whether this middleware issue blocks the current Default Flow fallback path.</summary>
    public bool BlocksDefaultFlow { get; set; }

    /// <summary>Diagnostics associated with this row.</summary>
    public List<ProjectDefaultMiddlewarePanelDiagnostic> Diagnostics { get; set; } = [];
}
