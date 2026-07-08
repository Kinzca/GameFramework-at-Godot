namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Options used by resource catalog validation.
/// </summary>
public sealed record ResourceCatalogValidationOptions
{
    /// <summary>Creates validation options.</summary>
    public ResourceCatalogValidationOptions(string? projectRoot = null, bool checkLocalFiles = false)
    {
        ProjectRoot = string.IsNullOrWhiteSpace(projectRoot) ? null : projectRoot.Trim();
        CheckLocalFiles = checkLocalFiles;
    }

    /// <summary>Gets an optional repository/project root used for local file existence checks.</summary>
    public string? ProjectRoot { get; }

    /// <summary>Gets whether validation should check committed local files for validated res:// paths.</summary>
    public bool CheckLocalFiles { get; }
}
