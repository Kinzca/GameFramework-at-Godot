namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic outcome for GF-BUILD baseline resource manifest generation.
/// </summary>
public enum ResourceManifestGenerationStatus
{
    /// <summary>Generation was blocked by an invalid release profile.</summary>
    InvalidProfile,

    /// <summary>Generation was blocked by invalid resource catalog input.</summary>
    InvalidCatalog,

    /// <summary>The configured output path is unsafe or outside the generated resource directory.</summary>
    UnsafeOutputPath,

    /// <summary>The manifest was generated and written to disk.</summary>
    Generated,

    /// <summary>The existing manifest already matched the generated content.</summary>
    Unchanged,

    /// <summary>The manifest could not be read or written.</summary>
    WriteFailed
}
