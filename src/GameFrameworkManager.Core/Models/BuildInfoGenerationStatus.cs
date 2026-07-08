namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable outcome for GF-BUILD build-info generation.
/// </summary>
public enum BuildInfoGenerationStatus
{
    /// <summary>Metadata was written to disk.</summary>
    Generated,

    /// <summary>Existing metadata already matched the requested output.</summary>
    Unchanged,

    /// <summary>The source build profile did not pass validation.</summary>
    InvalidProfile,

    /// <summary>The requested output path escaped the repository or used an unsafe path shape.</summary>
    UnsafeOutputPath,

    /// <summary>The output file could not be written.</summary>
    WriteFailed
}
