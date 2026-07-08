namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable report sections consumed by CLI and editor validation UI.
/// </summary>
public enum CoreValidationSection
{
    /// <summary>Runtime Core installation state.</summary>
    CoreInstalledState,

    /// <summary>Mandatory GameFrameworkRoot Autoload readiness.</summary>
    AutoloadReadiness,

    /// <summary>Core bootability preflight result.</summary>
    BootablePreflight,

    /// <summary>Diagnostics and health report readiness summary.</summary>
    DiagnosticsSummary,

    /// <summary>Manifest shape and validation result.</summary>
    ManifestValidation,

    /// <summary>Package installability and manual source guidance.</summary>
    Installability,

    /// <summary>Local file presence and lock drift checks.</summary>
    LocalFilePresence,

    /// <summary>Godot project and editor-facing file readiness.</summary>
    EditorProjectReadiness,

    /// <summary>Local AI tooling state.</summary>
    AiTooling
}
