namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Release gate outcome for GF-DEBUG runtime panel availability.
/// </summary>
public enum RuntimeDebugPanelReleaseGateStatus
{
    /// <summary>The panel is available for the current build mode.</summary>
    Allowed,

    /// <summary>The panel is disabled by release/export policy.</summary>
    ReleaseDisabled,

    /// <summary>The panel is allowed in release mode by an explicit local override.</summary>
    ReleaseOverrideAllowed
}

/// <summary>
/// Read-only audit outcome for a runtime debug panel report.
/// </summary>
public enum RuntimeDebugPanelReadOnlyAuditStatus
{
    /// <summary>No mutation-like action metadata was found.</summary>
    Passed,

    /// <summary>Mutation-like action metadata was found.</summary>
    Failed
}

/// <summary>
/// Options used when applying release gating to a runtime debug panel report.
/// </summary>
public sealed record RuntimeDebugPanelReleaseGateOptions
{
    /// <summary>Creates release gate options.</summary>
    public RuntimeDebugPanelReleaseGateOptions(
        VersionBuildMode buildMode = VersionBuildMode.Development,
        bool allowReleaseDebugPanel = false,
        string? source = null)
    {
        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Version build mode must be defined.");
        }

        BuildMode = buildMode;
        AllowReleaseDebugPanel = allowReleaseDebugPanel;
        Source = string.IsNullOrWhiteSpace(source) ? "gf-debug.release-gate" : source.Trim();
    }

    /// <summary>Authoritative build mode used for debug panel availability.</summary>
    public VersionBuildMode BuildMode { get; }

    /// <summary>Whether an explicitly controlled release build may expose the panel.</summary>
    public bool AllowReleaseDebugPanel { get; }

    /// <summary>Stable report source id used after policy application.</summary>
    public string Source { get; }
}

/// <summary>
/// Result of applying release gating and redaction to a runtime debug panel report.
/// </summary>
public sealed record RuntimeDebugPanelReleaseGateResult
{
    /// <summary>Creates a release gate result.</summary>
    public RuntimeDebugPanelReleaseGateResult(
        RuntimeDebugPanelReleaseGateStatus status,
        VersionBuildMode buildMode,
        RuntimeDebugPanelReport report,
        RuntimeDebugPanelReadOnlyAuditResult readOnlyAudit,
        string? message = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Release gate status must be defined.");
        }

        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Version build mode must be defined.");
        }

        Status = status;
        BuildMode = buildMode;
        Report = report ?? throw new ArgumentNullException(nameof(report));
        ReadOnlyAudit = readOnlyAudit ?? throw new ArgumentNullException(nameof(readOnlyAudit));
        Message = string.IsNullOrWhiteSpace(message) ? string.Empty : message.Trim();
    }

    /// <summary>Release gate status.</summary>
    public RuntimeDebugPanelReleaseGateStatus Status { get; }

    /// <summary>Build mode used for the gate decision.</summary>
    public VersionBuildMode BuildMode { get; }

    /// <summary>Policy-safe report. Release-disabled reports do not expose the original panel sections.</summary>
    public RuntimeDebugPanelReport Report { get; }

    /// <summary>Read-only audit result for the policy-safe report.</summary>
    public RuntimeDebugPanelReadOnlyAuditResult ReadOnlyAudit { get; }

    /// <summary>Display-ready gate message.</summary>
    public string Message { get; }

    /// <summary>Gets whether a visible runtime debug overlay may be opened.</summary>
    public bool CanOpenPanel => Status is RuntimeDebugPanelReleaseGateStatus.Allowed or RuntimeDebugPanelReleaseGateStatus.ReleaseOverrideAllowed;
}

