namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Static validation status for export preset metadata.
/// </summary>
public enum BuildExportPresetStatus
{
    /// <summary>A matching preset exists and required fields are present.</summary>
    Present,

    /// <summary>The export preset file is missing.</summary>
    Missing,

    /// <summary>No preset matches the selected target platform.</summary>
    Unsupported,

    /// <summary>The preset file exists but cannot be parsed or lacks required fields.</summary>
    Malformed,

    /// <summary>Preset validation did not run.</summary>
    NotRun
}
