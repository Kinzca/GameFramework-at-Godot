namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain endpoint identity supplied to GF-VERSION compatibility checks.
/// </summary>
public sealed record VersionEndpointProfile
{
    /// <summary>Creates an endpoint version compatibility profile.</summary>
    public VersionEndpointProfile(
        string endpointId,
        string environment,
        string channel,
        string? platform = null,
        string? minimumAppVersion = null,
        string? buildId = null,
        string? configBuildId = null,
        int? minimumBuildNumber = null)
    {
        if (minimumBuildNumber is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumBuildNumber), "Minimum build number cannot be negative.");
        }

        EndpointId = RequireEndpointId(endpointId, nameof(endpointId));
        Environment = RequirePlainValue(environment, nameof(environment));
        Channel = RequirePlainValue(channel, nameof(channel));
        Platform = NormalizeOptional(platform);
        MinimumAppVersion = NormalizeOptional(minimumAppVersion);
        BuildId = NormalizeOptional(buildId);
        ConfigBuildId = NormalizeOptional(configBuildId);
        MinimumBuildNumber = minimumBuildNumber;
    }

    /// <summary>Gets the stable endpoint catalog key.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the environment allowed by the endpoint profile.</summary>
    public string Environment { get; }

    /// <summary>Gets the channel allowed by the endpoint profile.</summary>
    public string Channel { get; }

    /// <summary>Gets the platform allowed by the endpoint profile.</summary>
    public string? Platform { get; }

    /// <summary>Gets the minimum required app version, when supplied.</summary>
    public string? MinimumAppVersion { get; }

    /// <summary>Gets the required build id, when supplied.</summary>
    public string? BuildId { get; }

    /// <summary>Gets the required config build id, when supplied.</summary>
    public string? ConfigBuildId { get; }

    /// <summary>Gets the minimum required build number, when supplied.</summary>
    public int? MinimumBuildNumber { get; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }

    private static string RequireEndpointId(string value, string parameterName)
    {
        var endpointId = RequirePlainValue(value, parameterName);
        if (!IsStableEndpointId(endpointId))
        {
            throw new ArgumentException(
                "Endpoint id must be a stable endpoint catalog key and cannot be a URL, path, query string, or raw backend identifier.",
                parameterName);
        }

        return endpointId;
    }

    private static bool IsStableEndpointId(string value)
    {
        if (!value.StartsWith("endpoint.", StringComparison.Ordinal) ||
            value.EndsWith(".", StringComparison.Ordinal) ||
            value.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in value)
        {
            var valid =
                character is >= 'a' and <= 'z' ||
                character is >= '0' and <= '9' ||
                character is '.' or '_' or '-';
            if (!valid)
            {
                return false;
            }
        }

        return true;
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