/// <summary>
/// Single read-only audit issue for GF-DEBUG action metadata.
/// </summary>
public sealed record RuntimeDebugPanelReadOnlyAuditIssue
{
    /// <summary>Creates a read-only audit issue.</summary>
    public RuntimeDebugPanelReadOnlyAuditIssue(
        string actionId,
        string reason)
    {
        ActionId = SanitizeText(actionId);
        Reason = SanitizeText(reason);
    }

    /// <summary>Redacted action id or stable placeholder for the unsafe action.</summary>
    public string ActionId { get; }

    /// <summary>Redacted issue reason.</summary>
    public string Reason { get; }

    private static string SanitizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "[redacted]";
        }

        var trimmed = value.Trim();
        return RuntimeDebugPanelReleaseGatePolicy.IsUnsafeText(trimmed) ? "[redacted]" : trimmed;
    }
}

/// <summary>
/// Read-only audit result for a runtime debug panel report.
/// </summary>
public sealed record RuntimeDebugPanelReadOnlyAuditResult
{
    /// <summary>Creates a read-only audit result.</summary>
    public RuntimeDebugPanelReadOnlyAuditResult(IReadOnlyList<RuntimeDebugPanelReadOnlyAuditIssue>? issues)
    {
        Issues = RuntimeDebugPanelValidation.CopyItems(issues, nameof(issues));
        Status = Issues.Count == 0
            ? RuntimeDebugPanelReadOnlyAuditStatus.Passed
            : RuntimeDebugPanelReadOnlyAuditStatus.Failed;
    }

    /// <summary>Audit status.</summary>
    public RuntimeDebugPanelReadOnlyAuditStatus Status { get; }

    /// <summary>Mutation-like action metadata found during the audit.</summary>
    public IReadOnlyList<RuntimeDebugPanelReadOnlyAuditIssue> Issues { get; }

    /// <summary>Gets whether the report remains read-only.</summary>
    public bool Succeeded => Status == RuntimeDebugPanelReadOnlyAuditStatus.Passed;
}

/// <summary>
/// Applies GF-DEBUG release gating, display redaction, and read-only action checks.
/// </summary>
public static class RuntimeDebugPanelReleaseGatePolicy
{
    private static readonly string[] MutationFragments =
    [
        "mutate",
        "write",
        "delete",
        "remove",
        "reset",
        "replace",
        "override",
        "set_",
        "set.",
        "clear",
        "kill",
        "shutdown"
    ];

    private static readonly string[] EndpointFragments =
    [
        "http://",
        "https://",
        "ws://",
        "wss://",
        "endpoint=",
        "cdn."
    ];

    /// <summary>Applies release gating and redaction to a runtime debug panel report.</summary>
    public static RuntimeDebugPanelReleaseGateResult Apply(
        RuntimeDebugPanelReport report,
        RuntimeDebugPanelReleaseGateOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        var gateOptions = options ?? new RuntimeDebugPanelReleaseGateOptions();
        if (gateOptions.BuildMode == VersionBuildMode.Release && !gateOptions.AllowReleaseDebugPanel)
        {
            var releaseReport = BuildReleaseDisabledReport(report.CapturedAtUtc, gateOptions.Source);
            return new RuntimeDebugPanelReleaseGateResult(
                RuntimeDebugPanelReleaseGateStatus.ReleaseDisabled,
                gateOptions.BuildMode,
                releaseReport,
                AuditReadOnly(releaseReport),
                "Runtime debug UI is disabled by release/export policy.");
        }

        var sanitized = SanitizeReport(report, gateOptions.Source);
        var status = gateOptions.BuildMode == VersionBuildMode.Release
            ? RuntimeDebugPanelReleaseGateStatus.ReleaseOverrideAllowed
            : RuntimeDebugPanelReleaseGateStatus.Allowed;
        return new RuntimeDebugPanelReleaseGateResult(
            status,
            gateOptions.BuildMode,
            sanitized,
            AuditReadOnly(sanitized),
            status == RuntimeDebugPanelReleaseGateStatus.ReleaseOverrideAllowed
                ? "Runtime debug UI is enabled in release mode by explicit override."
                : "Runtime debug UI is available for this non-release build mode.");
    }

