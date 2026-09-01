using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain normalized Project Default operation result that Story 005 diagnostics can aggregate.
/// </summary>
public sealed record ProjectDefaultCapabilityOperationResult
{
    private ProjectDefaultCapabilityOperationResult(
        string capability,
        string operation,
        bool succeeded,
        string status,
        string? errorCode,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(capability);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(status);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (!succeeded && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed capability operations require a stable error code.", nameof(errorCode));
        }

        Capability = capability.Trim();
        Operation = operation.Trim();
        Succeeded = succeeded;
        Status = status.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the stable Project Default capability name.</summary>
    public string Capability { get; }

    /// <summary>Gets the stable operation name.</summary>
    public string Operation { get; }

    /// <summary>Gets whether the operation completed successfully.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the source result status as a stable plain value.</summary>
    public string Status { get; }

    /// <summary>Gets the source stable error code when failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the source safe result message.</summary>
    public string Message { get; }

    /// <summary>Normalizes a Core UI open result.</summary>
    public static ProjectDefaultCapabilityOperationResult FromUiOpen(UiOpenResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ProjectDefaultCapabilityOperationResult(
            "UI",
            "open",
            result.Succeeded,
            result.Status.ToString(),
            result.ErrorCode,
            result.Message);
    }

    /// <summary>Normalizes a Core audio playback result.</summary>
    public static ProjectDefaultCapabilityOperationResult FromAudioPlayback(AudioPlaybackResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ProjectDefaultCapabilityOperationResult(
            "Audio",
            "play_ui",
            result.Succeeded,
            result.Status.ToString(),
            result.ErrorCode,
            result.Message);
    }

    /// <summary>Normalizes a Core input-frame sample result.</summary>
    public static ProjectDefaultCapabilityOperationResult FromInputFrame(InputFrameUpdateResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ProjectDefaultCapabilityOperationResult(
            result.Capability,
            result.Operation,
            result.Succeeded,
            result.Status.ToString(),
            result.ErrorCode,
            result.Message);
    }

    /// <summary>Creates a normalized successful Project Default capability operation.</summary>
    public static ProjectDefaultCapabilityOperationResult Completed(
        string capability,
        string operation,
        string status,
        string message) =>
        new(capability, operation, succeeded: true, status, errorCode: null, message);

    /// <summary>Creates a normalized failed Project Default capability operation.</summary>
    public static ProjectDefaultCapabilityOperationResult Failed(
        string capability,
        string operation,
        string status,
        string errorCode,
        string message) =>
        new(capability, operation, succeeded: false, status, errorCode, message);
}

/// <summary>Thread-safe Project Default operation snapshot consumed by Story 005 diagnostics.</summary>
public interface IProjectDefaultCapabilityOperationStore
{
    /// <summary>Gets a stable snapshot of recorded capability operations.</summary>
    IReadOnlyList<ProjectDefaultCapabilityOperationResult> Recent { get; }

    /// <summary>Records one normalized capability operation.</summary>
    void Record(ProjectDefaultCapabilityOperationResult result);
}

/// <summary>Bounded in-memory Project Default capability operation store.</summary>
public sealed class ProjectDefaultCapabilityOperationStore : IProjectDefaultCapabilityOperationStore
{
    private const int Capacity = 64;
    private readonly object _sync = new();
    private readonly Queue<ProjectDefaultCapabilityOperationResult> _recent = new();

    /// <inheritdoc />
    public IReadOnlyList<ProjectDefaultCapabilityOperationResult> Recent
    {
        get
        {
            lock (_sync)
            {
                return Array.AsReadOnly(_recent.ToArray());
            }
        }
    }

    /// <inheritdoc />
    public void Record(ProjectDefaultCapabilityOperationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_sync)
        {
            while (_recent.Count >= Capacity)
            {
                _recent.Dequeue();
            }

            _recent.Enqueue(result);
        }
    }
}
