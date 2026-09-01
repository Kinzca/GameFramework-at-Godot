using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain Loading UI render snapshot passed from the adapter to a concrete Godot surface host.
/// </summary>
public sealed record GodotLoadingUiStatusSnapshot
{
    /// <summary>Creates a plain Loading UI status snapshot.</summary>
    public GodotLoadingUiStatusSnapshot(
        string uiKey,
        Guid instanceId,
        UiLayer layer,
        DefaultLoadingStatusPhase phase,
        string title,
        string message,
        IReadOnlyList<string> detailLines,
        IReadOnlyList<string> actionLines,
        string? diagnosticCode,
        FrameworkDiagnosticSeverity severity,
        bool blocksStartup,
        double progress,
        string progressText,
        string degradedText,
        string errorText,
        string commandHint)
    {
        if (instanceId == Guid.Empty)
        {
            throw new ArgumentException("Loading UI snapshot instance id cannot be empty.", nameof(instanceId));
        }

        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be defined.");
        }

        if (!Enum.IsDefined(phase))
        {
            throw new ArgumentOutOfRangeException(nameof(phase), "Loading status phase must be defined.");
        }

        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), "Diagnostic severity must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(progressText);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandHint);

        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        InstanceId = instanceId;
        Layer = layer;
        Phase = phase;
        Title = title.Trim();
        Message = message.Trim();
        DetailLines = CopyLines(detailLines);
        ActionLines = CopyLines(actionLines);
        DiagnosticCode = string.IsNullOrWhiteSpace(diagnosticCode) ? null : diagnosticCode.Trim();
        Severity = severity;
        BlocksStartup = blocksStartup;
        Progress = Math.Clamp(progress, 0.0, 1.0);
        ProgressText = progressText.Trim();
        DegradedText = degradedText?.Trim() ?? string.Empty;
        ErrorText = errorText?.Trim() ?? string.Empty;
        CommandHint = commandHint.Trim();
    }

    /// <summary>Gets the normalized UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework UI instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the framework layer for the Loading UI instance.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the startup phase being rendered.</summary>
    public DefaultLoadingStatusPhase Phase { get; }

    /// <summary>Gets the UI-visible title.</summary>
    public string Title { get; }

    /// <summary>Gets the UI-visible message.</summary>
    public string Message { get; }

    /// <summary>Gets sanitized UI-visible detail lines.</summary>
    public IReadOnlyList<string> DetailLines { get; }

    /// <summary>Gets sanitized UI-visible action lines.</summary>
    public IReadOnlyList<string> ActionLines { get; }

    /// <summary>Gets the diagnostic code shown in degraded/error states, when available.</summary>
    public string? DiagnosticCode { get; }

    /// <summary>Gets the highest severity represented by this snapshot.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets whether the status blocks the default startup proof path.</summary>
    public bool BlocksStartup { get; }

    /// <summary>Gets normalized progress in the range 0..1.</summary>
    public double Progress { get; }

    /// <summary>Gets the progress text displayed by the Loading UI.</summary>
    public string ProgressText { get; }

    /// <summary>Gets the degraded-state detail text, or an empty string.</summary>
    public string DegradedText { get; }

    /// <summary>Gets the error-state detail text, or an empty string.</summary>
    public string ErrorText { get; }

    /// <summary>Gets the command affordance label or hint text.</summary>
    public string CommandHint { get; }

    /// <summary>Creates a snapshot from a framework UI handle and Project Default loading model.</summary>
    public static GodotLoadingUiStatusSnapshot FromModel(UiHandle handle, DefaultLoadingStatusModel model)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(model);

        var progress = model.ProgressPercent is { } progressPercent
            ? progressPercent / 100.0
            : ProgressForPhase(model.Phase);
        var diagnosticText = FormatDiagnosticText(model);
        return new GodotLoadingUiStatusSnapshot(
            handle.UiKey,
            handle.InstanceId,
            handle.Layer,
            model.Phase,
            model.Title,
            model.Message,
            model.DetailLines,
            model.ActionLines,
            model.DiagnosticCode,
            model.Severity,
            model.BlocksStartup,
            progress,
            ProgressTextForPhase(model.Phase, progress),
            IsDegraded(model) ? diagnosticText : string.Empty,
            IsError(model) ? diagnosticText : string.Empty,
            model.ActionLines.Count > 0 ? "Review action" : "Continue");
    }

    private static bool IsDegraded(DefaultLoadingStatusModel model)
    {
        return model.Phase == DefaultLoadingStatusPhase.Degraded ||
            model.Severity == FrameworkDiagnosticSeverity.Warning;
    }

    private static bool IsError(DefaultLoadingStatusModel model)
    {
        return model.Phase == DefaultLoadingStatusPhase.Error ||
            model.Severity is FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical ||
            model.BlocksStartup;
    }

    private static string FormatDiagnosticText(DefaultLoadingStatusModel model)
    {
        var lines = model.DetailLines.Concat(model.ActionLines).ToArray();
        if (lines.Length == 0)
        {
            return model.Message;
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static double ProgressForPhase(DefaultLoadingStatusPhase phase)
    {
        return phase switch
        {
            DefaultLoadingStatusPhase.Booting => 0.10,
            DefaultLoadingStatusPhase.ConfigSettings => 0.35,
            DefaultLoadingStatusPhase.SceneLoading => 0.65,
            DefaultLoadingStatusPhase.EnteringMain => 0.90,
            DefaultLoadingStatusPhase.Degraded => 0.75,
            DefaultLoadingStatusPhase.Error => 1.00,
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, "Unsupported loading status phase.")
        };
    }

    private static string ProgressTextForPhase(DefaultLoadingStatusPhase phase, double progress)
    {
        var percent = Math.Round(progress * 100, MidpointRounding.AwayFromZero);
        var phaseText = phase == DefaultLoadingStatusPhase.SceneLoading
            ? "Resource / Scene loading"
            : phase.ToString();

        return $"{percent}% - {phaseText}";
    }

    private static IReadOnlyList<string> CopyLines(IReadOnlyList<string>? lines)
    {
        if (lines is null || lines.Count == 0)
        {
            return Array.Empty<string>();
        }

        return Array.AsReadOnly(lines.Select(line => line?.Trim() ?? string.Empty).Where(line => line.Length > 0).ToArray());
    }
}
