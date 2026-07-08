namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Supported HTTP-style methods for the Core request boundary.
/// </summary>
public static class NetworkRequestMethod
{
    /// <summary>GET method.</summary>
    public const string Get = "GET";

    /// <summary>POST method.</summary>
    public const string Post = "POST";

    /// <summary>PUT method.</summary>
    public const string Put = "PUT";

    /// <summary>PATCH method.</summary>
    public const string Patch = "PATCH";

    /// <summary>DELETE method.</summary>
    public const string Delete = "DELETE";

    /// <summary>HEAD method.</summary>
    public const string Head = "HEAD";

    /// <summary>OPTIONS method.</summary>
    public const string Options = "OPTIONS";

    private static readonly HashSet<string> SupportedMethods = new(StringComparer.Ordinal)
    {
        Get,
        Post,
        Put,
        Patch,
        Delete,
        Head,
        Options
    };

    /// <summary>Attempts to normalize a request method.</summary>
    public static bool TryNormalize(string? method, out string normalizedValue)
    {
        normalizedValue = string.Empty;
        if (string.IsNullOrWhiteSpace(method))
        {
            return false;
        }

        var trimmed = method.Trim();
        if (trimmed.Any(character => !char.IsAsciiLetter(character)))
        {
            return false;
        }

        var upper = trimmed.ToUpperInvariant();
        if (!SupportedMethods.Contains(upper))
        {
            return false;
        }

        normalizedValue = upper;
        return true;
    }

    internal static string Require(string? method)
    {
        if (TryNormalize(method, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException("Network request method must be a supported HTTP-style method.", nameof(method));
    }
}
