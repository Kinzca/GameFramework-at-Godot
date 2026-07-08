namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Metadata-only action hint for future debug panel UI surfaces.
/// </summary>
public enum RuntimeDebugPanelActionKind
{
    /// <summary>Open or focus another read-only debug section.</summary>
    Inspect,

    /// <summary>Copy already-redacted text from the read model.</summary>
    Copy,

    /// <summary>Open a project-relative document or evidence file.</summary>
    OpenDocument,

    /// <summary>Request a fresh read-only snapshot from a later adapter story.</summary>
    Refresh,

    /// <summary>The action is described but not available for the current boundary.</summary>
    Unsupported
}
