namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for audio playback requests.
/// </summary>
public sealed record AudioPlayOptions
{
    /// <summary>Creates playback options.</summary>
    public AudioPlayOptions(bool loop = false, float volumeScale = 1f)
    {
        if (float.IsNaN(volumeScale) || volumeScale < 0f || volumeScale > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(volumeScale), "Audio volume scale must be in the 0..1 range.");
        }

        Loop = loop;
        VolumeScale = volumeScale;
    }

    /// <summary>Gets whether the playback should loop.</summary>
    public bool Loop { get; }

    /// <summary>Gets the normalized per-playback volume scale.</summary>
    public float VolumeScale { get; }
}
