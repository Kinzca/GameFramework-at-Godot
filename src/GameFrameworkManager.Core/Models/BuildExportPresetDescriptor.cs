namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain parsed Godot export preset metadata used by GF-BUILD validation.
/// </summary>
public sealed class BuildExportPresetDescriptor
{
    /// <summary>Preset index from export_presets.cfg.</summary>
    public int Index { get; init; }

    /// <summary>Preset display name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Godot platform name from the preset.</summary>
    public string Platform { get; init; } = string.Empty;

    /// <summary>Repository-relative export output path from the preset.</summary>
    public string ExportPath { get; init; } = string.Empty;

    /// <summary>Godot export filter mode.</summary>
    public string ExportFilter { get; init; } = string.Empty;

    /// <summary>Comma-separated include filter from the preset.</summary>
    public string IncludeFilter { get; init; } = string.Empty;

    /// <summary>Comma-separated exclude filter from the preset.</summary>
    public string ExcludeFilter { get; init; } = string.Empty;
}
