namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Exposes root-level GF-NETWORK readiness across request, download, and realtime boundaries.
/// </summary>
public interface INetworkHealthService : IFrameworkService
{
    /// <summary>Gets the latest network health snapshot without opening live transports.</summary>
    NetworkHealthSnapshot GetHealthSnapshot();
}
