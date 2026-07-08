namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for settings load/save operations.
/// </summary>
public enum SettingsOperationStatus
{
    /// <summary>The operation completed successfully.</summary>
    Succeeded,

    /// <summary>The operation failed and diagnostics explain the cause.</summary>
    Failed
}
