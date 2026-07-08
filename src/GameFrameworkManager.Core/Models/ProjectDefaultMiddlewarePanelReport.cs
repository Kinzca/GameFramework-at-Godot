namespace GameFrameworkManager.Core.Models;

/// <summary>
/// GameFramework panel report for Project Default middleware installability.
/// </summary>
public sealed class ProjectDefaultMiddlewarePanelReport
{
    /// <summary>Overall panel state.</summary>
    public string OverallStatus { get; set; } = "";

    /// <summary>Whether Runtime Core remains bootable without these middleware packages.</summary>
    public bool CoreBootable { get; set; }

    /// <summary>Whether the current fallback Default Flow is blocked by middleware absence.</summary>
    public bool DefaultFlowBlocked { get; set; }

    /// <summary>Rows for each Project Default middleware package.</summary>
    public List<ProjectDefaultMiddlewarePanelRow> Rows { get; set; } = [];

    /// <summary>Active diagnostics for the current checkout state.</summary>
    public List<ProjectDefaultMiddlewarePanelDiagnostic> Diagnostics { get; set; } = [];

    /// <summary>Reference catalog for install failure states that may occur during panel/CLI workflows.</summary>
    public List<ProjectDefaultMiddlewarePanelDiagnostic> DiagnosticCatalog { get; set; } = [];

    /// <summary>Plain boundary notes for panel and CLI evidence.</summary>
    public List<string> EvidenceBoundaries { get; set; } = [];

    /// <summary>User-facing next actions.</summary>
    public List<string> NextActions { get; set; } = [];
}
