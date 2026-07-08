namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain local tool availability evidence supplied to GF-BUILD preflight.
/// </summary>
public sealed class BuildToolAvailability
{
    /// <summary>Stable tool id such as godot or dotnet.</summary>
    public string ToolId { get; init; } = string.Empty;

    /// <summary>Required baseline version or version prefix.</summary>
    public string RequiredVersion { get; init; } = string.Empty;

    /// <summary>Observed version, when the probe ran.</summary>
    public string ActualVersion { get; init; } = string.Empty;

    /// <summary>Sanitized executable path or command name, when known.</summary>
    public string ExecutablePath { get; init; } = string.Empty;

    /// <summary>Explicit probe status.</summary>
    public BuildToolAvailabilityStatus Status { get; init; } = BuildToolAvailabilityStatus.NotRun;

    /// <summary>Sanitized probe message.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Creates a successful tool probe result.</summary>
    public static BuildToolAvailability Available(
        string toolId,
        string requiredVersion,
        string actualVersion,
        string executablePath = "")
    {
        return new BuildToolAvailability
        {
            ToolId = toolId,
            RequiredVersion = requiredVersion,
            ActualVersion = actualVersion,
            ExecutablePath = executablePath,
            Status = BuildToolAvailabilityStatus.Available,
            Message = "Tool probe passed."
        };
    }

    /// <summary>Creates a missing tool probe result.</summary>
    public static BuildToolAvailability Missing(
        string toolId,
        string requiredVersion,
        string message,
        string executablePath = "")
    {
        return new BuildToolAvailability
        {
            ToolId = toolId,
            RequiredVersion = requiredVersion,
            ExecutablePath = executablePath,
            Status = BuildToolAvailabilityStatus.Missing,
            Message = message
        };
    }

    /// <summary>Creates a version mismatch probe result.</summary>
    public static BuildToolAvailability VersionMismatch(
        string toolId,
        string requiredVersion,
        string actualVersion,
        string message,
        string executablePath = "")
    {
        return new BuildToolAvailability
        {
            ToolId = toolId,
            RequiredVersion = requiredVersion,
            ActualVersion = actualVersion,
            ExecutablePath = executablePath,
            Status = BuildToolAvailabilityStatus.VersionMismatch,
            Message = message
        };
    }

    /// <summary>Creates an explicit not-run probe result.</summary>
    public static BuildToolAvailability NotRun(
        string toolId,
        string requiredVersion,
        string message)
    {
        return new BuildToolAvailability
        {
            ToolId = toolId,
            RequiredVersion = requiredVersion,
            Status = BuildToolAvailabilityStatus.NotRun,
            Message = message
        };
    }
}
