namespace GameFrameworkManager.Core.Models;

/// <summary>
/// A single stage in the final GF-BUILD release evidence matrix.
/// </summary>
public sealed class BuildReleaseEvidenceStage
{
    /// <summary>Stable stage id used by tests and evidence readers.</summary>
    public string StageId { get; init; } = string.Empty;

    /// <summary>Human-readable stage name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Stage status.</summary>
    public BuildReleaseStageStatus Status { get; init; } = BuildReleaseStageStatus.NotRun;

    /// <summary>Short sanitized summary.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Tooling service or artifact that produced this evidence.</summary>
    public string EvidenceSource { get; init; } = string.Empty;

    /// <summary>Ordered sanitized issues for this stage.</summary>
    public IReadOnlyList<BuildReleaseEvidenceIssue> Issues { get; init; } = [];
}
