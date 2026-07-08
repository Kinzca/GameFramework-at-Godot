namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Minimal diagnostics facade used by bootstrap code before the full diagnostics service exists.
/// </summary>
public interface IFrameworkDiagnostics
{
    /// <summary>Records an informational framework diagnostic.</summary>
    void Info(string code, string message);

    /// <summary>Records a warning framework diagnostic.</summary>
    void Warn(string code, string message);

    /// <summary>Records an error framework diagnostic.</summary>
    void Error(string code, string message);
}
