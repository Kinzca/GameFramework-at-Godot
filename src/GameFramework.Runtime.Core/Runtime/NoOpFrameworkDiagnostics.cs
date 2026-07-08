namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Diagnostics placeholder used until the dedicated diagnostics service is installed.
/// </summary>
public sealed class NoOpFrameworkDiagnostics : IFrameworkDiagnostics
{
    /// <inheritdoc />
    public void Info(string code, string message)
    {
    }

    /// <inheritdoc />
    public void Warn(string code, string message)
    {
    }

    /// <inheritdoc />
    public void Error(string code, string message)
    {
    }
}
