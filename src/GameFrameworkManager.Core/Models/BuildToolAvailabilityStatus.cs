namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Explicit local tool probe status used by GF-BUILD preflight.
/// </summary>
public enum BuildToolAvailabilityStatus
{
    /// <summary>The tool was probed and matches the required baseline.</summary>
    Available,

    /// <summary>The tool was probed but was not found.</summary>
    Missing,

    /// <summary>The tool was probed but does not match the required baseline.</summary>
    VersionMismatch,

    /// <summary>The tool probe did not run and the report must not imply success.</summary>
    NotRun
}
