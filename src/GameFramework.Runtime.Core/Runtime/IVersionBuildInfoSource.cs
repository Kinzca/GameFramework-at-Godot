namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Adapter boundary used by GF-VERSION to read build-info JSON without exposing engine IO APIs in Core contracts.
/// </summary>
public interface IVersionBuildInfoSource
{
    /// <summary>Gets the logical source path used for diagnostics.</summary>
    string SourcePath { get; }

    /// <summary>Reads build-info JSON text from the configured source.</summary>
    Task<VersionBuildInfoSourceReadResult> ReadAsync(CancellationToken cancellationToken = default);
}
