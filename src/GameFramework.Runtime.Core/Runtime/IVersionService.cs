namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level authority for runtime version, environment, and compatibility identity.
/// </summary>
public interface IVersionService : IFrameworkService
{
    /// <summary>Gets the current immutable runtime version identity.</summary>
    FrameworkVersionInfo Current { get; }

    /// <summary>Checks whether a resource manifest identity is compatible with the current runtime identity.</summary>
    VersionCompatibilityResult CheckResourceManifest(VersionResourceManifestInfo manifestInfo);

    /// <summary>Checks whether an endpoint profile is compatible with the current runtime identity.</summary>
    VersionCompatibilityResult CheckEndpoint(VersionEndpointProfile endpointProfile);

    /// <summary>Checks whether an environment id is allowed by the current channel policy.</summary>
    VersionCompatibilityResult CheckEnvironment(
        string environmentId,
        VersionEnvironmentPolicyOptions? options = null);

    /// <summary>Resolves the active environment after applying allowed GF-SETTINGS overrides.</summary>
    VersionEnvironmentResolutionResult ResolveActiveEnvironment(
        VersionEnvironmentPolicyOptions? options = null);
}
