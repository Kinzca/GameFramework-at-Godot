namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Sanitized source category for a staged resource patch candidate.
/// </summary>
public enum NetworkResourcePatchSourceCategory
{
    /// <summary>Source category was not supplied.</summary>
    Unknown = 0,

    /// <summary>Candidate represents a patch catalog or manifest file.</summary>
    PatchCatalog = 1,

    /// <summary>Candidate represents a patch package payload.</summary>
    PatchPackage = 2,

    /// <summary>Candidate was created by a local test or development adapter.</summary>
    LocalTest = 3
}
