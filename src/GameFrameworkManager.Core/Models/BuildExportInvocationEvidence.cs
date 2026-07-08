namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain evidence describing whether a Godot export command was invoked.
/// </summary>
public sealed class BuildExportInvocationEvidence
{
    /// <summary>Explicit export invocation status.</summary>
    public BuildExportInvocationStatus Status { get; init; } = BuildExportInvocationStatus.NotRun;

    /// <summary>Sanitized message or command evidence.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Repository-relative exported artifact path, when a real export produced one.</summary>
    public string ExportedArtifactPath { get; init; } = string.Empty;

    /// <summary>Creates explicit not-run export evidence.</summary>
    public static BuildExportInvocationEvidence NotRun(string message)
    {
        return new BuildExportInvocationEvidence
        {
            Status = BuildExportInvocationStatus.NotRun,
            Message = message
        };
    }

    /// <summary>Creates dry-run export evidence.</summary>
    public static BuildExportInvocationEvidence DryRun(string message)
    {
        return new BuildExportInvocationEvidence
        {
            Status = BuildExportInvocationStatus.DryRun,
            Message = message
        };
    }

    /// <summary>Creates real export invocation evidence.</summary>
    public static BuildExportInvocationEvidence Invoked(string exportedArtifactPath, string message)
    {
        return new BuildExportInvocationEvidence
        {
            Status = BuildExportInvocationStatus.Invoked,
            ExportedArtifactPath = exportedArtifactPath,
            Message = message
        };
    }

    /// <summary>Creates skipped export evidence.</summary>
    public static BuildExportInvocationEvidence Skipped(string message)
    {
        return new BuildExportInvocationEvidence
        {
            Status = BuildExportInvocationStatus.Skipped,
            Message = message
        };
    }

    /// <summary>Creates blocked export evidence.</summary>
    public static BuildExportInvocationEvidence Blocked(string message)
    {
        return new BuildExportInvocationEvidence
        {
            Status = BuildExportInvocationStatus.Blocked,
            Message = message
        };
    }
}