    /// <summary>Audits whether report action metadata stays read-only.</summary>
    public static RuntimeDebugPanelReadOnlyAuditResult AuditReadOnly(RuntimeDebugPanelReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var issues = new List<RuntimeDebugPanelReadOnlyAuditIssue>();
        foreach (var action in EnumerateActions(report))
        {
            if (LooksLikeMutationAction(action))
            {
                issues.Add(new RuntimeDebugPanelReadOnlyAuditIssue(
                    action.ActionId,
                    "mutation_like_action_metadata"));
            }
        }

        return new RuntimeDebugPanelReadOnlyAuditResult(issues);
    }

    /// <summary>Returns whether text looks unsafe for release/debug evidence output.</summary>
    public static bool IsUnsafeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return VersionBuildInfoSanitizer.LooksLikeUnsafeLocalPath(trimmed) ||
               VersionBuildInfoSanitizer.LooksLikeSecretValue(trimmed) ||
               VersionBuildInfoSanitizer.LooksLikeSecretKey(trimmed) ||
               EndpointFragments.Any(fragment => trimmed.Contains(fragment, StringComparison.OrdinalIgnoreCase)) ||
               trimmed.Contains("local ai state", StringComparison.OrdinalIgnoreCase) ||
               trimmed.Contains("generated ai state", StringComparison.OrdinalIgnoreCase) ||
               trimmed.Contains("platform secret", StringComparison.OrdinalIgnoreCase);
    }

    private static RuntimeDebugPanelReport SanitizeReport(RuntimeDebugPanelReport report, string source)
    {
        var sections = report.Sections.Select(SanitizeSection).ToArray();
        return new RuntimeDebugPanelReport(report.CapturedAtUtc, sections, source);
    }

    private static RuntimeDebugPanelSection SanitizeSection(RuntimeDebugPanelSection section)
    {
        return new RuntimeDebugPanelSection(
            section.SectionId,
            SanitizeDisplayText(section.Title, "Runtime Debug Section"),
            section.Status,
            section.Rows.Select(SanitizeRow).ToArray(),
            section.Actions.Select(SanitizeAction).ToArray(),
            SanitizeDisplayText(section.Summary, string.Empty),
            section.UpdatedAtUtc);
    }

    private static RuntimeDebugPanelRow SanitizeRow(RuntimeDebugPanelRow row)
    {
        return new RuntimeDebugPanelRow(
            row.RowId,
            SanitizeDisplayText(row.Label, "Runtime Debug Row"),
            row.Status,
            row.Values.Select(SanitizeValue).ToArray(),
            row.Actions.Select(SanitizeAction).ToArray(),
            row.UpdatedAtUtc);
    }

    private static RuntimeDebugPanelValue SanitizeValue(RuntimeDebugPanelValue value)
    {
        var label = SanitizeValueLabel(value.Label);
        var reason = DetectRedactionReason(value.Key, value.Label, value.DisplayValue);
        if (value.IsRedacted)
        {
            return string.Equals(label, value.Label, StringComparison.Ordinal) && reason.Length == 0
                ? value
                : RuntimeDebugPanelValue.Redacted(
                    value.Key,
                    label,
                    string.IsNullOrWhiteSpace(value.RedactionReason) ? RedactionReasonOrDefault(reason) : value.RedactionReason);
        }

        return reason.Length == 0
            ? value
            : RuntimeDebugPanelValue.Redacted(value.Key, label, reason);
    }

    private static RuntimeDebugPanelAction SanitizeAction(RuntimeDebugPanelAction action)
    {
        if (!IsUnsafeText(action.Label) &&
            !IsUnsafeText(action.Description) &&
            !IsUnsafeText(action.Target))
        {
            return action;
        }

        return new RuntimeDebugPanelAction(
            action.ActionId,
            "Redacted action",
            "Action metadata was redacted by release safety policy.",
            RuntimeDebugPanelActionKind.Unsupported,
            enabled: false);
    }

    private static string SanitizeDisplayText(string value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        return IsUnsafeText(value) ? "[redacted]" : value.Trim();
    }

    private static string SanitizeValueLabel(string label)
    {
        return IsUnsafeText(label) || DetectRedactionReason(label).Length > 0
            ? "Redacted Value"
            : label.Trim();
    }

    private static string RedactionReasonOrDefault(string reason)
    {
        return string.IsNullOrWhiteSpace(reason) ? "sensitive" : reason;
    }

    private static string DetectRedactionReason(params string[] values)
    {
        foreach (var value in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (VersionBuildInfoSanitizer.LooksLikeUnsafeLocalPath(value))
            {
                return "local_path";
            }

            if (value.Contains("cookie", StringComparison.OrdinalIgnoreCase))
            {
                return "cookie";
            }

            if (value.Contains("authorization", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return "authorization";
            }

            if (VersionBuildInfoSanitizer.LooksLikeSecretKey(value) ||
                VersionBuildInfoSanitizer.LooksLikeSecretValue(value) ||
                value.Contains("platform secret", StringComparison.OrdinalIgnoreCase))
            {
                return "secret";
            }

            if (EndpointFragments.Any(fragment => value.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            {
                return "raw_endpoint";
            }

            if (value.Contains("ai_state", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("local ai state", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("generated ai state", StringComparison.OrdinalIgnoreCase))
            {
                return "generated_state";
            }
        }

        return string.Empty;
    }

    private static RuntimeDebugPanelReport BuildReleaseDisabledReport(DateTimeOffset capturedAtUtc, string source)
    {
        var buildSection = new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Build,
            "Build / Release Policy",
            RuntimeDebugPanelStatus.ReleaseDisabled,
            [
                new RuntimeDebugPanelRow(
                    "debug_panel.release_gate",
                    "Runtime Debug UI",
                    RuntimeDebugPanelStatus.ReleaseDisabled,
                    [
                        RuntimeDebugPanelValue.Plain("build.mode", "Build Mode", VersionBuildMode.Release.ToString(), RuntimeDebugPanelValueKind.Status),
                        RuntimeDebugPanelValue.Plain("debug_ui", "Debug UI", "release-disabled", RuntimeDebugPanelValueKind.Status),
                        RuntimeDebugPanelValue.Plain("remote_debugger", "Remote Debugger", "release-disabled", RuntimeDebugPanelValueKind.Status),
                        RuntimeDebugPanelValue.Plain("redaction", "Redaction", "required", RuntimeDebugPanelValueKind.Status),
                        RuntimeDebugPanelValue.Plain("mutation_commands", "Mutation Commands", "not-supported", RuntimeDebugPanelValueKind.Status)
                    ]),
            ],
            [
                new RuntimeDebugPanelAction(
                    "refresh.release_evidence",
                    "Refresh Evidence",
                    "Request a fresh read-only release-gated snapshot.",
                    RuntimeDebugPanelActionKind.Refresh,
                    enabled: false)
            ],
            "Runtime debug UI is disabled by release/export policy.");

        return new RuntimeDebugPanelReport(capturedAtUtc, [buildSection], source);
    }

    private static IEnumerable<RuntimeDebugPanelAction> EnumerateActions(RuntimeDebugPanelReport report)
    {
        return report.Sections.SelectMany(section => section.Actions)
            .Concat(report.Sections.SelectMany(section => section.Rows).SelectMany(row => row.Actions));
    }

    private static bool LooksLikeMutationAction(RuntimeDebugPanelAction action)
    {
        var haystack = string.Join(
            '\n',
            action.ActionId,
            action.Label,
            action.Description,
            action.Target);
        return MutationFragments.Any(fragment => haystack.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }
}
