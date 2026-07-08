namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Identifies where a resource catalog entry was declared.
/// </summary>
public enum ResourceCatalogSource
{
    /// <summary>Entry is part of the built-in bootstrap catalog.</summary>
    BuiltIn,

    /// <summary>Entry was authored locally in the editor or project template.</summary>
    EditorAuthored,

    /// <summary>Entry was imported from generated config after GF-CONFIG loaded.</summary>
    GeneratedConfig
}
