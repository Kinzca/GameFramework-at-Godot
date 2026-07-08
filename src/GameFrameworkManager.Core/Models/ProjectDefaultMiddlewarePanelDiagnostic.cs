namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain diagnostic row shown by the Project Default middleware installability panel.
/// </summary>
public sealed class ProjectDefaultMiddlewarePanelDiagnostic
{
    /// <summary>Stable lowercase diagnostic code.</summary>
    public string Code { get; set; } = "";

    /// <summary>Owning system id, such as GF-MANIFEST.</summary>
    public string SystemId { get; set; } = "";

    /// <summary>Package id or workflow id that owns the diagnostic.</summary>
    public string PackageId { get; set; } = "";

    /// <summary>Stable severity or state value.</summary>
    public string Severity { get; set; } = "";

    /// <summary>Human-readable summary of the expected and actual state.</summary>
    public string Message { get; set; } = "";

    /// <summary>Actionable next step for the panel or developer.</summary>
    public string Action { get; set; } = "";

    /// <summary>Whether this diagnostic blocks Runtime Core boot.</summary>
    public bool BlocksCoreBoot { get; set; }

    /// <summary>Whether this diagnostic blocks the current Project Default proof path.</summary>
    public bool BlocksDefaultFlow { get; set; }

    /// <summary>Whether this diagnostic blocks editor tooling or install workflows.</summary>
    public bool BlocksTooling { get; set; }
}
