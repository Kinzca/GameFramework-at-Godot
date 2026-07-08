namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Build/test/smoke command evidence row recorded by final GF-BUILD release evidence.
/// </summary>
public sealed class BuildReleaseBuildTestCommandResult
{
    /// <summary>Command line that was executed or handed off.</summary>
    public string Command { get; init; } = string.Empty;

    /// <summary>Plain status such as PASS, FAIL, BLOCKED, or NotRun.</summary>
    public string Status { get; init; } = "NotRun";

    /// <summary>Sanitized notes with exact local verification result or failure cause.</summary>
    public string Notes { get; init; } = "Awaiting local story-runner verification or exact failure capture.";
}
