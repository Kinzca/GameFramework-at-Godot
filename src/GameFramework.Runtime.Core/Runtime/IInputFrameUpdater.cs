namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Optional Core-owned runtime hook for input adapters that publish one cached snapshot per engine frame.
/// </summary>
public interface IInputFrameUpdater
{
    /// <summary>Gets the monotonically increasing version of the latest committed snapshot.</summary>
    long SnapshotVersion { get; }

    /// <summary>Gets the engine frame id associated with the latest committed snapshot.</summary>
    long LastUpdatedFrameId { get; }

    /// <summary>Updates or reuses the snapshot for one engine frame.</summary>
    InputFrameUpdateResult UpdateFrame(long frameId);
}
