namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by GF-VERSION environment policy resolution.
/// </summary>
public sealed record VersionEnvironmentResolutionResult
{
    /// <summary>Creates an environment resolution result.</summary>
    public VersionEnvironmentResolutionResult(
        VersionEnvironmentResolutionStatus status,
        string activeEnvironment,
        string metadataEnvironment,
        string? requestedEnvironment,
        string settingsKey,
        VersionCompatibilityResult policyResult,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Environment resolution status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(activeEnvironment);
        ArgumentException.ThrowIfNullOrWhiteSpace(metadataEnvironment);
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsKey);
        ArgumentNullException.ThrowIfNull(policyResult);

        Status = status;
        ActiveEnvironment = activeEnvironment.Trim();
        MetadataEnvironment = metadataEnvironment.Trim();
        RequestedEnvironment = string.IsNullOrWhiteSpace(requestedEnvironment)
            ? null
            : VersionBuildInfoSanitizer.SanitizeDiagnosticValue(requestedEnvironment);
        SettingsKey = settingsKey.Trim();
        PolicyResult = policyResult;
        Diagnostics = Array.AsReadOnly((diagnostics ?? []).ToArray());
    }

    /// <summary>Gets whether the requested environment policy check succeeded.</summary>
    public bool Succeeded => PolicyResult.Succeeded;

    /// <summary>Gets whether a settings override became the active environment.</summary>
    public bool OverrideApplied => Status == VersionEnvironmentResolutionStatus.OverrideApplied;

    /// <summary>Gets the resolution status.</summary>
    public VersionEnvironmentResolutionStatus Status { get; }

    /// <summary>Gets the active environment after policy resolution.</summary>
    public string ActiveEnvironment { get; }

    /// <summary>Gets the immutable environment from build metadata.</summary>
    public string MetadataEnvironment { get; }

    /// <summary>Gets the requested settings override, when one was present.</summary>
    public string? RequestedEnvironment { get; }

    /// <summary>Gets the GF-SETTINGS key used for override lookup.</summary>
    public string SettingsKey { get; }

    /// <summary>Gets the policy compatibility result.</summary>
    public VersionCompatibilityResult PolicyResult { get; }

    /// <summary>Gets stable policy issues.</summary>
    public IReadOnlyList<VersionCompatibilityIssue> Issues => PolicyResult.Issues;

    /// <summary>Gets structured diagnostics created for this resolution.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }
}
