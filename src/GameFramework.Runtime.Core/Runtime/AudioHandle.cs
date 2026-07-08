namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain handle for a playing audio instance.
/// </summary>
public sealed record AudioHandle
{
    /// <summary>Creates an audio handle from a stable key and framework group.</summary>
    public AudioHandle(Guid instanceId, string audioKey, AudioGroup group)
    {
        if (instanceId == Guid.Empty)
        {
            throw new ArgumentException("Audio handle instance id cannot be empty.", nameof(instanceId));
        }

        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.");
        }

        InstanceId = instanceId;
        AudioKey = GameFrameworkAtGodot.Core.AudioKey.Require(audioKey);
        Group = group;
    }

    /// <summary>Gets the stable instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the normalized audio key.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the framework audio group for the instance.</summary>
    public AudioGroup Group { get; }
}
