namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result of the GF-NETWORK release safety gate.
/// </summary>
public sealed record NetworkReleaseSafetyReport
{
    /// <summary>Creates a release safety report.</summary>
    public NetworkReleaseSafetyReport(
        NetworkReleaseSafetyStatus status,
        VersionBuildMode buildMode,
        NetworkPolicyValidationReport validation,
        NetworkDiagnosticRedactionReport redaction,
        IReadOnlyList<NetworkPolicyIssue> issues)
    {
        if (!Enum.IsDefined(status) || status == NetworkReleaseSafetyStatus.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Network release safety status must be concrete.");
        }

        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Build mode must be defined.");
        }

        ArgumentNullException.ThrowIfNull(validation);
        ArgumentNullException.ThrowIfNull(redaction);
        ArgumentNullException.ThrowIfNull(issues);

        Status = status;
        BuildMode = buildMode;
        Validation = validation;
        Redaction = redaction;
        Issues = issues.ToArray();
    }

    /// <summary>Gets whether the release safety check passed.</summary>
    public bool Succeeded => Status == NetworkReleaseSafetyStatus.Allowed;

    /// <summary>Gets the release safety status.</summary>
    public NetworkReleaseSafetyStatus Status { get; }

    /// <summary>Gets the build mode evaluated by the gate.</summary>
    public VersionBuildMode BuildMode { get; }

    /// <summary>Gets policy validation details.</summary>
    public NetworkPolicyValidationReport Validation { get; }

    /// <summary>Gets diagnostic redaction details.</summary>
    public NetworkDiagnosticRedactionReport Redaction { get; }

    /// <summary>Gets combined release safety issues.</summary>
    public IReadOnlyList<NetworkPolicyIssue> Issues { get; }
}
