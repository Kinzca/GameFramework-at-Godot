namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Explicit evidence state for a Godot export invocation.
/// </summary>
public enum BuildExportInvocationStatus
{
    /// <summary>No export invocation was attempted.</summary>
    NotRun,

    /// <summary>Only a dry-run or static validation was performed.</summary>
    DryRun,

    /// <summary>A real Godot export invocation was performed.</summary>
    Invoked,

    /// <summary>The export invocation was intentionally skipped with evidence.</summary>
    Skipped,

    /// <summary>The export invocation is blocked by local tooling or validation state.</summary>
    Blocked
}
